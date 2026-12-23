using Avalonia.Controls;
using Avalonia.Layout;
using Eendraad.App.Views.Tabs;
using Eendraad.Core.Rendering.Symbols;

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
    PlanTab _plan = null!;
    bool _planMode;

    public NodePanel() => InitializeComponent();

    DraadEditor? Editor => _session.Editor;

    public void Bind(DocumentSession session, EditCommits commits, PlanTab plan)
    {
        _session = session; _commits = commits; _plan = plan;
        StructureExpander.PropertyChanged += (_, e) => { if (e.Property == Expander.IsExpandedProperty && StructureExpander.IsExpanded) RefreshStructure(); };
        StructureTree.SelectionChanged += OnStructureSelected;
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

    static string CategoryOf(SymbolVariant v) => SymbolCategories.Of(v);

    readonly List<(Button Row, Expander Group, string Title)> _symbolRows = [];

    void BuildSymbolPalette()
    {
        var open = SymbolGroups.Children.OfType<Expander>().ToDictionary(g => g.Name!, g => g.IsExpanded);
        SymbolGroups.Children.Clear(); _symbolRows.Clear();
        foreach (var category in SymbolCategories.Order)
        {
            var rows = new WrapPanel();
            var group = new Expander
            {
                Name = "SymGroup_" + category, Header = SymbolCategories.Title(category), IsExpanded = open.TryGetValue("SymGroup_" + category, out var was) ? was : category is "Sockets" or "Switches" or "Lights",
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, HorizontalContentAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, Content = rows,
            };
            for (var i = 0; i < SymbolGallery.All.Count; i++)
            {
                var v = SymbolGallery.All[i];
                if (CategoryOf(v) != category) continue;
                var row = PaletteBuilder.PictureButton("Symbol_" + i, Loc.T(v.Title), SymbolGallery.Thumbnail(v), 70, 38, () => AddSymbol(v), Loc.T(v.Title));     // the floor plan's tiles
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

    /// <summary>Which tab is showing: adding symbols below a node, and the structure list, belong to the schema tab (the plan has its own palette).</summary>
    ScrollViewer? _libraryScroll;
    Border? _leftPanel;

    bool _schemaShown = true, _wide;

    /// <summary>A narrow window has no room for a panel on each side: the library then stays in the right one.</summary>
    public void SetWindowWidth(double width)
    {
        _wide = width >= 1100;
        PlaceLibrary(_schemaShown && _wide);
    }

    /// <summary>The panel left of the schema, which holds the library while that tab is shown.</summary>
    public Control LeftPanel => _leftPanel ??= new Border
    {
        Name = "LeftPanel", Width = 262, Padding = new Avalonia.Thickness(6),      // as wide as the floor plan's palette BorderThickness = new Avalonia.Thickness(0, 0, 1, 0),
        BorderBrush = Avalonia.Media.Brushes.Gray, IsVisible = false,
        Child = _libraryScroll = new ScrollViewer(),
    };

    void PlaceLibrary(bool left)
    {
        _ = LeftPanel;
        _leftPanel!.IsVisible = left;
        if (left == ReferenceEquals(_libraryScroll!.Content, Library)) return;
        if (left) { Scrolled.Children.Remove(Library); _libraryScroll.Content = Library; }
        else { _libraryScroll.Content = null; Scrolled.Children.Add(Library); }
    }

    public void SetTab(string header)
    {
        _schemaShown = header == "Schema";
        PlaceLibrary(_schemaShown && _wide);
        AddSection.IsVisible = StructureSection.IsVisible = header == "Schema";
        PlaceFavorites(header == "Floor plan" ? _plan.FavoritesSlot : Library);
        if (header != "Floor plan" && _planMode) { _planMode = false; Refresh(); }
    }

    /// <summary>On the floor plan the favorites sit with its palette, left, so that the right panel holds properties only.</summary>
    void PlaceFavorites(Panel into)
    {
        if (ReferenceEquals(FavoritesExpander.Parent, into)) return;
        (FavoritesExpander.Parent as Panel)?.Children.Remove(FavoritesExpander);
        into.Children.Add(FavoritesExpander);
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
        if (_session.FindNode(_session.SelectedNodeId) is not { } found) return;
        _session.Select(found.Parent?.Id);
        Editor.Delete(found.Node.Id);
    }

    // ------------------------------------------------------------------ the structure list

    readonly Dictionary<string, TreeViewItem> _structureItems = new();
    readonly HashSet<string> _collapsed = new();
    bool _syncingStructure;

    /// <summary>
    /// Rebuilds the list of every node of the installation (indented by what contains what) when it is open. It is the way to reach
    /// a node that the page does not draw as something clickable.
    /// </summary>
    public void RefreshStructure()
    {
        if (!StructureExpander.IsExpanded || Editor == null) return;
        _syncingStructure = true;
        _structureItems.Clear();
        var roots = DiagramReader.Read(Editor.Document);
        int Count(IEnumerable<DiagramNode> nodes) => nodes.Sum(n => 1 + Count(n.Children) + Count(n.Satellites));
        // a small installation is shown in full; a big one opens down to the circuits and the rest unfolds on demand
        var openDepth = Count(roots) <= 120 ? int.MaxValue : 5;
        TreeViewItem Build(DiagramNode n, int depth)
        {
            var label = n.Label.Length > 0 ? $"{n.DisplayName}  {n.Label}" : n.DisplayName;
            var item = new TreeViewItem
            {
                Name = "Struct_" + n.Id, Tag = n.Id, Header = new TextBlock { Text = label, FontSize = 12 },
                IsExpanded = depth < openDepth && !_collapsed.Contains(n.Id),
            };
            foreach (var c in n.Children.Concat(n.Satellites)) item.Items.Add(Build(c, depth + 1));
            _structureItems[n.Id] = item;
            return item;
        }
        StructureTree.ItemsSource = roots.Select(r => Build(r, 0)).ToList();
        _syncingStructure = false;
        SyncStructureSelection();
    }

    /// <summary>Marks the selected node in the structure list.</summary>
    public void SyncStructureSelection()
    {
        if (!StructureExpander.IsExpanded) return;
        _syncingStructure = true;
        var id = _session.SelectedNodeId;
        StructureTree.SelectedItem = id != null && _structureItems.TryGetValue(id, out var item) ? item : null;
        if (StructureTree.SelectedItem is TreeViewItem selected)
            for (var p = selected.Parent as TreeViewItem; p != null; p = p.Parent as TreeViewItem) p.IsExpanded = true;       // show where it is
        _syncingStructure = false;
    }

    void OnStructureSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (_syncingStructure || StructureTree.SelectedItem is not TreeViewItem { Tag: string id }) return;
        _session.Select(id);
    }

    // ------------------------------------------------------------------ showing the selection

    public void Refresh()
    {
        Props.Children.Clear();
        if (_planMode && _plan.SelectedElement != null) { ShowPlanElement(_plan.SelectedElement); return; }
        var selected = _session.SelectedNodeId;
        var node = _session.FindNode(selected)?.Node;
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
            var types = new[] { "RechtsDraaiend", "LinksDraaiend", "Gat" }.Select(t => new ChoiceItem(t, Loc.T(PropertyCatalog.ValueName(t)))).ToList();
            var type = new ComboBox { ItemsSource = types, SelectedItem = types.FirstOrDefault(t => t.Value == Attr("Type")), Width = 200 };
            type.SelectionChanged += (_, _) =>
            {
                if (type.SelectedItem is ChoiceItem t && t.Value != Attr("Type")) Editor?.SetPlanElementAttribute(el, "Type", t.Value);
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
