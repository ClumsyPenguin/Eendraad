using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Eendraad.Core;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.App.Controls;

public sealed class FloorPlanView : Control
{
    const double SymbolScale = 14;
    FloorPlan? _plan;
    int _page;
    double _scale = 0.05; // px per mm
    bool _userZoomed;
    PlanNode? _drag;
    Pt _dragPos;
    // one decoded picture per figure, keyed on its XML element: every read of the plan hands out a new byte[]
    readonly Dictionary<object, (byte[] Data, Bitmap? Picture)> _bitmaps = new();
    static readonly Dictionary<string, Geometry[]> Geo = new();

    public string? SelectedNodeId { get; set; }
    public event Action<string, double, double>? NodeMoved;

    /// <summary>Something from the palette was dropped: its payload ("furn:id" / "node:id") and the spot in millimetres.</summary>
    public event Action<string, Pt>? PaletteDropped;

    /// <summary>Handles a drop at a point of this control (control coordinates); also used by tests.</summary>
    public void DropPayload(string payload, Point controlPoint) =>
        PaletteDropped?.Invoke(payload, new Pt(controlPoint.X / _scale, controlPoint.Y / _scale));

    void WireDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.TryGetText() is { } t && (t.StartsWith("furn:") || t.StartsWith("node:") || t.StartsWith("sym:")) ? DragDropEffects.Copy : DragDropEffects.None;
        });
        AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            if (e.DataTransfer.TryGetText() is { } t && (t.StartsWith("furn:") || t.StartsWith("node:") || t.StartsWith("sym:")))
            { DropPayload(t, e.GetPosition(this)); e.Handled = true; }
        });
    }

    // ---- setting the scale of a background: click two points whose real distance is known
    Pt? _calA, _calB, _calHover;

    /// <summary>Both points of the measurement have been clicked: the two points in plan millimetres.</summary>
    public event Action<Pt, Pt>? CalibrationPicked;

    public void ClearCalibration() { _calA = _calB = _calHover = null; InvalidateVisual(); }

    void PickCalibrationPoint(Point p)
    {
        var q = new Pt(p.X / _scale, p.Y / _scale);
        if (_calA == null || _calB != null) { _calA = q; _calB = null; }
        else { _calB = q; CalibrationPicked?.Invoke(_calA.Value, q); }
        InvalidateVisual();
    }

    // ---- symbol labels (reference "T1" and note text): drawn from the shared layout, draggable, double-click resets
    IReadOnlyList<PlanLabel> _labels = [];
    float _printScale = 0.05f;
    PlanLabel? _dragLabel, _hoverLabel;
    Pt _labelGrab, _labelDelta;

    /// <summary>Labels of the page being shown (for tests and hit testing).</summary>
    public IReadOnlyList<PlanLabel> Labels => _labels;

    /// <summary>A label was dragged: the node, which label, and its new offset from the symbol in millimetres.</summary>
    public event Action<PlanLabel, double, double>? LabelMoved;
    public event Action<PlanLabel>? LabelReset;

    public void SetLabels(IReadOnlyList<PlanLabel> labels, float printScale)
    {
        _labels = labels; _printScale = Math.Max(printScale, 0.001f);
        _hoverLabel = null; _dragLabel = null;
        InvalidateVisual();
    }

    PlanLabel? HitLabel(Point p)
    {
        double x = p.X / _scale, y = p.Y / _scale, pad = (_coarse ? 10 : 2) / _scale;
        return _labels.LastOrDefault(l => x >= l.RectMm.Left - pad && x <= l.RectMm.Right + pad && y >= l.RectMm.Top - pad && y <= l.RectMm.Bottom + pad);
    }
    public event Action<string>? NodeSelected;

    public void SetPlan(FloorPlan? plan, int page)
    {
        var keep = SelectedElement?.Source;
        var firstShow = _plan == null && plan != null;
        _plan = plan; _page = Math.Clamp(page, 0, Math.Max(0, (plan?.Pages.Count ?? 1) - 1));
        // Until the user zooms, fit the plan into roughly the visible area.
        if (_plan != null && (firstShow || !_userZoomed)) _scale = Math.Clamp(Math.Min(900 / Math.Max(1, _plan.Width), 560 / Math.Max(1, _plan.Height)), 0.01, 0.3);
        DropUnusedBitmaps();
        SelectedElement = keep == null ? null : _plan?.Pages.ElementAtOrDefault(_page)?.Elements.FirstOrDefault(e => ReferenceEquals(e.Source, keep));
        InvalidateMeasure(); InvalidateVisual();
    }

    /// <summary>The size of the plan in millimetres: the page size from the file, or more when a picture reaches beyond it.</summary>
    (double Width, double Height) ContentSize()
    {
        if (_plan == null) return (10, 10);
        double w = _plan.Width, h = _plan.Height;
        if (_page < _plan.Pages.Count)
            foreach (var f in _plan.Pages[_page].Elements.Where(f => f.Kind == PlanElementKind.Figure))
            {
                w = Math.Max(w, f.P1.X + f.Width / 2 + 200);
                h = Math.Max(h, f.P1.Y + f.Height / 2 + 200);
            }
        return (w, h);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_plan == null) return new Size(10, 10);
        var (w, h) = ContentSize();
        return new Size(w * _scale, h * _scale);
    }

    public double Zoom => _scale;

    public void ZoomBy(double factor)
    {
        _userZoomed = true;
        _scale = Math.Clamp(_scale * factor, 0.005, 0.5);
        InvalidateMeasure(); InvalidateVisual();
    }

    /// <summary>Scales the plan page to fit the given viewport.</summary>
    public void Fit(Size viewport)
    {
        if (_plan == null || viewport.Width < 10 || viewport.Height < 10) return;
        _userZoomed = true;
        _scale = Math.Clamp(Math.Min(viewport.Width / Math.Max(1, _plan.Width), viewport.Height / Math.Max(1, _plan.Height)), 0.005, 0.5);
        InvalidateMeasure(); InvalidateVisual();
    }

    double _pinchBase = 1;

    public FloorPlanView()
    {
        GestureRecognizers.Add(new PinchGestureRecognizer());
        AddHandler(PinchEvent, (_, e) => { ZoomBy(e.Scale / _pinchBase); _pinchBase = e.Scale; });
        AddHandler(PinchEndedEvent, (_, _) => _pinchBase = 1);
        WireDrop();
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) && !e.KeyModifiers.HasFlag(KeyModifiers.Meta)) return;
        ZoomBy(e.Delta.Y > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }

    /// <summary>Converts a plan position in millimetres to control coordinates.</summary>
    public Point ToControl(double xMm, double yMm) => new(xMm * _scale, yMm * _scale);

    public enum PlanTool { Select, Wall, Window, Door, Stairs, Calibrate }

    public PlanTool Tool { get; set; } = PlanTool.Select;
    public PlanElement? SelectedElement { get; private set; }
    public PlanNode? SelectedNode => _plan?.Pages.ElementAtOrDefault(_page)?.Nodes.FirstOrDefault(n => n.NodeId == SelectedNodeId);
    public event Action<PlanElementKind, Pt, Pt>? ElementDrawn;
    public event Action? SelectionChanged;

    Pt? _drawStart, _drawEnd;
    // ---- resizing a selected figure by its handles (corners keep the proportions unless Shift is held)
    static readonly (int X, int Y)[] HandleDirs = [(-1, -1), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0)];
    PlanElement? _resizeFig;
    (int X, int Y) _resizeDir;
    double _resizeW, _resizeH;
    Pt _resizeCenter;

    /// <summary>The figure was resized: figure, new width and height, new centre (all millimetres).</summary>
    public event Action<PlanElement, double, double, double, double>? FigureResized;

    static Pt Rotate(double x, double y, double deg)
    {
        var r = deg * Math.PI / 180; double c = Math.Cos(r), s = Math.Sin(r);
        return new Pt(x * c - y * s, x * s + y * c);
    }

    /// <summary>Handle positions of a figure in plan millimetres, in the order of <see cref="HandleDirs"/>.</summary>
    public static IReadOnlyList<Pt> HandlePositions(PlanElement f) => HandleDirs.Select(d =>
    {
        var o = Rotate(d.X * f.Width / 2, d.Y * f.Height / 2, f.AngleDeg);
        return new Pt(f.P1.X + o.X, f.P1.Y + o.Y);
    }).ToList();

    /// <summary>Which handle of the selected figure is under a control-space point (null if none).</summary>
    (int X, int Y)? HitHandle(Point p)
    {
        if (SelectedElement is not { Kind: PlanElementKind.Figure } f) return null;
        var pos = HandlePositions(f);
        double x = p.X / _scale, y = p.Y / _scale, r = (_coarse ? 22 : 9) / _scale;
        for (var i = 0; i < pos.Count; i++)
            if (Math.Abs(pos[i].X - x) <= r && Math.Abs(pos[i].Y - y) <= r) return HandleDirs[i];
        return null;
    }

    void ResizeTo(Point p, bool keepProportions)
    {
        var f = _resizeFig!; var (sx, sy) = _resizeDir;
        double dx = p.X / _scale - f.P1.X, dy = p.Y / _scale - f.P1.Y;
        var r = -f.AngleDeg * Math.PI / 180;
        double lx = dx * Math.Cos(r) - dy * Math.Sin(r), ly = dx * Math.Sin(r) + dy * Math.Cos(r);   // pointer in the figure's own axes
        double w = sx != 0 ? sx * lx + f.Width / 2 : f.Width, h = sy != 0 ? sy * ly + f.Height / 2 : f.Height;
        if (sx != 0 && sy != 0 && keepProportions)
        {
            var k = Math.Max(w / f.Width, h / f.Height);
            w = f.Width * k; h = f.Height * k;
        }
        w = Math.Max(100, Math.Round(w / 10) * 10); h = Math.Max(100, Math.Round(h / 10) * 10);
        // the edge opposite the handle stays where it is, so the centre moves by half the change
        var shift = Rotate(sx * (w - f.Width) / 2, sy * (h - f.Height) / 2, f.AngleDeg);
        _resizeW = w; _resizeH = h; _resizeCenter = new Pt(f.P1.X + shift.X, f.P1.Y + shift.Y);
    }

    PlanElement? _dragFig;
    Pt _figPos, _figGrab;
    public event Action<PlanElement, double, double>? FigureMoved;

    static Pt Snap(Point p, double scale) => new(Math.Round(p.X / scale / 50) * 50, Math.Round(p.Y / scale / 50) * 50);

    /// <summary>True when the Select tool is active and nothing (symbol, label, handle, wall, figure) is under the point.</summary>
    // A finger or a pen is less precise than a mouse: bigger handles and label areas while one of them is in use.
    bool _coarse;

    /// <summary>
    /// Where dragging should move the picture instead of acting: on nothing, with the Select tool. A finger also pans with a
    /// drawing tool active (fingers never draw), and a pen never pans.
    /// </summary>
    public bool IsEmptyAt(Point p, PointerType type)
    {
        _coarse = type != PointerType.Mouse;
        if (type == PointerType.Pen || _plan == null) return false;
        if (type == PointerType.Touch && Tool is not (PlanTool.Select or PlanTool.Calibrate)) return true;
        return Tool != PlanTool.Calibrate && IsEmptyAt(p);
    }

    public bool IsEmptyAt(Point p) =>
        Tool == PlanTool.Select && _plan != null && HitHandle(p) == null && HitLabel(p) == null && HitNode(p) == null && HitElement(p) == null;

    /// <param name="share">1 = the whole symbol area; a smaller share is its centre only (used to let the centre win over a nearby label).</param>
    PlanNode? HitNode(Point p, double share = 1)
    {
        if (_plan == null || _page >= _plan.Pages.Count) return null;
        double x = p.X / _scale, y = p.Y / _scale, r = SymbolScale * 12 * 0.9 * share;
        return _plan.Pages[_page].Nodes.LastOrDefault(n => Math.Abs(n.Position.X - x) <= r && Math.Abs(n.Position.Y - y) <= r);
    }

    PlanElement? HitElement(Point p)
    {
        if (_plan == null || _page >= _plan.Pages.Count) return null;
        double x = p.X / _scale, y = p.Y / _scale;
        var elements = _plan.Pages[_page].Elements;
        var wall = elements.LastOrDefault(e =>
        {
            if (e.Kind is PlanElementKind.Figure or PlanElementKind.Area) return false;
            double dx = e.P2.X - e.P1.X, dy = e.P2.Y - e.P1.Y, l2 = dx * dx + dy * dy;
            double t = l2 < 1 ? 0 : Math.Clamp(((x - e.P1.X) * dx + (y - e.P1.Y) * dy) / l2, 0, 1);
            double px = e.P1.X + t * dx - x, py = e.P1.Y + t * dy - y;
            return Math.Sqrt(px * px + py * py) <= Math.Max(e.Thickness / 2, 150);
        });
        if (wall != null) return wall;
        return elements.LastOrDefault(e =>
        {
            if (e.Kind != PlanElementKind.Figure || (e.IsBackground && e.IsLocked)) return false;          // a locked background is not there for the pointer
            double a = -e.AngleDeg * Math.PI / 180, ox = x - e.P1.X, oy = y - e.P1.Y;
            double lx = ox * Math.Cos(a) - oy * Math.Sin(a), ly = ox * Math.Sin(a) + oy * Math.Cos(a);
            return Math.Abs(lx) <= e.Width / 2 && Math.Abs(ly) <= e.Height / 2;
        });
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        var pt = e.GetPosition(this);
        _coarse = e.Pointer.Type != PointerType.Mouse;
        if (Tool == PlanTool.Calibrate) { PickCalibrationPoint(pt); return; }
        if (Tool != PlanTool.Select)
        {
            if (e.Pointer.Type == PointerType.Touch) return;          // a finger pans (the scroll area handles it); it does not draw
            _drawStart = _drawEnd = Snap(pt, _scale);
            e.Pointer.Capture(this);
            return;
        }
        if (HitHandle(pt) is { } handle && SelectedElement is { } selFig)
        {
            _resizeFig = selFig; _resizeDir = handle;
            _resizeW = selFig.Width; _resizeH = selFig.Height; _resizeCenter = selFig.P1;
            e.Pointer.Capture(this);
            return;
        }
        var hit = HitNode(pt);
        // a label next to a symbol must not steal a press on the symbol itself: the symbol's centre wins, then labels, then the rest of the symbol
        if (HitNode(pt, 0.5) == null && HitLabel(pt) is { } label)
        {
            if (e.ClickCount >= 2) { if (label.Manual) LabelReset?.Invoke(label); return; }
            SelectedNodeId = label.Node.NodeId; SelectedElement = null;
            NodeSelected?.Invoke(label.Node.NodeId); SelectionChanged?.Invoke();
            _dragLabel = label; _labelGrab = new Pt(pt.X / _scale, pt.Y / _scale); _labelDelta = default;
            e.Pointer.Capture(this);
            return;
        }
        SelectedNodeId = hit?.NodeId;
        SelectedElement = hit == null ? HitElement(pt) : null;
        if (SelectedElement is { Kind: PlanElementKind.Figure } fg)
        {
            _dragFig = fg; _figPos = fg.P1;
            _figGrab = new Pt(pt.X / _scale - fg.P1.X, pt.Y / _scale - fg.P1.Y);
            e.Pointer.Capture(this);
        }
        if (hit != null)
        {
            _drag = hit; _dragPos = hit.Position;
            e.Pointer.Capture(this);
            NodeSelected?.Invoke(hit.NodeId);
        }
        SelectionChanged?.Invoke();
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        var p = e.GetPosition(this);
        if (Tool == PlanTool.Calibrate && _calA != null && _calB == null) { _calHover = new Pt(p.X / _scale, p.Y / _scale); InvalidateVisual(); }
        if (_resizeFig != null) { ResizeTo(p, !e.KeyModifiers.HasFlag(KeyModifiers.Shift)); InvalidateVisual(); return; }
        if (Tool == PlanTool.Select && _resizeFig == null && HitHandle(p) is { } hover)
        {
            Cursor = new Cursor(hover.X == 0 ? StandardCursorType.SizeNorthSouth : hover.Y == 0 ? StandardCursorType.SizeWestEast : StandardCursorType.BottomRightCorner);
            return;
        }
        if (_dragLabel != null)
        {
            _labelDelta = new Pt(p.X / _scale - _labelGrab.X, p.Y / _scale - _labelGrab.Y);
            InvalidateVisual();
            return;
        }
        if (Tool == PlanTool.Select && _drag == null && _dragFig == null && _drawStart == null)
        {
            var over = HitLabel(p);
            if (!ReferenceEquals(over, _hoverLabel))
            {
                _hoverLabel = over;
                Cursor = over != null ? new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand) : Avalonia.Input.Cursor.Default;
                InvalidateVisual();
            }
        }
        if (_drawStart is { } s)
        {
            var end = Snap(p, _scale);
            // Lock to an axis when nearly straight.
            if (Math.Abs(end.X - s.X) < 100) end = end with { X = s.X };
            else if (Math.Abs(end.Y - s.Y) < 100) end = end with { Y = s.Y };
            _drawEnd = end;
            InvalidateVisual();
            return;
        }
        if (_dragFig != null)
        {
            _figPos = new Pt(Math.Round((p.X / _scale - _figGrab.X) / 10) * 10, Math.Round((p.Y / _scale - _figGrab.Y) / 10) * 10);
            InvalidateVisual();
            return;
        }
        if (_drag == null) return;
        _dragPos = new Pt(Math.Round(p.X / _scale / 10) * 10, Math.Round(p.Y / _scale / 10) * 10);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        if (_resizeFig is { } resized)
        {
            _resizeFig = null;
            e.Pointer.Capture(null);
            if (_resizeW != resized.Width || _resizeH != resized.Height)
                FigureResized?.Invoke(resized, _resizeW, _resizeH, _resizeCenter.X, _resizeCenter.Y);
            InvalidateVisual();
            return;
        }
        if (_dragLabel is { } dragged)
        {
            var moved = _labelDelta; _dragLabel = null; _labelDelta = default;
            e.Pointer.Capture(null);
            InvalidateVisual();
            if (Math.Abs(moved.X * _scale) >= 1 || Math.Abs(moved.Y * _scale) >= 1)                 // a click, not a drag
                LabelMoved?.Invoke(dragged, dragged.DxMm + moved.X, dragged.DyMm + moved.Y);
            return;
        }
        if (_drawStart is { } s && _drawEnd is { } en)
        {
            _drawStart = _drawEnd = null;
            e.Pointer.Capture(null);
            var len = Math.Sqrt((en.X - s.X) * (en.X - s.X) + (en.Y - s.Y) * (en.Y - s.Y));
            var kind = Tool switch
            {
                PlanTool.Wall => PlanElementKind.Wall, PlanTool.Window => PlanElementKind.Window,
                PlanTool.Door => PlanElementKind.Door, _ => PlanElementKind.Stairs,
            };
            if (len >= 100) ElementDrawn?.Invoke(kind, s, en);
            InvalidateVisual();
            return;
        }
        if (_dragFig != null)
        {
            var f = _dragFig; _dragFig = null;
            e.Pointer.Capture(null);
            if (_figPos != f.P1) FigureMoved?.Invoke(f, _figPos.X, _figPos.Y);
            return;
        }
        if (_drag == null) return;
        var d = _drag; _drag = null;
        e.Pointer.Capture(null);
        if (_dragPos != d.Position) NodeMoved?.Invoke(d.NodeId, _dragPos.X, _dragPos.Y);
    }

    public override void Render(DrawingContext ctx) => Perf.Measure("plan render", () => RenderCore(ctx));

    // brushes, pens and laid-out texts are made once, not on every redraw
    static readonly Color AccentColor = Color.Parse("#e07000");
    static readonly IBrush DarkBrush = new SolidColorBrush(Color.Parse("#222")).ToImmutable();
    static readonly IBrush AccentBrush = new SolidColorBrush(AccentColor).ToImmutable();
    static readonly IBrush AccentGlowBrush = new SolidColorBrush(Color.FromArgb(90, 224, 112, 0)).ToImmutable();
    static readonly IBrush DrawingBrush = new SolidColorBrush(Color.Parse("#2060d0")).ToImmutable();
    static readonly Pen SymbolPen = new(new SolidColorBrush(Color.Parse("#a00")).ToImmutable(), 2, lineCap: PenLineCap.Round);
    static readonly Pen SelectedSymbolPen = new(AccentBrush, 4);
    readonly TextCache _texts = new();

    void RenderCore(DrawingContext ctx)
    {
        if (_plan == null || _page >= _plan.Pages.Count) return;
        var family = Avalonia.Controls.Documents.TextElement.GetFontFamily(this);
        var (contentW, contentH) = ContentSize();
        ctx.DrawRectangle(Brushes.White, null, new Rect(0, 0, contentW * _scale, contentH * _scale));
        using var _ = ctx.PushTransform(Matrix.CreateScale(_scale, _scale));
        var page = _plan.Pages[_page];
        var dark = DarkBrush;

        // a background (an architect's plan, say) lies under everything else, the areas included
        foreach (var f in page.Elements.Where(f => f.Kind == PlanElementKind.Figure && f.Image != null && f.IsBackground)) DrawFigure(f);
        foreach (var area in page.Elements.Where(a => a.Kind == PlanElementKind.Area))
        {
            var argb = (uint)(area.Color ?? unchecked((int)0xFF808080));
            var col = Color.FromArgb((byte)Math.Clamp(255 * (1 - area.Transparency / 100), 0, 255), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            using var __a = ctx.PushTransform(Matrix.CreateTranslation(-area.P1.X, -area.P1.Y) * Matrix.CreateRotation(area.AngleDeg * Math.PI / 180) * Matrix.CreateTranslation(area.P1.X, area.P1.Y));
            ctx.DrawRectangle(new SolidColorBrush(col), null, new Rect(area.P1.X - area.Width / 2, area.P1.Y - area.Height / 2, area.Width, area.Height));
        }
        void DrawFigure(PlanElement f)
        {
            var bmp = Picture(f);
            if (bmp == null) return;
            var resizing = _resizeFig != null && ReferenceEquals(_resizeFig.Source, f.Source);
            var c = resizing ? _resizeCenter : _dragFig != null && ReferenceEquals(_dragFig.Source, f.Source) ? _figPos : f.P1;
            double fw = resizing ? _resizeW : f.Width, fh = resizing ? _resizeH : f.Height;
            using var __ = ctx.PushTransform(Matrix.CreateTranslation(-c.X, -c.Y) * Matrix.CreateRotation(f.AngleDeg * Math.PI / 180) * Matrix.CreateTranslation(c.X, c.Y));
            var rect = new Rect(c.X - fw / 2, c.Y - fh / 2, fw, fh);
            using (f.IsBackground ? ctx.PushOpacity(f.Opacity) : default)
                ctx.DrawImage(bmp, rect);
            if (SelectedElement != null && ReferenceEquals(SelectedElement.Source, f.Source))
            {
                var accent = AccentBrush;
                ctx.DrawRectangle(null, new Pen(accent, 20), rect);
                // handles: a constant on-screen size whatever the zoom
                var hs = (_coarse ? 18 : 9) / _scale;
                foreach (var (dx, dy) in HandleDirs)
                    ctx.DrawRectangle(Brushes.White, new Pen(accent, 2 / _scale), new Rect(c.X + dx * fw / 2 - hs / 2, c.Y + dy * fh / 2 - hs / 2, hs, hs));
            }
        }
        // ordinary pictures such as furniture come after the areas
        foreach (var f in page.Elements.Where(f => f.Kind == PlanElementKind.Figure && f.Image != null && !f.IsBackground)) DrawFigure(f);

        // walls first, so that doors and windows are never painted over by a wall drawn later
        foreach (var w in page.Elements.Where(e => e.Kind == PlanElementKind.Wall))
        {
            var (start, end) = WallJoins.Corners(w, page.Elements);
            var (p, q) = WallJoins.Extend(w, start / 2, end / 2);
            ctx.DrawLine(new Pen(dark, w.Thickness), new Point(p.X, p.Y), new Point(q.X, q.Y));
        }
        foreach (var e in page.Elements)
        {
            var a = new Point(e.P1.X, e.P1.Y); var b = new Point(e.P2.X, e.P2.Y);
            switch (e.Kind)
            {
                case PlanElementKind.Window:
                    ctx.DrawLine(new Pen(dark, e.Thickness), a, b);
                    ctx.DrawLine(new Pen(Brushes.White, e.Thickness * 0.55), a, b);
                    ctx.DrawLine(new Pen(dark, 20), a, b);
                    break;
                case PlanElementKind.Door when e.DoorType == "Gat":
                    ctx.DrawLine(new Pen(Brushes.White, WallJoins.GapThickness(e, page.Elements) + 10), a, b);
                    break;
                case PlanElementKind.Door when FloorPlanSvg.DoorGeometry(e) is { } d:
                    ctx.DrawLine(new Pen(Brushes.White, WallJoins.GapThickness(e, page.Elements) + 10), a, b);
                    ctx.DrawLine(new Pen(dark, 45, lineCap: PenLineCap.Round), new Point(d.OpenLeafStart.X, d.OpenLeafStart.Y), new Point(d.Free.X, d.Free.Y));
                    break;
                case PlanElementKind.GarageDoor:
                    ctx.DrawLine(new Pen(Brushes.White, WallJoins.GapThickness(e, page.Elements) + 10), a, b);
                    ctx.DrawLine(new Pen(dark, 50), a, b);
                    break;
                case PlanElementKind.Stairs: DrawStairs(ctx, e, dark); break;
            }
        }

        if (SelectedElement is { } se && se.Kind != PlanElementKind.Figure)
            ctx.DrawLine(new Pen(AccentGlowBrush, Math.Max(se.Thickness, 80) + 60, lineCap: PenLineCap.Round),
                new Point(se.P1.X, se.P1.Y), new Point(se.P2.X, se.P2.Y));
        if (_drawStart is { } ds && _drawEnd is { } de)
            ctx.DrawLine(new Pen(DrawingBrush, Tool == PlanTool.Wall ? 200 : 140), new Point(ds.X, ds.Y), new Point(de.X, de.Y));
        var red = SymbolPen;
        var sel = SelectedSymbolPen;
        foreach (var n in page.Nodes)
        {
            var pos = _drag?.NodeId == n.NodeId ? _dragPos : n.Position;
            if (n.Kind == "Nota" && !string.IsNullOrEmpty(n.Text))
            {
                // A note on the plan is a room name: draw it as readable text, not as a symbol.
                var ft = _texts.Get(n.Text, family, FontWeight.Normal, 15 / _scale, n.NodeId == SelectedNodeId ? AccentColor : Colors.Black);
                ctx.DrawText(ft, new Point(pos.X - ft.Width / 2, pos.Y - ft.Height / 2));
                continue;
            }
            var m = Matrix.CreateTranslation(-12, -12) * Matrix.CreateScale(SymbolScale, SymbolScale)
                    * Matrix.CreateRotation(n.RotationRad) * Matrix.CreateTranslation(pos.X, pos.Y);
            using var __ = ctx.PushTransform(m);
            ctx.DrawRectangle(Brushes.White, n.NodeId == SelectedNodeId ? sel : null, new Rect(0, 0, 24, 24));
            foreach (var geo in Geometries(n)) ctx.DrawGeometry(null, red, geo);
        }

        // labels, in millimetre space: their size is the printed size, so they grow and shrink with the plan
        var orange = new Pen(AccentBrush, 2 / _scale);
        foreach (var l in _labels)
        {
            var shift = ReferenceEquals(l, _dragLabel) ? _labelDelta : default;
            double ox = l.Node.Position.X + l.DxMm + shift.X, oy = l.Node.Position.Y + l.DyMm + shift.Y;
            var size = (l.Kind == PlanLabelKind.Reference ? PlanLabelLayout.RefPt : PlanLabelLayout.TextPt) / _printScale;
            var ft = _texts.Get(l.Text, family, FontWeight.Normal, size, Colors.Black);
            if (l.Kind == PlanLabelKind.Reference) ctx.DrawText(ft, new Point(ox, oy - ft.Baseline));
            else
            {
                // vertical text reads upwards from its origin
                using var rot = ctx.PushTransform(Matrix.CreateRotation(-Math.PI / 2) * Matrix.CreateTranslation(ox, oy));
                ctx.DrawText(ft, new Point(0, -ft.Baseline));
            }
            if (ReferenceEquals(l, _hoverLabel) || ReferenceEquals(l, _dragLabel))
                ctx.DrawRectangle(null, orange, new Rect(l.RectMm.Left + shift.X, l.RectMm.Top + shift.Y, l.RectMm.Width, l.RectMm.Height));
        }

        // the two points being measured to set the scale of a background
        if (_calA is { } ca)
        {
            var mark = 12 / _scale;
            var calPen = new Pen(DrawingBrush, 2 / _scale);
            void Cross(Pt q) { ctx.DrawLine(calPen, new Point(q.X - mark, q.Y), new Point(q.X + mark, q.Y)); ctx.DrawLine(calPen, new Point(q.X, q.Y - mark), new Point(q.X, q.Y + mark)); }
            Cross(ca);
            if ((_calB ?? _calHover) is { } cb)
            {
                ctx.DrawLine(new Pen(DrawingBrush, 2 / _scale, new DashStyle([4, 3], 0)), new Point(ca.X, ca.Y), new Point(cb.X, cb.Y));
                if (_calB != null) Cross(cb);
            }
        }
    }

    static void DrawStairs(DrawingContext ctx, PlanElement e, IBrush dark)
    {
        double dx = e.P2.X - e.P1.X, dy = e.P2.Y - e.P1.Y, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1) return;
        double ux = dx / len, uy = dy / len, nx = -uy * e.Thickness / 2, ny = ux * e.Thickness / 2;
        var pen = new Pen(dark, 20);
        Point P(double x, double y) => new(x, y);
        ctx.DrawLine(pen, P(e.P1.X + nx, e.P1.Y + ny), P(e.P2.X + nx, e.P2.Y + ny));
        ctx.DrawLine(pen, P(e.P2.X + nx, e.P2.Y + ny), P(e.P2.X - nx, e.P2.Y - ny));
        ctx.DrawLine(pen, P(e.P2.X - nx, e.P2.Y - ny), P(e.P1.X - nx, e.P1.Y - ny));
        ctx.DrawLine(pen, P(e.P1.X - nx, e.P1.Y - ny), P(e.P1.X + nx, e.P1.Y + ny));
        int steps = Math.Max(2, (int)(len / 250));
        for (var i = 1; i < steps; i++)
        {
            double t = (double)i / steps, cx = e.P1.X + dx * t, cy = e.P1.Y + dy * t;
            ctx.DrawLine(new Pen(dark, 10), P(cx + nx, cy + ny), P(cx - nx, cy - ny));
        }
    }

    /// <summary>The decoded pictures being held (for tests).</summary>
    public IReadOnlyList<Bitmap> CachedBitmaps => _bitmaps.Values.Select(v => v.Picture).OfType<Bitmap>().ToList();

    static object BitmapKey(PlanElement f) => (object?)f.Source ?? f.Image!;

    Bitmap? Picture(PlanElement f)
    {
        var key = BitmapKey(f);
        var data = f.Image!;
        if (_bitmaps.TryGetValue(key, out var held))
        {
            if (ReferenceEquals(held.Data, data)) return held.Picture;
            if (held.Data.AsSpan().SequenceEqual(data)) { _bitmaps[key] = (data, held.Picture); return held.Picture; }
            held.Picture?.Dispose();
        }
        Bitmap? picture;
        try { using var ms = new MemoryStream(data); picture = new Bitmap(ms); } catch { picture = null; }
        _bitmaps[key] = (data, picture);
        return picture;
    }

    /// <summary>Frees the pictures of figures that are no longer in the plan: deleted, replaced, or of another document.</summary>
    void DropUnusedBitmaps()
    {
        var used = _plan?.Pages.SelectMany(p => p.Elements).Where(e => e.Image != null).Select(BitmapKey).ToHashSet() ?? [];
        foreach (var key in _bitmaps.Keys.Where(k => !used.Contains(k)).ToList())
        {
            _bitmaps[key].Picture?.Dispose();
            _bitmaps.Remove(key);
        }
    }

    static Geometry[] Geometries(PlanNode n)
    {
        var paths = SymbolLibrary.Get(n);
        var key = string.Join("|", paths);       // variants of one kind (a siren, a storage heater) have their own drawing
        if (!Geo.TryGetValue(key, out var g)) Geo[key] = g = paths.Select(Geometry.Parse).ToArray();
        return g;
    }
}
