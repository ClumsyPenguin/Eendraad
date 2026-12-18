using Eendraad.Core.Rendering.Page;
using SkiaSharp;

namespace Eendraad.Core.Rendering.Plan;

/// <summary>How a plan page is fitted onto the printed page: the visible area in millimetres and the scale in points per millimetre.</summary>
public sealed record PlanView(double X0, double Y0, double X1, double Y1, float Scale, float OffX, float OffY)
{
    public SKPoint ToPage(Pt p) => new((float)((p.X - X0) * Scale + OffX), (float)((p.Y - Y0) * Scale + OffY));
}

public static class PlanGeometry
{
    const float AreaX = 30, AreaY = 20, AreaW = PageGeometry.W - 60, AreaH = 470;

    /// <summary>The fit of a plan page (null when it has no content).</summary>
    public static PlanView? For(PlanPage page)
    {
        var pts = page.Elements.Where(e => e.Kind != PlanElementKind.Figure).SelectMany(e => new[] { e.P1, e.P2 })
            .Concat(page.Elements.Where(e => e.Kind == PlanElementKind.Figure && !e.IsBackground).SelectMany(e => new[]
                { new Pt(e.P1.X - e.Width / 2, e.P1.Y - e.Height / 2), new Pt(e.P1.X + e.Width / 2, e.P1.Y + e.Height / 2) }))
            .Concat(page.Nodes.SelectMany(n => new[] { new Pt(n.Position.X - 300, n.Position.Y - 300), new Pt(n.Position.X + 300, n.Position.Y + 300) })).ToList();
        if (pts.Count == 0) return null;
        double x0 = pts.Min(p => p.X) - 300, y0 = pts.Min(p => p.Y) - 300, x1 = pts.Max(p => p.X) + 300, y1 = pts.Max(p => p.Y) + 300;
        var s = (float)Math.Min(AreaW / (x1 - x0), AreaH / (y1 - y0));
        return new PlanView(x0, y0, x1, y1, s, AreaX + (AreaW - (float)(x1 - x0) * s) / 2, AreaY + (AreaH - (float)(y1 - y0) * s) / 2);
    }
}
