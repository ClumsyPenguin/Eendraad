using Avalonia.Controls;
using Avalonia.Layout;
using Eendraad.App.Views.Tabs;

namespace Eendraad.App.Views;

/// <summary>
/// The side panel: properties of the selected diagram node (or of the selected floor plan element),
/// adding, deleting, copying and favorites.
/// </summary>
public partial class NodePanel : UserControl
{
    static readonly IReadOnlyList<string> Kinds = SymbolLibrary.Known.Where(k => k is not "Leiding").ToList();

    DocumentSession _session = null!;
    EditCommits _commits = null!;
    DiagramTab _diagram = null!;
    PlanTab _plan = null!;
    bool _planMode;

    public NodePanel() => InitializeComponent();

    DraadEditor? Editor => _session.Editor;

    public void Bind(DocumentSession session, EditCommits commits, DiagramTab diagram, PlanTab plan)
    {
        _session = session; _commits = commits; _diagram = diagram; _plan = plan;
        KindBox.ItemsSource = Kinds;
        KindBox.SelectedIndex = 0;

        AddButton.Click += (_, _) => AddChild();
        BuildSymbolPalette();
        SymbolSearch.TextChanged += (_, _) => FilterSymbols();
        DeleteButton.Click += (_, _) => DeleteSelected();
        CopyButton.Click += (_, _) => session.CopySelected();
        PasteButton.Click += (_, _) => session.PasteIntoSelected();
        FavSaveButton.Click += (_, _) => { session.SaveFavorite(FavName.Text ?? ""); FavName.Text = ""; };
        FavInsertButton.Click += (_, _) => { if (FavBox.SelectedItem is string n) session.InsertFavorite(n); };
        FavDeleteButton.Click += (_, _) => { if (FavBox.SelectedItem is string n) session.RemoveFavorite(n); };
        FavBox.SelectionChanged += (_, _) => FavInsertButton.IsEnabled = FavDeleteButton.IsEnabled = FavBox.SelectedItem != null && session.SelectedNodeId != null && Editor != null;
        FavName.TextChanged += (_, _) => FavSaveButton.IsEnabled = session.SelectedNodeId != null && !string.IsNullOrWhiteSpace(FavName.Text);

        diagram.NodeClicked += _ => { _planMode = false; Refresh(); };
        plan.SelectionChanged += () => { _planMode = plan.SelectedElement != null; Refresh(); };
        RefreshFavorites();
    }

    public void RefreshFavorites()
    {
        var names = _session.Favorites.Load().Select(f => f.Name).ToList();
        var keep = FavBox.SelectedItem as string;
        FavBox.ItemsSource = names;
        FavBox.SelectedItem = keep != null && names.Contains(keep) ? keep : null;
    }

    static string CategoryOf(SymbolVariant v) => v.Kind switch
    {
        "Contactdoos" => "Sockets",
        "Schakelaar" => "Switches",
        "Lichtpunt" => "Lights",
        _ => "Appliances",                       // appliances, motor, solar panel, domotics module, meter
    };

    readonly List<(Button Row, Expander Group, string Title)> _symbolRows = [];

    void BuildSymbolPalette()
    {
        var open = SymbolGroups.Children.OfType<Expander>().ToDictionary(g => g.Name!, g => g.IsExpanded);
        SymbolGroups.Children.Clear(); _symbolRows.Clear();
        foreach (var category in new[] { "Sockets", "Switches", "Lights", "Appliances" })
        {
            var rows = new StackPanel { Spacing = 2 };
            var group = new Expander
            {
                Name = "SymGroup_" + category, Header = Loc.T(category == "Appliances" ? "Appliances & equipment" : category), IsExpanded = open.TryGetValue("SymGroup_" + category, out var was) ? was : category is "Sockets" or "Switches" or "Lights",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, Content = rows,
            };
            for (var i = 0; i < SymbolGallery.All.Count; i++)
            {
                var v = SymbolGallery.All[i];
                if (CategoryOf(v) != category) continue;
                var row = PaletteBuilder.LabelledButton("Symbol_" + i, Loc.T(v.Title), SymbolGallery.Thumbnail(v), 76, 40, () => AddSymbol(v));
                rows.Children.Add(row);
                _symbolRows.Add((row, group, Loc.T(v.Title) + " " + v.Title));
            }
            SymbolGroups.Children.Add(group);
        }

        FilterSymbols();
    }

    /// <summary>Typing in the search box filters the list and opens the groups that still have matches.</summary>
    void FilterSymbols()
    {
        var q = (SymbolSearch.Text ?? "").Trim();
        foreach (var (row, _, title) in _symbolRows) row.IsVisible = q.Length == 0 || title.Contains(q, StringComparison.OrdinalIgnoreCase);
        foreach (var g in _symbolRows.Select(r => r.Group).Distinct())
        {
            var any = _symbolRows.Any(r => ReferenceEquals(r.Group, g) && r.Row.IsVisible);
            g.IsVisible = any;
            if (q.Length > 0 && any) g.IsExpanded = true;
        }
    }

    /// <summary>Rebuilds what is built in code, after the language changed.</summary>
    public void Relocalize()
    {
        BuildSymbolPalette();
        Refresh();
    }

    /// <summary>Which tab is showing: adding symbols below a node only makes sense on the schema and diagram tabs (the plan has its own palette).</summary>
    public void SetTab(string header)
    {
        AddSection.IsVisible = header is "Schema" or "Diagram";
    }

    void AddSymbol(SymbolVariant v)
    {
        if (Editor == null || _session.SelectedNodeId == null) return;
        _session.Select(Editor.AddChild(_session.SelectedNodeId, v.Kind, new Dictionary<string, string>(v.Attributes)));
    }

    void AddChild()
    {
        if (Editor == null || _session.SelectedNodeId == null || KindBox.SelectedItem is not string kind) return;
        _session.Select(Editor.AddChild(_session.SelectedNodeId, kind));
    }

    void DeleteSelected()
    {
        if (Editor == null || _session.SelectedNodeId == null) return;
        var node = _diagram.Placed.FirstOrDefault(p => p.Node.Id == _session.SelectedNodeId);
        if (node == null) return;
        _session.Select(node.Parent?.Node.Id);
        Editor.Delete(node.Node.Id);
    }

    // ------------------------------------------------------------------ showing the selection

    public void Refresh()
    {
        Props.Children.Clear();
        if (_planMode && _plan.SelectedElement != null) { ShowPlanElement(_plan.SelectedElement); return; }
        var selected = _session.SelectedNodeId;
        var node = selected == null ? null : _diagram.Placed.FirstOrDefault(p => p.Node.Id == selected)?.Node;
        AddButton.IsEnabled = node != null;
        SymbolGroups.IsEnabled = SymbolSearch.IsEnabled = node != null;
        AddHint.IsVisible = node == null;
        CopyButton.IsEnabled = node != null && node.Kind != "StartNode";
        PasteButton.IsEnabled = node != null && _session.HasClipboard;
        FavSaveButton.IsEnabled = node != null && node.Kind != "StartNode" && !string.IsNullOrWhiteSpace(FavName.Text);
        FavInsertButton.IsEnabled = FavDeleteButton.IsEnabled = node != null && FavBox.SelectedItem != null;
        DeleteButton.IsEnabled = node != null && node.Kind != "StartNode";
        if (node == null) { SelTitle.Text = Loc.T("No selection"); return; }
        SelTitle.Text = node.DisplayName;
        var nodeId = node.Id;
        var defs = PropertyCatalog.For(node.Kind);
        foreach (var def in defs)
        {
            var attribute = def.Attribute;
            Props.Children.Add(PropertyEditors.Create(def,
                read: () => Editor?.Find(nodeId)?.Attribute(attribute)?.Value,
                write: value => Editor?.SetAttribute(nodeId, attribute, value),
                _commits));
        }

        // Anything else the node carries (attributes from other tools) stays editable as plain text.
        var known = defs.Select(d => d.Attribute).ToHashSet();
        foreach (var (key, _) in node.Attributes.Where(a => !known.Contains(a.Key) && !PropertyCatalog.Hidden.Contains(a.Key)))
        {
            var other = new PropertyDef(key, key, PropertyKind.Text);
            Props.Children.Add(PropertyEditors.Create(other,
                read: () => Editor?.Find(nodeId)?.Attribute(key)?.Value,
                write: value => Editor?.SetAttribute(nodeId, key, value),
                _commits));
        }
    }

    void Row(string label, Control c) =>
        Props.Children.Add(new StackPanel { Orientation = Orientation.Vertical, Children = { new TextBlock { Text = label, FontSize = 11, Opacity = 0.7 }, c } });

    void ShowPlanElement(PlanElement el)
    {
        SelTitle.Text = el.Tag;
        AddButton.IsEnabled = false; DeleteButton.IsEnabled = false;
        string Attr(string n) => el.Source?.Attribute(n)?.Value ?? "";
        const string Invariant = "0.##";
        var ci = System.Globalization.CultureInfo.InvariantCulture;

        void Number(string label, string attr, bool positive, string fallback = "")
        {
            var box = new TextBox { Text = Attr(attr) is { Length: > 0 } v ? v : fallback };
            _commits.Hook(box, () =>
            {
                if (double.TryParse(box.Text, ci, out var d) && (!positive || d > 0) && box.Text != Attr(attr))
                    Editor?.SetPlanElementAttribute(el, attr, d.ToString(Invariant, ci));
            });
            Row(label, box);
        }

        if (el.Kind == PlanElementKind.Figure)
        {
            Number(Loc.T("Width (mm)"), "Breedte", true);
            Number(Loc.T("Height (mm)"), "Hoogte", true);
            Number(Loc.T("Rotation (degrees)"), "Hoek", false);
        }
        else
            Number(Loc.T(el.Kind == PlanElementKind.Wall ? "Wall thickness (mm)" : el.Kind == PlanElementKind.Stairs ? "Stair width (mm)" : "Thickness (mm)"),
                "Breedte", true, FloorPlanReader.DefaultWallThickness.ToString());

        if (el.Kind == PlanElementKind.Door)
        {
            var type = new ComboBox { ItemsSource = new[] { "RechtsDraaiend", "LinksDraaiend", "Gat" }, SelectedItem = Attr("Type"), Width = 200 };
            type.SelectionChanged += (_, _) =>
            {
                if (type.SelectedItem is string t && t != Attr("Type")) Editor?.SetPlanElementAttribute(el, "Type", t);
            };
            Row(Loc.T("Door type"), type);
            var mirror = new CheckBox { Content = Loc.T("Mirrored"), IsChecked = Attr("Gespiegeld") == "Ja" };
            mirror.IsCheckedChanged += (_, _) =>
            {
                var v = mirror.IsChecked == true ? "Ja" : "Nee";
                if (v != Attr("Gespiegeld")) Editor?.SetPlanElementAttribute(el, "Gespiegeld", v);
            };
            Props.Children.Add(mirror);
        }
    }
}
