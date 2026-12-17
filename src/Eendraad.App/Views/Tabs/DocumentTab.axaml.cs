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
        SortBox.ItemsSource = new[] { "Alphabetical", "Diagram order" };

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
            if (_building || Editor == null || SortBox.SelectedItem is not string m) return;
            var alpha = m == "Alphabetical";
            if (DocumentInfo.Read(Editor.Document).SortAlphabetically != alpha)
                Editor.SetRootAttribute("LijstKringenSorteerMethode", alpha ? "Alfabetisch" : null);
        };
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
        if (DocFieldsPanel.Children.Count > 0 && DocFieldsPanel.GetVisualDescendants().OfType<TextBox>().Any(t => t.IsFocused)) return;
        DocFieldsPanel.Children.Clear();
        string? group = null;
        foreach (var f in DocFields.All)
        {
            if (f.Group != group)
            {
                group = f.Group;
                DocFieldsPanel.Children.Add(new TextBlock { Text = group, FontWeight = Avalonia.Media.FontWeight.Bold, Margin = new Avalonia.Thickness(0, 10, 0, 0) });
            }
            var box = new TextBox { Text = DocumentInfo.Get(editor.Document, f.Path), PlaceholderText = f.Label };
            var path = f.Path;
            _commits.Hook(box, () =>
            {
                if (Editor != null && box.Text != DocumentInfo.Get(Editor.Document, path))
                    Editor.SetField(path, box.Text ?? "");
            });
            DocFieldsPanel.Children.Add(new StackPanel { Children = { new TextBlock { Text = f.Label, FontSize = 11, Opacity = 0.7 }, box } });
        }
    }
}
