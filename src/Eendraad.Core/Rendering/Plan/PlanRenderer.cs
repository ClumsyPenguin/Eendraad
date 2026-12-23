using Eendraad.Core.Rendering.Page;
using SkiaSharp;
using static Eendraad.Core.Rendering.Page.PageGeometry;
using static Eendraad.Core.Rendering.Page.DrawHelpers;
using static Eendraad.Core.Rendering.Symbols.ItemSymbols;

namespace Eendraad.Core.Rendering.Plan;

/// <summary>Draws a situation plan page: walls, doors, symbols and their labels.</summary>
public static class PlanRenderer
{
    public static bool HasContent(PlanPage p) => p.Elements.Count > 0 || p.Nodes.Count > 0;

    public static void Draw(SKCanvas c, SKTypeface regular, SKTypeface bold, PlanPage page, AreiDocument arei, IReadOnlyDictionary<string, DiagramNode> byId)
    {
        var cx = new Ctx(regular, bold);
        if (PlanGeometry.For(page) is not { } view) return;
        double x0 = view.X0, y0 = view.Y0;
        var s = view.Scale;
        float offX = view.OffX, offY = view.OffY;
        SKPoint P(Pt p) => view.ToPage(p);

        // --- walls, windows, doors, stairs, furniture: drawn in millimetre space
        c.Save();
        c.ClipRect(new SKRect(12, 12, W - 12, 492));
        c.Translate(offX, offY); c.Scale(s); c.Translate((float)-x0, (float)-y0);
        using var dark = new SKPaint { Color = SKColors.Black, IsAntialias = true, Style = SKPaintStyle.Stroke };
        using var grey = new SKPaint { Color = new SKColor(0x9A, 0x9A, 0x9A), IsAntialias = true, Style = SKPaintStyle.Stroke };
        using var white = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke };
        void Line(SKPaint p, double w, Pt a, Pt b) { p.StrokeWidth = (float)w; c.DrawLine((float)a.X, (float)a.Y, (float)b.X, (float)b.Y, p); }

        foreach (var area in page.Elements.Where(e => e.Kind == PlanElementKind.Area))
        {
            var argb = (uint)(area.Color ?? unchecked((int)0xFF808080));
            var col = new SKColor((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)Math.Clamp(255 * (1 - area.Transparency / 100), 0, 255));
            using var fill = new SKPaint { Color = col, Style = SKPaintStyle.Fill, IsAntialias = true };
            c.Save();
            c.RotateDegrees((float)area.AngleDeg, (float)area.P1.X, (float)area.P1.Y);
            c.DrawRect((float)(area.P1.X - area.Width / 2), (float)(area.P1.Y - area.Height / 2), (float)area.Width, (float)area.Height, fill);
            c.Restore();
        }
        foreach (var f in page.Elements.Where(f => f.Kind == PlanElementKind.Figure && f.Image != null && !f.IsBackground))
        {
            using var bmp = SKBitmap.Decode(f.Image!);
            if (bmp == null) continue;
            c.Save();
            c.RotateDegrees((float)f.AngleDeg, (float)f.P1.X, (float)f.P1.Y);
            using var ip = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(150) };
            c.DrawBitmap(bmp, new SKRect((float)(f.P1.X - f.Width / 2), (float)(f.P1.Y - f.Height / 2), (float)(f.P1.X + f.Width / 2), (float)(f.P1.Y + f.Height / 2)), ip);
            c.Restore();
        }
        // all outlines before all fills: where walls meet, the fill of one covers the outline of the other
        var walls = page.Elements.Where(e => e.Kind == PlanElementKind.Wall).Select(w => (Wall: w, At: WallJoins.Corners(w, page.Elements))).ToList();
        foreach (var (paint, extra) in new[] { (dark, 40.0), (grey, -20.0) })
            foreach (var (w, at) in walls)
            {
                var (a, b) = WallJoins.Extend(w, at.Start > 0 ? (at.Start + extra) / 2 : 0, at.End > 0 ? (at.End + extra) / 2 : 0);
                Line(paint, w.Thickness + extra, a, b);
            }
        foreach (var e in page.Elements)
            switch (e.Kind)
            {
                case PlanElementKind.Window:
                    Line(dark, e.Thickness + 40, e.P1, e.P2); Line(white, e.Thickness - 30, e.P1, e.P2); Line(dark, 20, e.P1, e.P2); break;
                case PlanElementKind.Door:
                    Line(white, WallJoins.GapThickness(e, page.Elements) + 60, e.P1, e.P2);
                    if (FloorPlanSvg.DoorGeometry(e) is { } d) { dark.StrokeCap = SKStrokeCap.Round; Line(dark, 45, d.OpenLeafStart, d.Free); dark.StrokeCap = SKStrokeCap.Butt; }
                    break;
                case PlanElementKind.GarageDoor:
                    Line(white, WallJoins.GapThickness(e, page.Elements) + 60, e.P1, e.P2);
                    Line(dark, 50, e.P1, e.P2);
                    break;
                case PlanElementKind.Stairs:
                {
                    double dx = e.P2.X - e.P1.X, dy = e.P2.Y - e.P1.Y, len = Math.Sqrt(dx * dx + dy * dy);
                    if (len < 1) break;
                    double ux = dx / len, uy = dy / len, nx = -uy * e.Thickness / 2, ny = ux * e.Thickness / 2;
                    grey.StrokeWidth = 14;
                    using var rp = new SKPath();
                    rp.MoveTo((float)(e.P1.X + nx), (float)(e.P1.Y + ny)); rp.LineTo((float)(e.P2.X + nx), (float)(e.P2.Y + ny));
                    rp.LineTo((float)(e.P2.X - nx), (float)(e.P2.Y - ny)); rp.LineTo((float)(e.P1.X - nx), (float)(e.P1.Y - ny)); rp.Close();
                    c.DrawPath(rp, grey);
                    int steps = Math.Max(2, (int)(len / 250));
                    for (var i = 1; i < steps; i++) { double t = (double)i / steps, qx = e.P1.X + dx * t, qy = e.P1.Y + dy * t; Line(grey, 10, new Pt(qx + nx, qy + ny), new Pt(qx - nx, qy - ny)); }
                    break;
                }
            }
        c.Restore();

        // --- symbols, labels: drawn in point space so they stay a constant, readable size
        using var f1 = Ctx.Fill(); using var small = cx.Font(5.5f); using var room = cx.Font(13);
        foreach (var n in page.Nodes)
        {
            var at = P(n.Position);
            byId.TryGetValue(n.NodeId, out var node);
            if (node?.Kind == "Nota" || (node == null && n.Kind == "Nota"))
            {
                var text = node != null && node.Attributes.TryGetValue("Tekst", out var t) ? t.Replace("\\n", "\n") : "";
                var lines = text.Split('\n');
                for (var i = 0; i < lines.Length; i++)
                    c.DrawText(lines[i], at.X - room.MeasureText(lines[i]) / 2, at.Y + 4 + (i - (lines.Length - 1) / 2f) * 14, room, f1);
                continue;
            }
            c.Save();
            c.Translate(at.X, at.Y);
            c.RotateRadians((float)n.RotationRad);
            if (node != null) DrawPlanSymbol(c, cx, node);
            c.Restore();
        }

        // labels: reference ("T1") and note text, placed by the shared layout (or where the user dragged them)
        foreach (var l in PlanLabelLayout.Compute(page, arei, byId))
        {
            var at = P(l.Node.Position);
            float x = at.X + (float)l.DxMm * s, y = at.Y + (float)l.DyMm * s;
            if (l.Kind == PlanLabelKind.Reference) c.DrawText(l.Text, x, y, small, f1);
            else VText(c, l.Text, x, y, cx.Font(PlanLabelLayout.TextPt), f1);
        }
    }

    public static Dictionary<string, DiagramNode> IndexById(IEnumerable<DiagramNode> roots)
    {
        var d = new Dictionary<string, DiagramNode>();
        void Walk(DiagramNode n) { if (n.Id.Length > 0) d[n.Id] = n; foreach (var k in n.Children.Concat(n.Satellites)) Walk(k); }
        foreach (var r in roots) Walk(r);
        return d;
    }
}
