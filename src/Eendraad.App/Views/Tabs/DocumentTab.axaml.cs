using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Eendraad.App.Views.Tabs;

/// <summary>Document-level settings: paper, supply type, network system and the identification fields.</summary>
public partial class DocumentTab : UserControl
{
    DocumentSession _session = null!;
    EditCommits _commits = null!;
    bool _building;

    public DocumentTab() => InitializeComponent();

    /// <summary>Whether the parts list is part of the printout and the preview.</summary>
    public bool IncludePartsList => PartsCheck.IsChecked == true;

    /// <summary>Raised when the "include the parts list" option changes.</summary>
    public event Action? PartsListToggled;

    DraadEditor? Editor => _session.Editor;

    public void Bind(DocumentSession session, EditCommits commits)
    {
        _session = session; _commits = commits;
        PartsCheck.IsCheckedChanged += (_, _) => PartsListToggled?.Invoke();
        CurrentBox.ItemsSource = DocFields.CurrentTypes;
        NetBox.ItemsSource = DocFields.NetSystems;
        PaperBox.ItemsSource = DocFields.PaperSizes;
        SortBox.ItemsSource = new[] { Loc.T("Alphabetical"), Loc.T("Diagram order") };

        CurrentBox.SelectionChanged += (_, _) =>
        {
            if (!_building && Editor != null && CurrentBox.SelectedItem is string v && DocumentInfo.Read(Editor.Document).Current != v)
                Editor.SetRootAttribute("Stroomtype", v);
        };
        NetBox.SelectionChanged += (_, _) =>
        {
            if (!_building && Editor != null && NetBox.SelectedItem is string v && DocumentInfo.Read(Editor.Document).NetSystem != v)
                Editor.SetRootAttribute("NetSysteem", v);
        };
        NetPrintCheck.IsCheckedChanged += (_, _) =>
        {
            if (_building || Editor == null) return;
            var want = NetPrintCheck.IsChecked == true;
            if (DocumentInfo.Read(Editor.Document).PrintNetSystem != want) Editor.SetRootAttribute("PrintNetSysteem", want ? "true" : null);
        };
        PaperBox.SelectionChanged += (_, _) =>
        {
            if (!_building && Editor != null && PaperBox.SelectedItem is string sz && DocumentInfo.Read(Editor.Document).Paper != sz)
                Editor.SetRootAttribute("Papierformaat", sz);
        };
        SortBox.SelectionChanged += (_, _) =>
        {
            if (_building || Editor == null || SortBox.SelectedIndex < 0) return;
            var alpha = SortBox.SelectedIndex == 0;
            if (DocumentInfo.Read(Editor.Document).SortAlphabetically != alpha)
                Editor.SetRootAttribute("LijstKringenSorteerMethode", alpha ? "Alfabetisch" : null);
        };
    }

    /// <summary>Rebuilds what is built in code, after the language changed.</summary>
    public void Relocalize()
    {
        _building = true;
        var i = SortBox.SelectedIndex;
        SortBox.ItemsSource = new[] { Loc.T("Alphabetical"), Loc.T("Diagram order") };
        SortBox.SelectedIndex = i;
        _building = false;
        Refresh();
    }

    public void Refresh()
    {
        if (Editor is not { } editor) return;
        _building = true;
        var info = DocumentInfo.Read(editor.Document);
        PaperBox.SelectedItem = info.Paper;
        SortBox.SelectedIndex = info.SortAlphabetically ? 0 : 1;
        CurrentBox.SelectedItem = DocFields.CurrentTypes.Contains(info.Current) ? info.Current : null;
        NetBox.SelectedItem = info.NetSystem;
        NetPrintCheck.IsChecked = info.PrintNetSystem;
        _building = false;

        // Rebuild the field list only when nothing inside it has focus (avoids fighting the user's typing).
        if (DocFieldsPanel.Children.Count > 1 && DocFieldsPanel.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsFocused)) return;
        // keep the settings card (the first child); rebuild one card per group of fields
        while (DocFieldsPanel.Children.Count > 1) DocFieldsPanel.Children.RemoveAt(1);

        TextBox Field(DocField f)
        {
            var box = new TextBox { Text = DocumentInfo.Get(editor.Document, f.Path), PlaceholderText = Loc.T(f.Label) };
            var path = f.Path;
            _commits.Hook(box, () =>
            {
                if (Editor != null && box.Text != DocumentInfo.Get(Editor.Document, path))
                    Editor.SetField(path, box.Text ?? "");
            });
            return box;
        }
        Control Labelled(string label, Control c) => new StackPanel { Children = { new TextBlock { Text = label, FontSize = 11, Opacity = 0.7 }, c } };

        foreach (var group in DocFields.All.GroupBy(f => f.Group))
        {
            var fields = group.ToList();
            var body = new StackPanel { Spacing = 6 };
            body.Children.Add(new TextBlock { Text = Loc.T(group.Key), FontWeight = Avalonia.Media.FontWeight.Bold });
            for (var i = 0; i < fields.Count; i++)
            {
                var f = fields[i];
                var next = i + 1 < fields.Count ? fields[i + 1] : null;
                // street + number and postcode + town sit side by side, like on an address label
                var pair = next != null && ((f.Label == "Street" && next.Label == "Number") || (f.Label == "Postcode" && next.Label == "Town"));
                if (!pair) { body.Children.Add(Labelled(Loc.T(f.Label), Field(f))); continue; }
                var wide = f.Label == "Street";
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions(wide ? "2*,*" : "110,*"), ColumnSpacing = 8 };
                var left = Labelled(Loc.T(f.Label), Field(f)); var right = Labelled(Loc.T(next!.Label), Field(next));
                Grid.SetColumn(right, 1);
                row.Children.Add(left); row.Children.Add(right);
                body.Children.Add(row);
                i++;
            }
            DocFieldsPanel.Children.Add(new Border
            {
                Width = 380, Margin = new Avalonia.Thickness(0, 0, 12, 12), Padding = new Avalonia.Thickness(14), CornerRadius = new Avalonia.CornerRadius(8),
                BorderThickness = new Avalonia.Thickness(1), BorderBrush = Avalonia.Media.Brush.Parse("#40808080"), Child = body,
            });
        }
    }
}
