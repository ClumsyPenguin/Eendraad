using Eendraad.Core.Rendering.Page;
using SkiaSharp;
using static Eendraad.Core.Rendering.Page.PageGeometry;
using static Eendraad.Core.Rendering.Page.DrawHelpers;
using static Eendraad.Core.Rendering.Symbols.ItemSymbols;
using static Eendraad.Core.Rendering.Schema.SchemaLayout;

namespace Eendraad.Core.Rendering.Schema;

/// <summary>A label as placed on the page, for hit testing and dragging.</summary>
public sealed record LabelBox(string NodeId, string NoteId, string Text, SKRect Rect, bool Manual, float AnchorX, float AnchorY)
{
    /// <summary>The offset (in the document's label units) that would put this label's centre where the rectangle is now.</summary>
    public (double X, double Y) ToOffset(SKRect rect) =>
        ((rect.MidX - AnchorX) / LabelPlacement.XUnit, (rect.Bottom - 2 - AnchorY - 2.3) / LabelPlacement.YUnit);
}

/// <summary>Keeps track of what is already on a schema page and chooses collision-free spots for labels.</summary>
public static class LabelPlacement
{
    /// <summary>Points per label-offset unit, calibrated on real documents.</summary>
    public const float XUnit = 1.4f, YUnit = 2.1f;

    /// <summary>Rectangles already taken on the page (symbols, wires, names, earlier labels).</summary>
    internal sealed class Occupancy
    {
        readonly List<SKRect> _rects = [];
        public void Add(SKRect r) => _rects.Add(r);
        public float Overlap(SKRect r)
        {
            float total = 0;
            foreach (var o in _rects)
            {
                var i = SKRect.Intersect(o, r);
                if (i.Width > 0 && i.Height > 0) total += i.Width * i.Height;
            }
            return total;
        }
    }

    [ThreadStatic] internal static Occupancy? Occ;
    [ThreadStatic] internal static List<LabelBox>? LabelsOut;

    /// <summary>
    /// Records where symbols, wires, ratings and circuit names sit, so labels can avoid them.
    /// It mirrors the geometry used when drawing; item widths come from a throw-away recording.
    /// </summary>
    internal static Occupancy BuildOccupancy(Ctx cx, SchemaPage page)
    {
        var occ = new Occupancy();
        using var font = cx.Font(7); using var bold = cx.Font(7.5f, true);
        using var recorder = new SKPictureRecorder();
        using var scratch = recorder.BeginRecording(new SKRect(0, 0, W * 3, H * 3));
        foreach (var block in page.Blocks)
        {
            var (xs, end) = LayoutBlock(block);
            occ.Add(new SKRect(block.X + 6, BusY - 1.5f, end, BusY + 1.5f));
            for (var ci = 0; ci < block.Circuits.Count; ci++)
            {
                var circ = block.Circuits[ci]; var x = xs[ci];
                const float firstY = 93, step = 24;
                var n = Math.Max(1, circ.Points.Count);
                var topY = circ.IsStack ? StackTop(circ) : BusY - firstY - (n - 1) * step;
                occ.Add(new SKRect(x - 1, topY, x + 1, BusY));
                occ.Add(new SKRect(x - 20, BusY - 34, x + 6, BusY - 8));                         // breaker contact and letter
                occ.Add(new SKRect(x + 3, BusY - 6 - font.MeasureText(circ.BreakerText), x + 13, BusY - 6));
                if (!circ.IsStack) occ.Add(new SKRect(x + 3, BusY - 44 - font.MeasureText(circ.CableText), x + 13, BusY - 44));
                if (circ.ShortCircuit.Length > 0) occ.Add(new SKRect(x - 14, BusY - 42, x - 6, BusY - 20));
                if (circ.IsStack) { occ.Add(new SKRect(x - 36, topY - 4, x + 30, BusY - 34)); }
                else
                {
                    foreach (var p in circ.Points)
                    {
                        var y = BusY - firstY - (p.Number - 1) * step;
                        occ.Add(new SKRect(x - 16, y - 4, x - 3, y + 4));                          // point number
                        if (p.Items.All(i => i.Node.Kind == "Nota") && p.Label.Length > 0)         // a bare note beside the point
                            occ.Add(new SKRect(x + 5, y - 12, x + 7 + font.MeasureText(Clip(p.Label, 24)) * 0.93f, y + 3));
                        float ix = x;
                        foreach (var item in p.Items)
                        {
                            var inside = item.Node.Kind == "Toestel" && !KnownAppliance(item.Node) && item.Label.Length > 0;
                            var start = ix;
                            ix = DrawItem(scratch, cx, item.Node, ix, y, inside ? item.Label : null);
                            var half = item.Node.Kind switch
                            {
                                "Toestel" => 12f, "Schakelaar" => 11f, "Contactdoos" => 7.5f, "Motor" => 7.5f,
                                "Lichtpunt" => item.Node.Attributes.GetValueOrDefault("Wandverlichting") == "Ja" ? 10f : 7f,
                                _ => 8f,
                            };
                            var hasCount = item.Node.Kind == "Lichtpunt" && int.TryParse(item.Node.Attributes.GetValueOrDefault("Aantal"), out var q) && q > 1;
                            if (item.Node.Kind != "Nota") occ.Add(new SKRect(start, y - (hasCount ? 15f : half), Math.Max(ix, start + 4), y + half));
                        }
                    }
                }
                var lines = Wrap(circ.Name, 15).Take(5).ToList();
                for (var i = 0; i < lines.Count; i++)
                {
                    var lx = x - 6 + (i - lines.Count + 1) * 9.5f + 9.5f * (lines.Count - 1) / 2 + 4;
                    occ.Add(new SKRect(lx - 8, topY - 10 - bold.MeasureText(lines[i]), lx + 2, topY - 10));
                }
            }
        }
        return occ;
    }

    internal static float StackTop(AreiCircuit circ)
    {
        var heights = circ.Points.Select(p => p.Items[0].Node.Kind switch { "Teller" => 34f, "DomoticaModule" or "Omvormer" => 26f, "Zonnepaneel" => 52f, _ => 24f });
        float yBottom = BusY - 60, top = BusY - 60;
        foreach (var h in heights) { top = yBottom - h; yBottom -= h + 12; }
        return top;
    }

    /// <summary>
    /// Chooses where a (possibly multi-line) label goes: the first candidate that is free, otherwise the least overlapping.
    /// Candidates are (x, baseline, stackDown). Returns the chosen index, the rectangle, and registers it.
    /// </summary>
    internal static (int Index, SKRect Rect) PlaceLabel(string[] lines, SKFont font, IReadOnlyList<(float X, float BaseY, bool Down)> candidates, float lineX)
    {
        float w = lines.Max(l => font.MeasureText(l));
        SKRect RectOf((float X, float BaseY, bool Down) cnd) => cnd.Down
            ? new SKRect(cnd.X - 0.5f, cnd.BaseY - 7, cnd.X + w + 0.5f, cnd.BaseY + (lines.Length - 1) * 8 + 2)
            : new SKRect(cnd.X - 0.5f, cnd.BaseY - (lines.Length - 1) * 8 - 7, cnd.X + w + 0.5f, cnd.BaseY + 2);

        // Score = overlapped area + a small preference for earlier candidates; left-hand spots (which can look like
        // they belong to the neighbouring circuit) cost extra. A tiny overlap at a preferred spot beats a clean left one.
        var best = 0; var bestScore = float.MaxValue;
        for (var i = 0; i < candidates.Count; i++)
        {
            var r = RectOf(candidates[i]);
            var score = (Occ?.Overlap(r) ?? 0) + 6f * i + (candidates[i].X < lineX - 10 ? 40f : 0f);
            // A label must stay inside the frame; sticking out is worse than touching a symbol.
            if (r.Left < PageMargin || r.Right > W - PageMargin || r.Top < PageMargin || r.Bottom > H - PageMargin) score += 1e6f;
            if (score < bestScore) { best = i; bestScore = score; }
        }
        var rect = RectOf(candidates[best]);
        Occ?.Add(rect);
        return (best, rect);
    }
}
