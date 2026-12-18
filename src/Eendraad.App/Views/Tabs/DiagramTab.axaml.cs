using Avalonia.Controls;

namespace Eendraad.App.Views.Tabs;

/// <summary>The generic tree view of the diagram; clicking a node selects it for editing.</summary>
public partial class DiagramTab : UserControl, IZoomTab
{
    DocumentSession _session = null!;
    IReadOnlyList<PlacedNode> _placed = [];

    public DiagramTab() => InitializeComponent();

    public IReadOnlyList<PlacedNode> Placed => _placed;

    /// <summary>The visual diagram control (for tests).</summary>
    public Controls.DiagramView Canvas => View;

    /// <summary>A node was clicked (raised before the selection changes), or null for a click on empty space.</summary>
    public event Action<PlacedNode?>? NodeClicked;

    public void Bind(DocumentSession session)
    {
        _session = session;
        View.NodeClicked += n => { NodeClicked?.Invoke(n); session.Select(n?.Node.Id); };
        DiagramZoomIn.Click += (_, _) => ZoomBy(ZoomSupport.Step);
        DiagramZoomOut.Click += (_, _) => ZoomBy(1 / ZoomSupport.Step);
        DiagramZoomFit.Click += (_, _) => Fit();
        ZoomSupport.WireWheelAndPinch(DiagramScroll, ZoomBy, (p, t) => View.IsEmptyAt(p, t));
        UpdateLabel();
    }

    /// <summary>Scrolls a node into view (with some room around it).</summary>
    public void Reveal(string nodeId)
    {
        if (_placed.FirstOrDefault(p => p.Node.Id == nodeId) is not { } n) return;
        var z = View.Zoom;
        View.BringIntoView(new Avalonia.Rect((n.X + 10) * z - 80, (n.Y + 10) * z - 60, n.W * z + 160, n.H * z + 120));
    }

    public void ZoomBy(double factor) { View.ZoomBy(factor); UpdateLabel(); }
    public void Fit() { View.Fit(ZoomSupport.ViewportOf(DiagramScroll)); UpdateLabel(); }
    void UpdateLabel() => DiagramZoomLabel.Text = $"{View.Zoom * 100:0}%";

    public void Refresh()
    {
        if (_session.Editor is not { } editor) return;
        _placed = DiagramLayout.Layout(DiagramReader.Read(editor.Document));
        View.SelectedId = _session.SelectedNodeId;
        View.SetNodes(_placed);
    }

    /// <summary>Only the highlight changed.</summary>
    public void ShowSelection()
    {
        View.SelectedId = _session.SelectedNodeId;
        View.InvalidateVisual();
    }
}
