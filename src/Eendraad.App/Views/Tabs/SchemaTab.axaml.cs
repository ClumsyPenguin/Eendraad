using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Eendraad.Core.Rendering.Page;
using Eendraad.Core.Rendering.Schema;
using SkiaSharp;

namespace Eendraad.App.Views.Tabs;

/// <summary>
/// Preview of pages of the printed document with zoom, and dragging of labels. There are two: one for the eendraadschema and one
/// for the lists (<see cref="ShowsLists"/>). The situation plans are seen and edited on the Floor plan tab.
/// A dragged label's position is stored in the document; double-click puts it back to automatic placement.
/// </summary>
public partial class SchemaTab : UserControl, IZoomTab
{
    DocumentSession _session = null!;
    Func<bool> _includeParts = () => false;

    double _zoom;                       // 0 = fit to the window
    bool _building;
    List<PdfExport.PageSpec> _pages = [];
    List<int> _numbers = [];            // each shown page's number in the printed document
    int _total;                         // pages in the printed document, the ones not shown here included
    DocumentInfo? _info;

    List<LabelBox> _labels = [];
    LabelBox? _drag;
    Point _dragFrom;
    readonly Border _ghost = new()
    {
        BorderBrush = new SolidColorBrush(Color.Parse("#e07000")),
        BorderThickness = new Thickness(1.5),
        Background = new SolidColorBrush(Color.FromArgb(40, 224, 112, 0)),
        IsVisible = false,
    };

    readonly Border _selection = new()
    {
        BorderBrush = new SolidColorBrush(Color.Parse("#e07000")),
        BorderThickness = new Thickness(2),
        CornerRadius = new CornerRadius(3),
        Background = new SolidColorBrush(Color.FromArgb(28, 224, 112, 0)),
        IsVisible = false,
    };

    /// <summary>
    /// The zoom the picture was last drawn at. Clicks and outlines are worked out with this, not with <see cref="Zoom"/>: in "fit"
    /// mode that follows the window, so it can differ from what is on screen until the page is drawn again.
    /// </summary>
    double _shownZoom = 1;

    public SchemaTab() => InitializeComponent();

    /// <summary>Where the shell puts the symbol palette, left of the drawing.</summary>
    public ContentControl PaletteSlot => PaletteHost;

    /// <summary>Shows the circuit and parts lists instead of the eendraadschema.</summary>
    public bool ShowsLists { get; set; }

    readonly List<Border> _extraOutlines = [];

    Border NewOutline() => new()
    {
        BorderBrush = _selection.BorderBrush, BorderThickness = _selection.BorderThickness, CornerRadius = _selection.CornerRadius,
        Background = _selection.Background, IsVisible = false,
    };

    /// <summary>Outlines the selected component on the page (when it is on the page being shown), each of its parts: symbol, text, wire.</summary>
    public void ShowSelection()
    {
        var id = _session?.SelectedNodeId;
        var parts = new List<SKRect>();
        if (id != null)
        {
            parts.AddRange(_items.Where(i => i.NodeId == id).Select(i => i.Rect));
            if (parts.Count == 0 && _labels.FirstOrDefault(l => TargetOf(l) == id) is { } label) parts.Add(label.Rect);     // a note that labels something
        }
        var z = _shownZoom;
        var boxes = new List<Border> { _selection };
        boxes.AddRange(_extraOutlines);
        while (boxes.Count < parts.Count)
        {
            var more = NewOutline();
            _extraOutlines.Add(more); boxes.Add(more);
            SchemaOverlay.Children.Add(more);
        }
        for (var i = 0; i < boxes.Count; i++)
        {
            if (i >= parts.Count) { boxes[i].IsVisible = false; continue; }
            var r = parts[i];
            boxes[i].Width = r.Width * z; boxes[i].Height = r.Height * z;
            Canvas.SetLeft(boxes[i], r.Left * z); Canvas.SetTop(boxes[i], r.Top * z);
            boxes[i].IsVisible = true;
        }
    }

    /// <summary>The selection outline, for tests.</summary>
    public (bool Visible, Rect Bounds) SelectionOutline
    {
        get
        {
            var shown = _extraOutlines.Prepend(_selection).Where(b => b.IsVisible).Select(b => new Rect(Canvas.GetLeft(b), Canvas.GetTop(b), b.Width, b.Height)).ToList();
            if (shown.Count == 0) return (false, default);
            return (true, shown.Aggregate((a, c) => a.Union(c)));
        }
    }

    /// <summary>How many separate outline boxes are showing (for tests).</summary>
    public int OutlineParts => _extraOutlines.Prepend(_selection).Count(b => b.IsVisible);

    /// <summary>Labels of the page being shown, in page points (for tests and dragging).</summary>
    public IReadOnlyList<LabelBox> Labels => _labels;

    SKRect? _content;                   // what is drawn on the page being shown; null where there is only the page itself (lists)

    /// <summary>The part of the page "fit" shows: the drawing with some room around it, so a small installation is not lost on an A4.</summary>
    static SKRect? ContentOf(IEnumerable<SKRect> parts)
    {
        var all = parts.ToList();
        if (all.Count == 0) return null;
        var r = all.Aggregate(SKRect.Union);
        r.Inflate(30, 30);
        r.Intersect(SKRect.Create(PageGeometry.W, PageGeometry.H));
        return r;
    }

    /// <summary>Effective zoom (1 = one device pixel per point of the page).</summary>
    public double Zoom
    {
        get
        {
            if (_zoom > 0) return _zoom;
            var v = SchemaScroll.Viewport;
            if (v.Width <= 50 || v.Height <= 50) return 1.2;
            var page = Math.Min(v.Width / PageGeometry.W, v.Height / PageGeometry.H);
            // the drawing is enlarged up to a readable size, not until a single symbol fills the window
            var drawing = _content is { } c ? Math.Min(Math.Min(v.Width / c.Width, v.Height / c.Height), 2.5) : page;
            return Math.Clamp(Math.Max(page, drawing), 0.3, 6);
        }
    }

    public void Bind(DocumentSession session, Func<bool> includeParts)
    {
        _session = session; _includeParts = includeParts;
        SchemaNewCircuit.IsVisible = SchemaHint.IsVisible = !ShowsLists;     // there is nothing to add or drag on a list
        SchemaOverlay.Children.Add(_selection);
        SchemaOverlay.Children.Add(_ghost);
        BuildNewCircuitFlyout();
        SchemaPageBox.SelectionChanged += (_, _) => Render();
        // "fit" follows the window: when it changes size (or only now got one) the page is drawn again at the new size
        SchemaScroll.PropertyChanged += (_, e) =>
        {
            if (e.Property != ScrollViewer.ViewportProperty || _zoom > 0 || _pages.Count == 0) return;
            if (Math.Abs(Zoom - _shownZoom) > 0.015 * _shownZoom) Avalonia.Threading.Dispatcher.UIThread.Post(Render, Avalonia.Threading.DispatcherPriority.Background);
        };
        SchemaZoomIn.Click += (_, _) => ZoomBy(ZoomSupport.Step);
        SchemaZoomOut.Click += (_, _) => ZoomBy(1 / ZoomSupport.Step);
        SchemaZoomFit.Click += (_, _) => Fit();
        ZoomSupport.WireWheelAndPinch(SchemaScroll, ZoomBy, (p, t) => { var page = p / _shownZoom; return t != PointerType.Pen && LabelAt(page) == null && ItemAt(page) == null; });
        WireLabelDragging();
        UpdateLabel();
    }

    /// <summary>"New circuit" on the schema: name and kind, then the circuit (and, on a blank document, the board above it) is created and selected.</summary>
    void BuildNewCircuitFlyout()
    {
        var name = new TextBox { Name = "SchemaCircuitName", Width = 220 };
        var preset = new ComboBox { Name = "SchemaCircuitPreset", ItemsSource = CircuitPresets.Labels, SelectedIndex = 1, Width = 220 };
        var add = new Button { Name = "SchemaCircuitAdd", Content = Loc.T("Add") };
        var flyout = new Flyout
        {
            Content = new StackPanel
            {
                Spacing = 8, MinWidth = 240,
                Children = { PropertyEditors.Labelled(Loc.T("Circuit name"), name), PropertyEditors.Labelled(Loc.T("Type"), preset), add },
            },
        };
        add.Click += (_, _) =>
        {
            if (_session.Editor is not { } editor) return;
            var id = editor.AddCircuit(string.IsNullOrWhiteSpace(name.Text) ? CircuitPresets.NextName(editor) : name.Text.Trim(), CircuitPresets.AmpsAt(preset.SelectedIndex));
            name.Text = "";
            flyout.Hide();
            _session.Select(id);
        };
        SchemaNewCircuit.Flyout = flyout;
    }

    /// <summary>Shows the page that draws a node, scrolled to it (used when a check finding is clicked).</summary>
    public void Reveal(string nodeId)
    {
        for (var i = 0; i < _pages.Count; i++)
        {
            if (_pages[i].Schema == null) continue;
            var parts = PdfExport.ItemBoxes(_pages[i]).Where(b => b.NodeId == nodeId).Select(b => b.Rect).ToList();
            if (parts.Count == 0 && PdfExport.LabelBoxes(_pages[i]).FirstOrDefault(l => TargetOf(l) == nodeId) is { } label) parts.Add(label.Rect);
            if (parts.Count == 0) continue;
            if (SchemaPageBox.SelectedIndex != i) SchemaPageBox.SelectedIndex = i;             // draws that page
            var r = parts.Aggregate(SKRect.Union);
            var z = _shownZoom;
            SchemaImage.BringIntoView(new Rect(r.Left * z - 80, r.Top * z - 80, r.Width * z + 160, r.Height * z + 160));
            ShowSelection();
            return;
        }
    }

    /// <summary>
    /// Zooming stretches the picture that is there at once, and draws it sharp afterwards: the wheel sends a burst of steps, and
    /// drawing the page for each of them would freeze the window.
    /// </summary>
    public void ZoomBy(double factor)
    {
        _zoom = Math.Clamp(Zoom * factor, 0.3, 6);
        if (SchemaImage.Source == null) { Render(); return; }
        ShowAt(_zoom);
        _redraw ??= new(TimeSpan.FromMilliseconds(150), Avalonia.Threading.DispatcherPriority.Background, (_, _) => { _redraw!.Stop(); Render(); });
        _redraw.Stop();
        _redraw.Start();
    }

    Avalonia.Threading.DispatcherTimer? _redraw;

    /// <summary>Gives the picture, its outlines and hit testing this zoom.</summary>
    void ShowAt(double z)
    {
        _shownZoom = z;
        SchemaImage.Width = PageGeometry.W * z;
        SchemaImage.Height = PageGeometry.H * z;
        _ghost.IsVisible = false;
        ShowSelection();
        UpdateLabel();
    }
    public void Fit() { _zoom = 0; Render(); }

    void UpdateLabel() => SchemaZoomLabel.Text = $"{Zoom * 100:0}%";

    /// <summary>Rebuilds the pages from the document and redraws the current one.</summary>
    public void Refresh()
    {
        if (_session.Editor is not { } editor) return;
        SchemaNewCircuit.IsEnabled = true;
        _info = DocumentInfo.Read(editor.Document);
        var printed = Perf.Measure("    build pages", () => PdfExport.BuildPages(DiagramReader.Read(editor.Document), _info, FloorPlanReader.Read(editor.Document), _includeParts()));
        var shown = printed.Select((page, i) => (page, number: i + 1)).Where(p => ShowsLists ? p.page.Schema == null && p.page.Type != PdfExport.SituationPlanType : p.page.Schema != null).ToList();
        _pages = shown.Select(p => p.page).ToList();
        _numbers = shown.Select(p => p.number).ToList();
        _total = printed.Count;
        var keep = SchemaPageBox.SelectedIndex;
        _building = true;
        SchemaPageBox.ItemsSource = _pages.Select((p, i) => $"{_numbers[i]}. {p.Type}").ToList();
        SchemaPageBox.SelectedIndex = _pages.Count == 0 ? -1 : Math.Clamp(keep, 0, _pages.Count - 1);
        _building = false;
        Render();
    }

    void Render()
    {
        var i = SchemaPageBox.SelectedIndex;
        if (_building || i < 0 || i >= _pages.Count) { Show(null); _labels = []; return; }
        _redraw?.Stop();
        try
        {
            _labels = Perf.Measure("    label boxes", () => PdfExport.LabelBoxes(_pages[i]));
            _items = Perf.Measure("    item boxes", () => PdfExport.ItemBoxes(_pages[i]));
            _content = ContentOf(_items.Select(x => x.Rect).Concat(_labels.Select(l => l.Rect)));
            var z = Zoom;
            // Draw at the size it is shown (with some headroom for a scaled screen) so text stays sharp when zoomed in.
            var scale = (float)Math.Clamp(z * Math.Max(1.25, TopLevel.GetTopLevel(this)?.RenderScaling ?? 1), 1.5, 5);
            Show(Perf.Measure("    draw page", () => DrawBitmap(_pages[i], _numbers[i], scale)));
            ShowAt(z);
            if (_zoom <= 0 && _content is { } c)
            {
                SchemaScroll.UpdateLayout();
                var v = SchemaScroll.Viewport;
                SchemaScroll.Offset = new Vector(Math.Max(0, c.MidX * z - v.Width / 2), Math.Max(0, c.MidY * z - v.Height / 2));
            }
        }
        catch (Exception ex) { _session.Say(Loc.T("Preview failed: {0}", ex.Message)); }
    }

    /// <summary>
    /// Draws a page straight into the bitmap that goes on screen. Going through a PNG costs several times as long as the drawing
    /// itself, all of it on the UI thread.
    /// </summary>
    WriteableBitmap DrawBitmap(PdfExport.PageSpec page, int number, float scale)
    {
        var size = new PixelSize((int)(PageGeometry.W * scale), (int)(PageGeometry.H * scale));
        var bitmap = new WriteableBitmap(size, new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var buffer = bitmap.Lock();
        using var surface = SKSurface.Create(new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul), buffer.Address, buffer.RowBytes);
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.Scale(scale);
        PdfExport.DrawPage(surface.Canvas, page, number, _total, _info);
        surface.Canvas.Flush();
        return bitmap;
    }

    /// <summary>Puts a new picture on screen and frees the pixels of the one it replaces.</summary>
    void Show(Bitmap? bitmap)
    {
        var old = SchemaImage.Source as IDisposable;
        SchemaImage.Source = bitmap;
        old?.Dispose();
    }

    // ---------------------------------------------------------------- label dragging

    List<(string NodeId, SKRect Rect)> _items = [];

    /// <summary>What a click on a label selects: the note that holds the text, or the component whose own text it is.</summary>
    static string TargetOf(LabelBox l) => l.NoteId.Length > 0 ? l.NoteId : l.NodeId;

    string? ItemAt(Point p) =>
        _items.Where(i => new Rect(i.Rect.Left, i.Rect.Top, i.Rect.Width, i.Rect.Height).Contains(p))
              .OrderBy(i => i.Rect.Width * i.Rect.Height).Select(i => i.NodeId).FirstOrDefault();

    LabelBox? LabelAt(Point pagePoint) =>
        _labels.LastOrDefault(l => new Rect(l.Rect.Left - 2, l.Rect.Top - 2, l.Rect.Width + 4, l.Rect.Height + 4).Contains(pagePoint));

    void ShowGhost(SKRect rect, double dx = 0, double dy = 0)
    {
        var z = _shownZoom;
        _ghost.Width = rect.Width * z; _ghost.Height = rect.Height * z;
        Canvas.SetLeft(_ghost, (rect.Left + dx) * z); Canvas.SetTop(_ghost, (rect.Top + dy) * z);
        _ghost.IsVisible = true;
    }

    void WireLabelDragging()
    {
        SchemaImage.PointerMoved += (_, e) =>
        {
            var p = e.GetPosition(SchemaImage) / _shownZoom;
            if (_drag is { } drag) { var d = p - _dragFrom; ShowGhost(drag.Rect, d.X, d.Y); return; }
            var hit = LabelAt(p);
            SchemaImage.Cursor = hit != null ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
            if (hit != null) ShowGhost(hit.Rect); else _ghost.IsVisible = false;
        };
        SchemaImage.PointerPressed += (_, e) =>
        {
            if (_session.Editor is not { } editor) return;
            var hit = LabelAt(e.GetPosition(SchemaImage) / _shownZoom);
            if (hit == null)
            {
                // a click on a component selects it (the side panel then edits it)
                if (ItemAt(e.GetPosition(SchemaImage) / _shownZoom) is { } id) _session.Select(id);
                return;
            }
            if (e.ClickCount >= 2)
            {
                if (hit.Manual) editor.ClearLabelOffset(hit.NodeId, hit.NoteId);   // back to automatic placement
                e.Handled = true;
                return;
            }
            _drag = hit;
            _dragFrom = e.GetPosition(SchemaImage) / _shownZoom;
            e.Pointer.Capture(SchemaImage);
            e.Handled = true;
        };
        SchemaImage.PointerReleased += (_, e) =>
        {
            if (_drag is not { } drag) return;
            _drag = null;
            e.Pointer.Capture(null);
            _ghost.IsVisible = false;
            var d = e.GetPosition(SchemaImage) / _shownZoom - _dragFrom;
            if (Math.Abs(d.X) < 1 && Math.Abs(d.Y) < 1) { _session.Select(TargetOf(drag)); return; }   // a click selects, a drag moves
            var moved = new SKRect(drag.Rect.Left + (float)d.X, drag.Rect.Top + (float)d.Y, drag.Rect.Right + (float)d.X, drag.Rect.Bottom + (float)d.Y);
            var (nx, ny) = drag.ToOffset(moved);
            _session.Editor?.SetLabelOffset(drag.NodeId, drag.NoteId, nx, ny);
        };
    }
}
