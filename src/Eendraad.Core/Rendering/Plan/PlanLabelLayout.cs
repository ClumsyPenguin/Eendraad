using SkiaSharp;

namespace Eendraad.Core.Rendering;

/// <summary>
/// A label on a situation plan, positioned relative to its symbol in millimetres.
/// <paramref name="DxMm"/>/<paramref name="DyMm"/> is where the text starts (left end of a horizontal text; the bottom end of a
/// vertical one); <paramref name="RectMm"/> is the area it covers in plan coordinates (for hit testing).
/// </summary>
public sealed record PlanLabel(PlanNode Node, PlanLabelKind Kind, string Text, double DxMm, double DyMm, SKRect RectMm, bool Manual);

/// <summary>
/// Places the circuit reference ("T1") and the note text of every symbol on a plan page. By default each label takes the first
/// free spot around its symbol, avoiding symbols, room names, walls and earlier labels; a position saved on the node wins.
/// The same layout is used for printing and for the on-screen plan.
/// </summary>
public static class PlanLabelLayout
{
    public const float RefPt = 5.5f, TextPt = 4.8f;

    public static List<PlanLabel> Compute(PlanPage page, AreiDocument arei, IReadOnlyDictionary<string, DiagramNode> byId)
    {
        var result = new List<PlanLabel>();
        if (PlanGeometry.For(page) is not { } view) return result;
        var s = view.Scale;
        using var refFont = new SKFont(SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default, RefPt);
        using var textFont = new SKFont(SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default, TextPt);
        using var roomFont = new SKFont(SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default, 13);

        // Everything below is measured in printed points, relative to the plan origin (millimetres x scale).
        var occupied = new List<SKRect>();
        SKPoint At(Pt p) => new((float)(p.X * s), (float)(p.Y * s));

        foreach (var n in page.Nodes)
        {
            var a = At(n.Position);
            if (IsRoomName(n, byId, out var lines))
            {
                var w = lines.Max(l => roomFont.MeasureText(l));
                occupied.Add(new SKRect(a.X - w / 2, a.Y - 8 - (lines.Length - 1) * 7, a.X + w / 2, a.Y + 6 + (lines.Length - 1) * 7));
            }
            else occupied.Add(new SKRect(a.X - 9, a.Y - 9, a.X + 9, a.Y + 9));
        }
        foreach (var e in page.Elements.Where(e => e.Kind is PlanElementKind.Wall or PlanElementKind.Window or PlanElementKind.Door or PlanElementKind.GarageDoor or PlanElementKind.Stairs))
        {
            // walls are long thin things: sample them so a diagonal wall does not block its whole bounding box
            var p1 = At(e.P1); var p2 = At(e.P2);
            var len = Math.Sqrt((p2.X - p1.X) * (p2.X - p1.X) + (p2.Y - p1.Y) * (p2.Y - p1.Y));
            var half = (float)Math.Max(e.Thickness * s / 2, 1.2f) + 0.5f;
            var steps = (int)Math.Clamp(len / 4, 1, 250);
            for (var i = 0; i <= steps; i++)
            {
                var t = (float)i / steps;
                float x = p1.X + (p2.X - p1.X) * t, y = p1.Y + (p2.Y - p1.Y) * t;
                occupied.Add(new SKRect(x - half, y - half, x + half, y + half));
            }
        }

        float Overlap(SKRect r)
        {
            float total = 0;
            foreach (var o in occupied)
            {
                var i = SKRect.Intersect(o, r);
                if (i.Width > 0 && i.Height > 0) total += i.Width * i.Height;
            }
            return total;
        }

        void Place(PlanNode n, PlanLabelKind kind, string text, (float dx, float dy, bool manual)? fixedAt)
        {
            if (text.Length == 0) return;
            var a = At(n.Position);
            var font = kind == PlanLabelKind.Reference ? refFont : textFont;
            var w = font.MeasureText(text);
            // the area covered, relative to the symbol (points): a horizontal text lies right of its origin, a vertical one above it
            SKRect Rel(float dx, float dy) => kind == PlanLabelKind.Reference
                ? new SKRect(dx, dy - RefPt, dx + w, dy + 1.5f)
                : new SKRect(dx - 4.5f, dy - w, dx + 1.5f, dy);
            var candidates = kind == PlanLabelKind.Reference
                ? new (float, float)[] { (7, 15), (7, -6), (11, 4), (-7 - w, 15), (-11 - w, 4), (-w / 2, 24), (-w / 2, -12) }
                : new (float, float)[] { (-8, -8), (10, -8), (-8, 16 + w), (10, 16 + w), (-14, 4 + w / 2) };

            float dxPt, dyPt; bool manual = false;
            if (fixedAt is { } f) { dxPt = f.dx; dyPt = f.dy; manual = true; }
            else
            {
                var best = 0; var bestScore = float.MaxValue;
                for (var i = 0; i < candidates.Length; i++)
                {
                    var r = Rel(candidates[i].Item1, candidates[i].Item2);
                    r.Offset(a.X, a.Y);
                    var score = Overlap(r) + 5f * i;
                    if (score < bestScore) { best = i; bestScore = score; }
                }
                (dxPt, dyPt) = candidates[best];
            }
            var abs = Rel(dxPt, dyPt); abs.Offset(a.X, a.Y);
            occupied.Add(abs);
            result.Add(new PlanLabel(n, kind, text, dxPt / s, dyPt / s,
                new SKRect(abs.Left / s, abs.Top / s, abs.Right / s, abs.Bottom / s), manual));
        }

        foreach (var n in page.Nodes)
        {
            if (IsRoomName(n, byId, out _) || !arei.Refs.TryGetValue(n.NodeId, out var r)) continue;
            Place(n, PlanLabelKind.Reference, $"{r.Letter}{r.Point}",
                n.RefOffset is { } ro ? ((float)(ro.X * s), (float)(ro.Y * s), true) : null);
            Place(n, PlanLabelKind.Text, DrawHelpers.Clip(r.Label, 14),
                n.TextOffset is { } to ? ((float)(to.X * s), (float)(to.Y * s), true) : null);
        }
        return result;
    }

    /// <summary>A note placed on the plan is a room name, printed large and centred; it has no labels of its own.</summary>
    public static bool IsRoomName(PlanNode n, IReadOnlyDictionary<string, DiagramNode> byId, out string[] lines)
    {
        byId.TryGetValue(n.NodeId, out var node);
        var isNote = node?.Kind == "Nota" || (node == null && n.Kind == "Nota");
        lines = [];
        if (!isNote) return false;
        lines = (node != null && node.Attributes.TryGetValue("Tekst", out var t) ? t.Replace("\\n", "\n") : "").Split('\n');
        return true;
    }
}
