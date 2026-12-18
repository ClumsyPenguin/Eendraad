using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Eendraad.App.Controls;

namespace Eendraad.App.Views.Tabs;

/// <summary>The floor plan: drawing tools, placing and moving symbols, figures and pages.</summary>
public partial class PlanTab : UserControl, IZoomTab
{
    DocumentSession _session = null!;

    public PlanTab() => InitializeComponent();

    DraadEditor? Editor => _session.Editor;

    /// <summary>The plan control (for tests).</summary>
    public FloorPlanView Canvas => Plan;

    public PlanNode? SelectedNode => Plan.SelectedNode;
    public PlanElement? SelectedElement => Plan.SelectedElement;

    /// <summary>The selection on the plan changed (a node, a wall, a door ...).</summary>
    public event Action? SelectionChanged;

    public void Bind(DocumentSession session)
    {
        _session = session;
        Plan.SelectionChanged += () => { SelectionChanged?.Invoke(); UpdateSelectionButtons(); };
        Plan.NodeSelected += id => { if (_session.SelectedNodeId != id) _session.Select(id); };
        PageBox.SelectionChanged += (_, _) => Refresh();
        BuildPalette();
        SetTool(FloorPlanView.PlanTool.Select);
        UpdateSelectionButtons();
        Plan.PaletteDropped += OnPaletteDropped;

        Plan.NodeMoved += (id, x, y) => Editor?.MovePlanNode(id, x, y);
        Plan.LabelMoved += (label, x, y) => Editor?.SetPlanLabelOffset(label.Node, label.Kind, x, y);
        Plan.LabelReset += label => Editor?.ClearPlanLabelOffset(label.Node, label.Kind);
        Plan.FigureMoved += (f, x, y) => Editor?.MoveFigure(f, x, y);
        Plan.FigureResized += (f, w, h, x, y) => Editor?.ResizeFigure(f, w, h, x, y);
        Plan.ElementDrawn += (kind, a, b) =>
        {
            var page = CurrentPage();
            if (Editor != null && page != null) Editor.AddPlanElement(page, kind, a, b);
        };

        AddPageButton.Click += (_, _) => Editor?.AddPlanPage();
        DelPageButton.Click += (_, _) =>
        {
            var page = CurrentPage();
            if (Editor == null || page == null) return;
            try { Editor.DeletePlanPage(page); PageBox.SelectedIndex = 0; }
            catch (InvalidOperationException ex) { _session.Say(ex.Message); }
        };
        RotateButton.Click += (_, _) =>
        {
            if (Editor == null) return;
            if (Plan.SelectedNode is { } n) Editor.RotatePlanNode(n, n.RotationRad + Math.PI / 2);
            else if (Plan.SelectedElement is { Kind: PlanElementKind.Figure } fig)
                Editor.SetPlanElementAttribute(fig, "Hoek", ((fig.AngleDeg + 90) % 360).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
        };
        PlanDeleteButton.Click += (_, _) => DeleteSelected();
        FigureButton.Click += async (_, _) => await AddFigureAsync();

        PlanZoomIn.Click += (_, _) => ZoomBy(ZoomSupport.Step);
        PlanZoomOut.Click += (_, _) => ZoomBy(1 / ZoomSupport.Step);
        PlanZoomFit.Click += (_, _) => Fit();
        ZoomSupport.WireWheelAndPinch(PlanScroll, ZoomBy, (p, t) => Plan.IsEmptyAt(p, t));
        UpdateLabel();
    }

    public void ZoomBy(double factor) { Plan.ZoomBy(factor); UpdateLabel(); }
    public void Fit() { Plan.Fit(ZoomSupport.ViewportOf(PlanScroll)); UpdateLabel(); }
    void UpdateLabel() => PlanZoomLabel.Text = $"{Plan.Zoom / 0.05 * 100:0}%";

    // ---------------------------------------------------------------- palette

    /// <summary>Rebuilds the palette (names and tooltips) after the language changed.</summary>
    public void Relocalize() { BuildPalette(); SetTool(Plan.Tool); Refresh(); }

    StackPanel? _unplaced;
    readonly Dictionary<FloorPlanView.PlanTool, ToggleButton> _toolButtons = new();

    /// <summary>Chooses what dragging on the plan does; the palette shows the active tool and the hint says what to do.</summary>
    public void SetTool(FloorPlanView.PlanTool tool)
    {
        Plan.Tool = tool;
        foreach (var (t, button) in _toolButtons) button.IsChecked = t == tool;
        PlanHint.Text = tool switch
        {
            FloorPlanView.PlanTool.Wall => Loc.T("Drag on the plan to draw a wall"),
            FloorPlanView.PlanTool.Window => Loc.T("Drag on the plan to draw a window"),
            FloorPlanView.PlanTool.Door => Loc.T("Drag on the plan to draw a door"),
            FloorPlanView.PlanTool.Stairs => Loc.T("Drag on the plan to draw stairs"),
            _ => Loc.T("Drag to move; drag empty space to pan"),
        };
    }

    /// <summary>Rotate and delete only make sense with something selected.</summary>
    void UpdateSelectionButtons()
    {
        RotateButton.IsEnabled = Plan.SelectedNode != null || Plan.SelectedElement is { Kind: PlanElementKind.Figure };
        PlanDeleteButton.IsEnabled = Plan.SelectedNode != null || Plan.SelectedElement != null;
    }

    void BuildPalette()
    {
        Palette.Children.Clear();

        // drawing tools
        var tools = new WrapPanel();
        _toolButtons.Clear();
        foreach (var tool in Enum.GetValues<FloorPlanView.PlanTool>())
        {
            var t = tool;
            var b = new ToggleButton { Name = "Tool_" + t, Content = Loc.T(t.ToString()), Margin = new Avalonia.Thickness(0, 0, 4, 4), IsChecked = Plan.Tool == t };
            b.Click += (_, _) => SetTool(t);
            _toolButtons[t] = b;
            tools.Children.Add(b);
        }
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Draw"), tools, open: true));

        // symbols that belong on the plan but are not on this page yet
        _unplaced = new StackPanel { Spacing = 2 };
        Palette.Children.Add(PaletteBuilder.Group(Loc.T("Not on plan yet"), _unplaced, open: true));

        // furniture and fixtures
        foreach (var category in FurnitureLibrary.Categories)
        {
            var wrap = new WrapPanel();
            foreach (var item in FurnitureLibrary.All.Where(i => i.Category == category))
            {
                var it = item;
                var button = PaletteBuilder.PictureButton("Furn_" + it.Id, Loc.T("{0} ({1} x {2} cm): click to add, or drag onto the plan", Loc.T(it.Name), $"{it.WidthMm / 10:0}", $"{it.HeightMm / 10:0}"),
                    FurnitureLibrary.Thumbnail(it, 76, 60), 70, 54, () => AddFurniture(it));
                PaletteBuilder.EnableDrag(button, PaletteBuilder.FurniturePrefix + it.Id);
                wrap.Children.Add(button);
            }
            Palette.Children.Add(PaletteBuilder.Group(Loc.T(category), wrap, open: category == "Living"));
        }
    }

    /// <summary>Adds a library item to the middle of what is currently on the plan page.</summary>
    public void AddFurniture(FurnitureItem item)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        Editor.AddFurniture(page, item, ViewCenter(page));
    }

    /// <summary>A palette item was dropped on the plan: furniture is added, an electrical symbol is placed, centred on the drop point.</summary>
    void OnPaletteDropped(string payload, Pt at)
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        if (payload.StartsWith(PaletteBuilder.FurniturePrefix) && FurnitureLibrary.Find(payload[PaletteBuilder.FurniturePrefix.Length..]) is { } item)
            Editor.AddFurniture(page, item, at);
        else if (payload.StartsWith(PaletteBuilder.NodePrefix))
        {
            var id = payload[PaletteBuilder.NodePrefix.Length..];
            if (!page.Nodes.Any(n => n.NodeId == id)) Editor.PlaceNodeOnPlan(page, id, at.X, at.Y);
        }
    }

    static Pt ViewCenter(PlanPage page) =>
        PlanGeometry.For(page) is { } v ? new Pt((v.X0 + v.X1) / 2, (v.Y0 + v.Y1) / 2) : new Pt(2000, 2000);

    static readonly HashSet<string> PlanKinds = ["Contactdoos", "Schakelaar", "Lichtpunt", "Toestel", "Motor", "Zonnepaneel", "Omvormer", "DomoticaModule", "Nota"];

    void RefreshUnplaced(FloorPlan plan, PlanPage? page)
    {
        if (_unplaced == null) return;
        _unplaced.Children.Clear();
        if (Editor == null || page == null) return;
        var onPlan = plan.Pages.SelectMany(p => p.Nodes).Select(n => n.NodeId).ToHashSet();
        var all = new List<DiagramNode>();
        // notes hanging on a symbol are its label text, not something to put on the plan
        void Walk(DiagramNode n) { all.Add(n); foreach (var c in n.Children) Walk(c); foreach (var c in n.Satellites.Where(x => x.Kind != "Nota")) Walk(c); }
        foreach (var r in DiagramReader.Read(Editor.Document)) Walk(r);
        var free = all.Where(n => PlanKinds.Contains(n.Kind) && !onPlan.Contains(n.Id)).Take(60).ToList();
        if (free.Count == 0) { _unplaced.Children.Add(new TextBlock { Text = Loc.T("Everything is on the plan."), Opacity = 0.6, FontSize = 11 }); return; }
        foreach (var n in free)
        {
            var node = n;
            var text = node.Attributes.TryGetValue("Tekst", out var t) && t.Length > 0 ? $"{node.DisplayName}: {t}" : node.DisplayName;
            var b = new Button { Name = "Place_" + node.Id, Content = text, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch, FontSize = 12 };
            b.Click += (_, _) => { if (CurrentPage() is { } pg) { Editor?.PlaceNodeOnPlan(pg, node.Id, ViewCenter(pg).X, ViewCenter(pg).Y); } };
            PaletteBuilder.EnableDrag(b, PaletteBuilder.NodePrefix + node.Id);
            _unplaced.Children.Add(b);
        }
    }

    public PlanPage? CurrentPage()
    {
        if (Editor == null) return null;
        return FloorPlanReader.Read(Editor.Document).Pages.ElementAtOrDefault(Math.Max(0, PageBox.SelectedIndex));
    }

    public bool PointerIsOver => Plan.IsPointerOver;

    /// <summary>Deletes the selected symbol (removes it from the plan only) or wall/door/window/stairs/figure.</summary>
    public void DeleteSelected()
    {
        if (Editor == null) return;
        if (Plan.SelectedNode is { } n) Editor.RemoveFromPlan(n);
        else if (Plan.SelectedElement is { } e) Editor.DeletePlanElement(e);
    }

    public void Refresh()
    {
        if (Editor is not { } editor) return;
        var plan = FloorPlanReader.Read(editor.Document);
        var count = plan.Pages.Count;
        if (PageBox.ItemCount != count)
        {
            PageBox.ItemsSource = Enumerable.Range(1, count).Select(i => Loc.T("Page {0}", i)).ToList();
            PageBox.SelectedIndex = count > 0 ? 0 : -1;
        }
        var index = Math.Max(0, PageBox.SelectedIndex);
        Plan.SetPlan(plan, index);
        UpdateSelectionButtons();
        RefreshUnplaced(plan, plan.Pages.ElementAtOrDefault(index));

        // labels come from the same layout the printout uses
        var info = DocumentInfo.Read(editor.Document);
        var roots = DiagramReader.Read(editor.Document);
        if (plan.Pages.ElementAtOrDefault(index) is { } page && PlanGeometry.For(page) is { } view)
            Plan.SetLabels(PlanLabelLayout.Compute(page, AreiBuilder.Build(roots, info.Poles), PlanRenderer.IndexById(roots)), view.Scale);
        else Plan.SetLabels([], 0.05f);
        UpdateLabel();
    }

    async Task AddFigureAsync()
    {
        var page = CurrentPage();
        if (Editor == null || page == null) return;
        var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Loc.T("Add figure (PNG)"),
            FileTypeFilter = [new FilePickerFileType(Loc.T("PNG image")) { Patterns = ["*.png"] }],
        });
        if (files.Count == 0 || files[0].TryGetLocalPath() is not { } path) return;
        try
        {
            var bytes = File.ReadAllBytes(path);
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            // Fit within 900 mm on the longest side, keeping the aspect ratio.
            double k = 900.0 / Math.Max(bmp.PixelSize.Width, bmp.PixelSize.Height);
            Editor.AddFigure(page, bytes, new Pt(2000, 2000), bmp.PixelSize.Width * k, bmp.PixelSize.Height * k);
        }
        catch (Exception ex) { _session.Say(Loc.T("Could not add figure: {0}", ex.Message)); }
    }
}
