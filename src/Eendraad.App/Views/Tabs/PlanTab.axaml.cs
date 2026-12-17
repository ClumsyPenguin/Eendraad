using Avalonia.Controls;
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
        Plan.SelectionChanged += () => SelectionChanged?.Invoke();
        Plan.NodeSelected += id => { if (_session.SelectedNodeId != id) _session.Select(id); };
        PageBox.SelectionChanged += (_, _) => Refresh();
        ToolBox.ItemsSource = Enum.GetNames<FloorPlanView.PlanTool>();
        ToolBox.SelectedIndex = 0;
        ToolBox.SelectionChanged += (_, _) => Plan.Tool = Enum.Parse<FloorPlanView.PlanTool>((string)ToolBox.SelectedItem!);

        Plan.NodeMoved += (id, x, y) => Editor?.MovePlanNode(id, x, y);
        Plan.LabelMoved += (label, x, y) => Editor?.SetPlanLabelOffset(label.Node, label.Kind, x, y);
        Plan.LabelReset += label => Editor?.ClearPlanLabelOffset(label.Node, label.Kind);
        Plan.FigureMoved += (f, x, y) => Editor?.MoveFigure(f, x, y);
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
        PlaceButton.Click += (_, _) =>
        {
            var page = CurrentPage();
            if (Editor == null || page == null || _session.SelectedNodeId == null) { _session.Say("Select a diagram node first."); return; }
            if (page.Nodes.Any(n => n.NodeId == _session.SelectedNodeId)) { _session.Say("Node is already on this page."); return; }
            Editor.PlaceNodeOnPlan(page, _session.SelectedNodeId, 1000, 1000);
        };
        RotateButton.Click += (_, _) =>
        {
            if (Editor != null && Plan.SelectedNode is { } n) Editor.RotatePlanNode(n, n.RotationRad + Math.PI / 2);
        };
        PlanDeleteButton.Click += (_, _) => DeleteSelected();
        FigureButton.Click += async (_, _) => await AddFigureAsync();

        PlanZoomIn.Click += (_, _) => ZoomBy(ZoomSupport.Step);
        PlanZoomOut.Click += (_, _) => ZoomBy(1 / ZoomSupport.Step);
        PlanZoomFit.Click += (_, _) => Fit();
        ZoomSupport.WireWheelAndPinch(PlanScroll, ZoomBy);
        UpdateLabel();
    }

    public void ZoomBy(double factor) { Plan.ZoomBy(factor); UpdateLabel(); }
    public void Fit() { Plan.Fit(ZoomSupport.ViewportOf(PlanScroll)); UpdateLabel(); }
    void UpdateLabel() => PlanZoomLabel.Text = $"{Plan.Zoom / 0.05 * 100:0}%";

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
            PageBox.ItemsSource = Enumerable.Range(1, count).Select(i => $"Page {i}").ToList();
            PageBox.SelectedIndex = count > 0 ? 0 : -1;
        }
        var index = Math.Max(0, PageBox.SelectedIndex);
        Plan.SetPlan(plan, index);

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
            Title = "Add figure (PNG)",
            FileTypeFilter = [new FilePickerFileType("PNG image") { Patterns = ["*.png"] }],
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
        catch (Exception ex) { _session.Say("Could not add figure: " + ex.Message); }
    }
}
