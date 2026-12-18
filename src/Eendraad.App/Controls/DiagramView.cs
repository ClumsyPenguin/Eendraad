using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Eendraad.Core;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.App.Controls;

public sealed class DiagramView : Control
{
    IReadOnlyList<PlacedNode> _nodes = [];
    double _scale = 1;
    public string? SelectedId { get; set; }
    public event Action<PlacedNode?>? NodeClicked;
    static readonly Pen SelPen = new(new SolidColorBrush(Color.Parse("#e07000")), 2.5);
    static readonly Dictionary<string, Geometry[]> GeoCache = new();
    static readonly Pen LinePen = new(new SolidColorBrush(Color.Parse("#444")), 1);
    static readonly Pen DashPen = new(new SolidColorBrush(Color.Parse("#444")), 1, new DashStyle([4, 3], 0));
    static readonly Pen BoxPen = new(new SolidColorBrush(Color.Parse("#335")), 1);
    static readonly Pen SymPen = new(new SolidColorBrush(Color.Parse("#223")), 1.3);
    static readonly IBrush Fill = new SolidColorBrush(Color.Parse("#f4f6fa"));
    static readonly FontFamily Inter = new("Inter");
    readonly TextCache _texts = new();

    // Only what is on screen is drawn: with hundreds of nodes the rest would cost time for nothing. The scroll viewer around
    // this control is watched so the picture is drawn again when it scrolls.
    ScrollViewer? _scroll;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scroll = this.FindAncestorOfType<ScrollViewer>();
        if (_scroll != null) _scroll.ScrollChanged += OnScrolled;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_scroll != null) _scroll.ScrollChanged -= OnScrolled;
        _scroll = null;
        base.OnDetachedFromVisualTree(e);
    }

    void OnScrolled(object? sender, ScrollChangedEventArgs e) => InvalidateVisual();

    /// <summary>The part of the drawing (in diagram units) that can be seen, with some margin.</summary>
    Rect VisibleArea()
    {
        if (_scroll == null || _scroll.Viewport.Width < 1) return new Rect(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity);
        var o = _scroll.Offset; var v = _scroll.Viewport;
        return new Rect(o.X / _scale - 80, o.Y / _scale - 80, v.Width / _scale + 160, v.Height / _scale + 160);
    }

    /// <summary>Centre of a node in this control's coordinates, or null if it is not laid out.</summary>
    public Point? PointOfNode(string id)
    {
        var n = _nodes.FirstOrDefault(p => p.Node.Id == id);
        return n == null ? null : new Point((10 + n.X + n.W / 2) * _scale, (10 + n.Y + n.H / 2) * _scale);
    }

    public void SetNodes(IReadOnlyList<PlacedNode> nodes)
    {
        _nodes = nodes;
        InvalidateMeasure();
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize) =>
        _nodes.Count == 0 ? new Size(10, 10)
            : new Size((_nodes.Max(n => n.X + n.W) + 20) * _scale, (_nodes.Max(n => n.Y + n.H) + 20) * _scale);

    /// <summary>True when a point of this control (control coordinates) is not on any node.</summary>
    /// <summary>The same for a kind of pointer: a pen never pans by dragging, it is for acting.</summary>
    public bool IsEmptyAt(Point pt, PointerType type) => type != PointerType.Pen && IsEmptyAt(pt);

    public bool IsEmptyAt(Point pt)
    {
        double x = pt.X / _scale - 10, y = pt.Y / _scale - 10;
        return !_nodes.Any(n => x >= n.X && x <= n.X + n.W && y >= n.Y && y <= n.Y + n.H);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var pt = e.GetPosition(this);
        double x = pt.X / _scale - 10, y = pt.Y / _scale - 10;
        var hit = _nodes.LastOrDefault(n => x >= n.X && x <= n.X + n.W && y >= n.Y && y <= n.Y + n.H);
        SelectedId = hit?.Node.Id;
        InvalidateVisual();
        NodeClicked?.Invoke(hit);
    }

    public double Zoom => _scale;

    public void ZoomBy(double factor)
    {
        _scale = Math.Clamp(_scale * factor, 0.1, 4);
        InvalidateMeasure(); InvalidateVisual();
    }

    /// <summary>Scales the whole diagram to fit the given viewport.</summary>
    public void Fit(Size viewport)
    {
        if (_nodes.Count == 0 || viewport.Width < 10 || viewport.Height < 10) return;
        double w = _nodes.Max(n => n.X + n.W) + 20, h = _nodes.Max(n => n.Y + n.H) + 20;
        _scale = Math.Clamp(Math.Min(viewport.Width / w, viewport.Height / h), 0.1, 4);
        InvalidateMeasure(); InvalidateVisual();
    }

    double _pinchBase = 1;

    public DiagramView()
    {
        GestureRecognizers.Add(new PinchGestureRecognizer());
        AddHandler(PinchEvent, (_, e) => { ZoomBy(e.Scale / _pinchBase); _pinchBase = e.Scale; });
        AddHandler(PinchEndedEvent, (_, _) => _pinchBase = 1);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
        ZoomBy(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    public override void Render(DrawingContext ctx) => Perf.Measure("diagram render", () => RenderCore(ctx));

    void RenderCore(DrawingContext ctx)
    {
        using var _ = ctx.PushTransform(Matrix.CreateScale(_scale, _scale));
        var visible = VisibleArea();
        foreach (var n in _nodes)
        {
            if (n.Parent == null) continue;
            var p = n.Parent;
            double x1 = 10 + p.X + p.W, y1 = 10 + p.Y + p.H / 2, x2 = 10 + n.X, y2 = 10 + n.Y + n.H / 2, mx = (x1 + x2) / 2;
            if (!visible.Intersects(new Rect(Math.Min(x1, x2), Math.Min(y1, y2), Math.Abs(x2 - x1), Math.Abs(y2 - y1) + 1))) continue;
            var pen = n.IsSatellite ? DashPen : LinePen;
            ctx.DrawLine(pen, new Point(x1, y1), new Point(mx, y1));
            ctx.DrawLine(pen, new Point(mx, y1), new Point(mx, y2));
            ctx.DrawLine(pen, new Point(mx, y2), new Point(x2, y2));
        }
        foreach (var n in _nodes)
        {
            var rect = new Rect(10 + n.X, 10 + n.Y, n.W, n.H);
            if (!visible.Intersects(rect)) continue;
            ctx.DrawRectangle(Fill, n.Node.Id == SelectedId && SelectedId != null ? SelPen : BoxPen, rect, 4, 4);
            using (ctx.PushTransform(Matrix.CreateTranslation(rect.X + 4, rect.Y + 6)))
                foreach (var g in Geometries(n.Node.Kind)) ctx.DrawGeometry(null, SymPen, g);
            Text(ctx, n.Node.DisplayName, FontWeight.Bold, rect.X + 32, rect.Y + 3);
            if (n.Node.Label.Length > 0) Text(ctx, n.Node.Label, FontWeight.Normal, rect.X + 32, rect.Y + 18);
        }
    }

    void Text(DrawingContext ctx, string s, FontWeight w, double x, double y) =>
        ctx.DrawText(_texts.Get(s.Length > 18 ? s[..17] + "…" : s, Inter, w, 10, Colors.Black), new Point(x, y));

    static Geometry[] Geometries(string kind)
    {
        if (!GeoCache.TryGetValue(kind, out var g))
            GeoCache[kind] = g = SymbolLibrary.Get(kind).Select(Geometry.Parse).ToArray();
        return g;
    }
}
