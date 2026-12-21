using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Eendraad.App.Views.Tabs;
using Eendraad.Core.Import;
using Eendraad.Core.Rendering.Plan;

namespace Eendraad.App.Views.Import;

/// <summary>Reads photos of a board and says what is on them; replaced in tests.</summary>
public delegate Task<BoardDescription> BoardReader(string apiKey, IReadOnlyList<ImportFile> files, CancellationToken cancel);

/// <summary>
/// Importing a board or an old schema in two steps: first the user agrees to send the files and gives a key, then the result is shown
/// beside the photo and everything the reader was unsure about has to be confirmed or corrected. No document is made before that.
/// </summary>
public sealed class ImportPanel : UserControl
{
    static readonly IBrush Attention = new SolidColorBrush(Color.FromRgb(0xB4, 0x53, 0x09));

    readonly IReadOnlyList<ImportFile> _files;
    readonly BoardReader _read;
    readonly TaskCompletionSource<BoardDescription?> _done = new();
    readonly CancellationTokenSource _cancel = new();
    readonly ContentControl _right = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch };

    /// <summary>The checked description, or null when the user cancelled.</summary>
    public Task<BoardDescription?> Result => _done.Task;

    /// <summary>The key as typed, so it can be offered again while the program runs. It is never written to disk.</summary>
    public string ApiKey { get; private set; }

    public ImportPanel(IReadOnlyList<ImportFile> files, string apiKey, BoardReader read)
    {
        _files = files; _read = read; ApiKey = apiKey;
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var photos = BuildPhotos();
        Grid.SetColumn(_right, 1);
        grid.Children.Add(photos); grid.Children.Add(_right);
        Content = grid;
        _right.Content = BuildStart(null);
    }

    void Finish(BoardDescription? result) { _cancel.Cancel(); _done.TrySetResult(result); }

    static TextBlock Paragraph(string text, double opacity = 1) => new() { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = opacity };

    Button CancelButton()
    {
        var b = new Button { Name = "ImportCancel", Content = Loc.T("Cancel") };
        b.Click += (_, _) => Finish(null);
        return b;
    }

    // ------------------------------------------------------------------ the photos, on the left

    Control BuildPhotos()
    {
        var image = new Image { Name = "ImportPhoto", Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var note = Paragraph("", 0.7); note.Margin = new Thickness(0, 0, 0, 6); note.IsVisible = false;
        var scroll = new ScrollViewer { Content = image, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var index = 0;

        void Zoom(double factor)
        {
            if (image.Source is not Bitmap b) return;
            image.Width = Math.Clamp(image.Width * factor, 100, b.PixelSize.Width * 4.0);
        }

        async Task ShowAsync(int i)
        {
            index = i;
            var file = _files[i];
            note.IsVisible = file.IsPdf;
            note.Text = Loc.T("Only the first page of a PDF is shown here; every page is read.");
            try
            {
                var bytes = file.IsPdf ? await PdfImport.ToImageAsync(file.Bytes) : file.Bytes;
                if (index != i) return;                              // another photo was chosen meanwhile
                using var stream = new MemoryStream(bytes);
                var bitmap = new Bitmap(stream);
                image.Source = bitmap;
                image.Width = Math.Min(bitmap.PixelSize.Width, 600);
            }
            catch (Exception)
            {
                if (index != i) return;
                image.Source = null;
                note.Text = Loc.T("{0} cannot be shown here: keep it open next to this window to compare.", file.Name);
                note.IsVisible = true;
            }
        }

        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 8) };
        if (_files.Count > 1)
        {
            var chooser = new ComboBox { Name = "ImportPhotoBox", ItemsSource = _files.Select((f, i) => $"{i + 1}. {f.Name}").ToList(), SelectedIndex = 0, Width = 220 };
            chooser.SelectionChanged += async (_, _) => { if (chooser.SelectedIndex >= 0) await ShowAsync(chooser.SelectedIndex); };
            bar.Children.Add(chooser);
        }
        foreach (var (text, factor) in new[] { ("−", 1 / ZoomSupport.Step), ("+", ZoomSupport.Step) })
        {
            var b = new Button { Content = text };
            b.Click += (_, _) => Zoom(factor);
            bar.Children.Add(b);
        }
        ZoomSupport.WireWheelAndPinch(scroll, Zoom, (_, _) => true);
        _ = ShowAsync(0);

        var top = new StackPanel { Children = { bar, note } };
        DockPanel.SetDock(top, Dock.Top);
        return new DockPanel { Margin = new Thickness(0, 0, 16, 0), Children = { top, scroll } };
    }

    // ------------------------------------------------------------------ step 1: agree and send

    Control BuildStart(string? problem)
    {
        var key = new TextBox { Name = "ImportKey", PasswordChar = '•', Text = ApiKey };
        var read = new Button { Name = "ImportRead", Content = Loc.T("Send and read"), Classes = { "accent" }, IsEnabled = ApiKey.Length > 0 };
        key.TextChanged += (_, _) => { ApiKey = (key.Text ?? "").Trim(); read.IsEnabled = ApiKey.Length > 0; };
        read.Click += async (_, _) => await ReadAsync();
        var panel = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = Loc.T("Import from photo or PDF"), FontSize = 18, FontWeight = FontWeight.SemiBold },
                Paragraph(Loc.T("{0} file(s) will be sent to Anthropic, an AI company outside this program, to be read. Do not send photos your client would not want shared.", _files.Count)),
                Paragraph(Loc.T("You need your own Anthropic API key, and Anthropic charges you for the reading. The key is kept until you close the program and is not saved.")),
                PropertyEditors.Labelled(Loc.T("Anthropic API key"), key),
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { read, CancelButton() } },
            },
        };
        if (problem != null) panel.Children.Insert(1, new TextBlock { Name = "ImportProblem", Text = problem, TextWrapping = TextWrapping.Wrap, Foreground = Attention });
        return new ScrollViewer { Content = panel };
    }

    async Task ReadAsync()
    {
        _right.Content = new StackPanel
        {
            Spacing = 12,
            Children = { Paragraph(Loc.T("Reading… this can take a few minutes for a large schema.")), new ProgressBar { IsIndeterminate = true }, CancelButton() },
        };
        try
        {
            var board = await _read(ApiKey, _files, _cancel.Token);
            if (_done.Task.IsCompleted) return;
            _right.Content = board.Differentials.Count == 0
                ? BuildStart(Loc.T("No differentials or circuits were found. Try a sharper photo, taken straight from the front."))
                : BuildReview(new BoardReview(board));
        }
        catch (Exception ex)
        {
            if (_done.Task.IsCompleted) return;
            _right.Content = BuildStart(ex is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized }
                ? Loc.T("The API key was not accepted.")
                : Loc.T("Reading failed: {0}", ex.Message));
        }
    }

    // ------------------------------------------------------------------ step 2: compare with the photo

    static string LabelOf(string key) => key switch
    {
        "sensitivity_ma" => Loc.T("Sensitivity (mA)"),
        "type" => Loc.T("Type"),
        "rating_a" => Loc.T("Rating (A)"),
        "name" => Loc.T("Name"),
        "curve" => Loc.T("Curve"),
        "cable_type" => Loc.T("Cable type"),
        "cross_section_mm2" => Loc.T("Section (mm²)"),
        _ => key,
    };

    Control BuildReview(BoardReview review)
    {
        var count = new TextBlock { Name = "ImportCount", FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        var next = new Button { Name = "ImportNext", Content = Loc.T("Next to check") };
        var create = new Button { Name = "ImportCreate", Content = Loc.T("Create document"), Classes = { "accent" } };
        create.Click += (_, _) => Finish(review.ToDescription());

        var list = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 14, 0) };
        if (review.Remarks.Length > 0)
            list.Children.Add(Paragraph(Loc.T("Remarks from the reader: {0}", review.Remarks)));
        var editors = new List<(ReviewRow Row, ReviewField Field, Control Editor)>();
        for (var i = 0; i < review.Rows.Count; i++) list.Children.Add(BuildRow(review.Rows[i], i, editors));

        void Update()
        {
            var open = review.Open;
            count.Text = open == 0
                ? Loc.T("Everything is checked.")
                : Loc.T("{0} still to check. What you leave open is marked in the document and listed on the Checks tab.", open);
            count.Foreground = open == 0 ? null : Attention;
            if (open == 0) count.ClearValue(TextBlock.ForegroundProperty);
            next.IsEnabled = open > 0;
        }
        foreach (var row in review.Rows)
        {
            row.Changed += Update;
            foreach (var field in row.Fields) field.Changed += Update;
        }
        next.Click += (_, _) =>
        {
            var first = editors.FirstOrDefault(e => !e.Row.Skipped && e.Field.NeedsCheck).Editor;
            first?.BringIntoView();
            first?.Focus();
        };
        Update();

        var head = new StackPanel
        {
            Spacing = 8, Margin = new Thickness(0, 0, 0, 10),
            Children =
            {
                new TextBlock { Text = Loc.T("Compare with the photo"), FontSize = 18, FontWeight = FontWeight.SemiBold },
                Paragraph(Loc.T("The reader can be wrong, also where it was sure. Compare every line with the photo."), 0.8),
                count,
                new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { next, create, CancelButton() } },
            },
        };
        DockPanel.SetDock(head, Dock.Top);
        return new DockPanel { Children = { head, new ScrollViewer { Content = list } } };
    }

    static Control BuildRow(ReviewRow row, int index, List<(ReviewRow, ReviewField, Control)> editors)
    {
        var fields = new WrapPanel();
        foreach (var field in row.Fields) fields.Children.Add(BuildField(row, field, index, editors));
        var body = new StackPanel { Spacing = 4, Children = { fields } };
        if (row.Symbols.Length > 0) body.Children.Add(new TextBlock { Text = row.Symbols, FontSize = 11, Opacity = 0.75, TextWrapping = TextWrapping.Wrap });

        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        head.Children.Add(new TextBlock { Text = row.IsDifferential ? Loc.T("Differential") : Loc.T("Circuit"), FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        if (row.CanSkip)
        {
            var skip = new CheckBox { Name = "ImpSkip_" + index, Content = Loc.T("Not there, leave out") };
            skip.IsCheckedChanged += (_, _) => { row.Skipped = skip.IsChecked == true; body.IsVisible = !row.Skipped; };
            head.Children.Add(skip);
        }
        return new Border
        {
            Margin = new Thickness(Math.Min(row.Depth, 6) * 14, 0, 0, 0), Padding = new Thickness(8), CornerRadius = new CornerRadius(4),
            BorderThickness = new Thickness(row.IsDifferential ? 3 : 1, 1, 1, 1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0x80, 0x80, 0x80)),
            Child = new StackPanel { Spacing = 4, Children = { head, body } },
        };
    }

    static Control BuildField(ReviewRow row, ReviewField field, int index, List<(ReviewRow, ReviewField, Control)> editors)
    {
        var name = $"Imp_{index}_{field.Key}";
        Control editor;
        if (field.Choices.Count > 0)
        {
            var items = field.Choices.Prepend("").ToList();
            var combo = new ComboBox { Name = name, ItemsSource = items, SelectedItem = field.Value, Width = 110 };
            combo.SelectionChanged += (_, _) => field.Set(combo.SelectedItem as string);
            editor = combo;
        }
        else
        {
            var box = new TextBox { Name = name, Text = field.Value, Width = field.Key == "name" ? 170 : 110 };
            // a value that is not possible (letters in a rating) goes back to what it was
            void Commit() { if (!field.Set(box.Text)) box.Text = field.Value; }
            box.LostFocus += (_, _) => Commit();
            box.KeyDown += (_, e) => { if (e.Key == Key.Enter) { Commit(); e.Handled = true; } };
            editor = box;
        }
        editors.Add((row, field, editor));

        var confirm = new Button { Name = $"ImpOk_{index}_{field.Key}", Content = Loc.T("Is correct"), FontSize = 11, Padding = new Thickness(6, 2) };
        confirm.Click += (_, _) => field.Confirm();
        var hint = new TextBlock { FontSize = 11, Foreground = Attention };
        var frame = new Border
        {
            Margin = new Thickness(0, 0, 8, 4), Padding = new Thickness(4), CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(2),
            Child = new StackPanel { Spacing = 2, Children = { PropertyEditors.Labelled(LabelOf(field.Key), editor), hint, confirm } },
        };
        void Update()
        {
            // words as well as colour, so it does not depend on seeing the colour
            var empty = field.Value.Length == 0;
            frame.BorderBrush = field.NeedsCheck ? Attention : Brushes.Transparent;
            hint.IsVisible = field.NeedsCheck;
            hint.Text = empty ? Loc.T("Not read") : Loc.T("Not sure");
            confirm.IsVisible = field.NeedsCheck && !(empty && field.Required);
        }
        field.Changed += Update;
        Update();
        return frame;
    }
}
