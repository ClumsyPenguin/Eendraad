using System.Globalization;
using System.Text;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Core.Rendering;

/// <summary>Draws one floor plan page as SVG. Units are millimetres.</summary>
public static class FloorPlanSvg
{
    const double SymbolScale = 14; // 24-unit symbol -> ~336 mm

    static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

    public static string Render(FloorPlan plan, int pageIndex)
    {
        var page = plan.Pages[pageIndex];
        var sb = new StringBuilder();
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {N(plan.Width)} {N(plan.Height)}\" width=\"{N(plan.Width / 20)}\" height=\"{N(plan.Height / 20)}\">");
        sb.AppendLine("<rect width=\"100%\" height=\"100%\" fill=\"white\"/>");
        foreach (var e in page.Elements.Where(e => e.Kind == PlanElementKind.Area))
        {
            var rgb = (e.Color ?? unchecked((int)0xFF808080)) & 0xFFFFFF;
            sb.AppendLine($"<rect x=\"{N(e.P1.X - e.Width / 2)}\" y=\"{N(e.P1.Y - e.Height / 2)}\" width=\"{N(e.Width)}\" height=\"{N(e.Height)}\" fill=\"#{rgb:X6}\" fill-opacity=\"{N(1 - e.Transparency / 100)}\" transform=\"rotate({N(e.AngleDeg)} {N(e.P1.X)} {N(e.P1.Y)})\"/>");
        }
        foreach (var e in page.Elements.Where(e => e.Kind == PlanElementKind.Figure && e.Image != null && !e.IsBackground))
        {
            var b64 = Convert.ToBase64String(e.Image!);
            sb.AppendLine($"<image href=\"data:image/png;base64,{b64}\" x=\"{N(e.P1.X - e.Width / 2)}\" y=\"{N(e.P1.Y - e.Height / 2)}\" width=\"{N(e.Width)}\" height=\"{N(e.Height)}\" transform=\"rotate({N(e.AngleDeg)} {N(e.P1.X)} {N(e.P1.Y)})\" opacity=\"0.9\"/>");
        }
        // walls first, so that doors and windows are never painted over by a wall drawn later
        foreach (var w in page.Elements.Where(e => e.Kind == PlanElementKind.Wall))
        {
            var (start, end) = WallJoins.Corners(w, page.Elements);
            var (a, b) = WallJoins.Extend(w, start / 2, end / 2);
            sb.AppendLine(Line(a, b, w.Thickness, "#222"));
        }
        foreach (var e in page.Elements)
            switch (e.Kind)
            {
                case PlanElementKind.Window:
                    sb.AppendLine(Line(e.P1, e.P2, e.Thickness, "#222"));
                    sb.AppendLine(Line(e.P1, e.P2, e.Thickness * 0.55, "white"));
                    sb.AppendLine(Line(e.P1, e.P2, 20, "#222"));
                    break;
                case PlanElementKind.Door:
                    sb.AppendLine(Line(e.P1, e.P2, WallJoins.GapThickness(e, page.Elements) + 10, "white"));
                    sb.AppendLine(Door(e));
                    break;
                case PlanElementKind.Stairs:
                    sb.AppendLine(Stairs(e));
                    break;
                case PlanElementKind.GarageDoor:
                    sb.AppendLine(Line(e.P1, e.P2, WallJoins.GapThickness(e, page.Elements) + 60, "white"));
                    sb.AppendLine(Line(e.P1, e.P2, 50, "#222"));
                    break;
            }
        foreach (var n in page.Nodes)
        {
            var rot = n.RotationRad * 180 / Math.PI;
            var paths = string.Join("", SymbolLibrary.Get(n).Select(d => $"<path d=\"{d}\"/>"));
            sb.AppendLine($"<g transform=\"translate({N(n.Position.X)},{N(n.Position.Y)}) rotate({N(rot)}) scale({N(SymbolScale)}) translate(-12,-12)\" fill=\"white\" stroke=\"#a00\" stroke-width=\"{N(2.0 / 1.0)}\" stroke-linecap=\"round\"><rect x=\"0\" y=\"0\" width=\"24\" height=\"24\" stroke=\"none\"/>{paths}</g>");
        }
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    static string Line(Pt a, Pt b, double w, string color) =>
        $"<line x1=\"{N(a.X)}\" y1=\"{N(a.Y)}\" x2=\"{N(b.X)}\" y2=\"{N(b.Y)}\" stroke=\"{color}\" stroke-width=\"{N(w)}\"/>";

    public readonly record struct DoorShape(Pt Hinge, Pt LeafEnd, Pt Free, double Radius, bool Clockwise)
    {
        /// <summary>
        /// Printed situation plans show a door as a thick leaf resting about 15 degrees off the opening: one end on
        /// the opening's free edge, the other pulled into the room. This is that room-side end.
        /// </summary>
        public Pt OpenLeafStart
        {
            get
            {
                const double a = 15 * Math.PI / 180;
                double ux = (Free.X - Hinge.X) / Radius, uy = (Free.Y - Hinge.Y) / Radius;
                double nx = (LeafEnd.X - Hinge.X) / Radius, ny = (LeafEnd.Y - Hinge.Y) / Radius;
                return new Pt(Free.X - Radius * Math.Cos(a) * ux + Radius * Math.Sin(a) * nx, Free.Y - Radius * Math.Cos(a) * uy + Radius * Math.Sin(a) * ny);
            }
        }
    }

    /// <summary>Leaf hinged at one end, swinging a quarter circle to one side of the wall.</summary>
    public static DoorShape? DoorGeometry(PlanElement e)
    {
        if (string.Equals(e.DoorType, "Gat", StringComparison.OrdinalIgnoreCase)) return null; // plain opening
        double dx = e.P2.X - e.P1.X, dy = e.P2.Y - e.P1.Y, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1) return null;
        bool right = e.DoorType?.StartsWith("Rechts", StringComparison.OrdinalIgnoreCase) ?? true;
        if (e.Mirrored) right = !right;
        var hinge = right ? e.P1 : e.P2;
        var free = right ? e.P2 : e.P1;
        double ux = (free.X - hinge.X) / len, uy = (free.Y - hinge.Y) / len;
        var leafEnd = new Pt(hinge.X - uy * len * (right ? 1 : -1), hinge.Y + ux * len * (right ? 1 : -1));
        return new DoorShape(hinge, leafEnd, free, len, !right);
    }

    static string Door(PlanElement e)
    {
        if (DoorGeometry(e) is not { } d) return "";
        return $"<line x1=\"{N(d.OpenLeafStart.X)}\" y1=\"{N(d.OpenLeafStart.Y)}\" x2=\"{N(d.Free.X)}\" y2=\"{N(d.Free.Y)}\" stroke=\"#222\" stroke-width=\"45\" stroke-linecap=\"round\"/>";
    }

    static string Stairs(PlanElement e)
    {
        double dx = e.P2.X - e.P1.X, dy = e.P2.Y - e.P1.Y, len = Math.Sqrt(dx * dx + dy * dy);
        if (len < 1) return "";
        double ux = dx / len, uy = dy / len, nx = -uy * e.Thickness / 2, ny = ux * e.Thickness / 2;
        var sb = new StringBuilder("<g stroke=\"#222\" stroke-width=\"20\" fill=\"none\">");
        sb.Append($"<polygon points=\"{N(e.P1.X + nx)},{N(e.P1.Y + ny)} {N(e.P2.X + nx)},{N(e.P2.Y + ny)} {N(e.P2.X - nx)},{N(e.P2.Y - ny)} {N(e.P1.X - nx)},{N(e.P1.Y - ny)}\"/>");
        int steps = Math.Max(2, (int)(len / 250));
        for (int i = 1; i < steps; i++)
        {
            double t = (double)i / steps, cx = e.P1.X + dx * t, cy = e.P1.Y + dy * t;
            sb.Append($"<line x1=\"{N(cx + nx)}\" y1=\"{N(cy + ny)}\" x2=\"{N(cx - nx)}\" y2=\"{N(cy - ny)}\" stroke-width=\"10\"/>");
        }
        return sb.Append("</g>").ToString();
    }
}
