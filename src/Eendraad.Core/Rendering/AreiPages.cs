using SkiaSharp;

namespace Eendraad.Core.Rendering;

/// <summary>Draws AREI-style document pages (schema, situation plan, circuit list) in A4-landscape points.</summary>
public static class AreiPages
{
    public const float W = 842, H = 595;
    const float Left = 24, Right = 828, BusY = 352;

    sealed class Ctx(SKTypeface regular, SKTypeface bold)
    {
        public readonly SKTypeface Regular = regular, Bold = bold;
        public SKPaint Stroke(float w = 1f) => new() { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = w, IsAntialias = true, StrokeCap = SKStrokeCap.Butt };
        public SKPaint Fill() => new() { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true };
        public SKPaint White() => new() { Color = SKColors.White, Style = SKPaintStyle.Fill };
        public SKFont Font(float size, bool bold = false) => new(bold ? Bold : Regular, size);
    }

    public static Action<SKCanvas, SKTypeface, SKTypeface>[] Empty => [];

    // ---------------------------------------------------------------- frame & title block

    public static void Frame(SKCanvas c, SKTypeface regular, SKTypeface bold, DocumentInfo? info, string type, int page, int pages, bool block = true)
    {
        var cx = new Ctx(regular, bold);
        using var frame = cx.Stroke(1.6f);
        c.DrawRect(6, 6, W - 12, H - 12, frame);
        if (!block) return;
        using var thin = cx.Stroke(1.1f);
        using var t = cx.Fill();
        using var small = cx.Font(7.5f);
        using var head = cx.Font(8, true);
        const float x0 = 257, x1 = 498, x2 = 738, y0 = 497, yb = H - 6;
        c.DrawLine(x0, y0, W - 6, y0, thin);
        c.DrawLine(x0, y0, x0, yb, thin);
        c.DrawLine(x1, y0, x1, yb, thin);
        c.DrawLine(x2, y0, x2, yb, thin);

        var client = info?.Client ?? "";
        var site = (info?.SiteAddress is { Length: > 0 } sa ? sa : info?.ClientAddress ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries);
        c.DrawText("Plaats van de elektrische installatie", x0 + 7, y0 + 13, head, t);
        var y = y0 + 25;
        foreach (var line in new[] { client }.Concat(site).Where(s => s.Length > 0)) { c.DrawText(line, x0 + 22, y, small, t); y += 12.5f; }

        c.DrawText("Installateur", x1 + 7, y0 + 13, head, t);
        y = y0 + 25;
        foreach (var line in new[] { info?.Installer ?? "" }.Concat((info?.InstallerAddress ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries)).Where(s => s.Length > 0))
        { c.DrawText(line, x1 + 22, y, small, t); y += 12.5f; }

        c.DrawText($"p. {page}/{pages}", x2 + 6, y0 + 13, head, t);
        c.DrawText(type, x2 + 6, y0 + 24, head, t);
        var rows = new[]
        {
            "Datum: " + FormatDate(info?.Date),
            (info?.Current ?? DocFields.DefaultCurrent) + (info is { PrintNetSystem: true } ? " " + info.NetSystem : ""),
            info?.Version ?? "",
        };
        y = y0 + 27;
        foreach (var r in rows)
        {
            c.DrawLine(x2, y, W - 6, y, thin);
            c.DrawText(r, x2 + 6, y + 11.5f, small, t);
            y += 16;
        }
    }

    static string FormatDate(string? iso) =>
        DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d.ToString("dd/MM/yyyy") : "";

    // ---------------------------------------------------------------- schema pages

    /// <summary>A board (or a slice of one) placed on a page, with its left edge at X.</summary>
    public sealed record SchemaBlock(AreiBoard Board, List<AreiCircuit> Circuits, bool First, bool DrawMeter, float X);

    /// <summary>One schema page: one or more boards side by side.</summary>
    public sealed record SchemaPage(List<SchemaBlock> Blocks);

    const float PageMargin = 14;
    const float BlockLead = 16, BlockGap = 56, FeederMinWidth = 215;

    public static List<SchemaPage> PlanSchemaPages(AreiDocument doc)
    {
        var pages = new List<SchemaPage>();
        var blocks = new List<SchemaBlock>();
        float x = Left;
        var meterDone = false;

        void NewPage() { if (blocks.Count > 0) pages.Add(new SchemaPage(blocks)); blocks = []; x = Left; }

        foreach (var board in doc.Boards)
        {
            var all = board.Circuits;
            var total = BlockLead + all.Sum(ColumnWidth);
            if (board.Feeder.Length > 0) total = Math.Max(total, FeederMinWidth);
            // Keep a board whole if it can fit on the current page; otherwise start a fresh page.
            if (blocks.Count > 0 && x + total > Right) NewPage();

            var cur = new List<AreiCircuit>(); float used = BlockLead; var first = true;
            foreach (var circuit in all)
            {
                var w = ColumnWidth(circuit);
                if (cur.Count > 0 && x + used + w > Right - 8)
                {
                    blocks.Add(new SchemaBlock(board, cur, first, first && board.MeterAbove && !meterDone, x));
                    if (first && board.MeterAbove) meterDone = true;
                    NewPage(); cur = []; used = BlockLead; first = false;
                }
                cur.Add(circuit); used += w;
            }
            if (cur.Count > 0 || first)
            {
                var drawMeter = first && board.MeterAbove && !meterDone;
                blocks.Add(new SchemaBlock(board, cur, first, drawMeter, x));
                if (drawMeter) meterDone = true;
                x += used + BlockGap;
            }
        }
        NewPage();
        if (pages.Count == 0) pages.Add(new SchemaPage([]));
        return pages;
    }

    static float ItemWidth(DiagramNode n)
    {
        string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
        return n.Kind switch
        {
            "Contactdoos" => 15 + (A("Aantal") switch { "Twee" => 1, "Drie" => 2, "Vier" => 3, _ => 0 }) * 5.5f,
            "Schakelaar" => 24,
            "Lichtpunt" => A("Type") == "TL" ? 38 : 26,
            "Toestel" => KnownAppliance(n) ? 40 : 32,
            "Nota" => 0,
            _ => 24,
        };
    }

    static float ColumnWidth(AreiCircuit c)
    {
        if (c.IsStack) return 92;
        float need = 0;
        foreach (var p in c.Points)
        {
            var chain = p.Items.Sum(i => ItemWidth(i.Node));
            var label = p.Label.Length == 0 ? 0 : Math.Min(p.Label.Length, 24) * 2.9f * 0.42f;
            need = Math.Max(need, chain + label);
        }
        return Math.Max(43f, 14 + need);
    }

    /// <summary>A label as placed on the page, for hit testing and dragging.</summary>
    public sealed record LabelBox(string NodeId, string NoteId, string Text, SKRect Rect, bool Manual, float AnchorX, float AnchorY)
    {
        /// <summary>The offset (in the document's label units) that would put this label's centre where the rectangle is now.</summary>
        public (double X, double Y) ToOffset(SKRect rect) =>
            ((rect.MidX - AnchorX) / XUnit, (rect.Bottom - 2 - AnchorY - 2.3) / YUnit);
    }

    /// <summary>Points per label-offset unit, calibrated on real documents.</summary>
    public const float XUnit = 1.4f, YUnit = 2.1f;

    /// <summary>Rectangles already taken on the page (symbols, wires, names, earlier labels).</summary>
    sealed class Occupancy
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

    [ThreadStatic] static Occupancy? _occ;
    [ThreadStatic] static List<LabelBox>? _labelsOut;

    /// <summary>X positions of the circuit wires of a block, and where its busbar ends.</summary>
    static (List<float> Xs, float End) LayoutBlock(SchemaBlock block)
    {
        float x = block.X + BlockLead;
        if (block.First && block.Board.Feeder.Length > 0)
            x += Math.Max(0, FeederMinWidth - (BlockLead + block.Circuits.Sum(ColumnWidth)));   // room for the feeder
        var xs = new List<float>();
        foreach (var circuit in block.Circuits) { xs.Add(x); x += ColumnWidth(circuit); }
        return (xs, Math.Max(x - 6, block.X + 120));
    }

    public static void DrawSchemaPage(SKCanvas c, SKTypeface regular, SKTypeface bold, SchemaPage page, List<LabelBox>? labelBoxes = null)
    {
        var cx = new Ctx(regular, bold);
        using var bus = cx.Stroke(1.6f);
        _occ = BuildOccupancy(cx, page);
        _labelsOut = labelBoxes;
        try
        {
            foreach (var block in page.Blocks)
            {
                var (xs, end) = LayoutBlock(block);
                for (var i = 0; i < block.Circuits.Count; i++) DrawCircuit(c, cx, block.Circuits[i], xs[i]);
                c.DrawLine(block.X + 6, BusY, end, BusY, bus);
                if (!block.First || block.Board.Differential == null) continue;
                if (block.Board.Feeder.Length > 0)
                {
                    // Drop the feeder in under a circuit far enough from the left for the horizontal feeder to fit.
                    var drop = xs.FirstOrDefault(v => v >= block.X + 160);
                    if (drop == 0) drop = xs.Count > 0 ? xs[^1] : block.X + 160;
                    DrawFeeder(c, cx, block.Board, drop, block.X + 6);
                }
                else DrawDifferential(c, cx, block.Board, xs.Count > 0 ? xs[0] : block.X + BlockLead, block.DrawMeter, block.X + 6, end);
            }
        }
        finally { _occ = null; _labelsOut = null; }
    }

    /// <summary>
    /// Records where symbols, wires, ratings and circuit names sit, so labels can avoid them.
    /// It mirrors the geometry used when drawing; item widths come from a throw-away recording.
    /// </summary>
    static Occupancy BuildOccupancy(Ctx cx, SchemaPage page)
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

    static float StackTop(AreiCircuit circ)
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
    static (int Index, SKRect Rect) PlaceLabel(string[] lines, SKFont font, IReadOnlyList<(float X, float BaseY, bool Down)> candidates, float lineX)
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
            var score = (_occ?.Overlap(r) ?? 0) + 6f * i + (candidates[i].X < lineX - 10 ? 40f : 0f);
            // A label must stay inside the frame; sticking out is worse than touching a symbol.
            if (r.Left < PageMargin || r.Right > W - PageMargin || r.Top < PageMargin || r.Bottom > H - PageMargin) score += 1e6f;
            if (score < bestScore) { best = i; bestScore = score; }
        }
        var rect = RectOf(candidates[best]);
        _occ?.Add(rect);
        return (best, rect);
    }

    /// <summary>Feeder below the busbar: supply symbol, cable, and the differential drawn horizontally.</summary>
    static void DrawFeeder(SKCanvas c, Ctx cx, AreiBoard board, float dx, float busLeft)
    {
        using var s = cx.Stroke(1.1f); using var thick = cx.Stroke(1.6f); using var f = cx.Fill();
        using var font = cx.Font(7.5f);
        float y = BusY + 30, left = Math.Max(busLeft + 6, dx - 150);
        c.DrawLine(dx, BusY, dx, y, s);
        c.DrawLine(left, y, dx, y, s);
        // supply symbol at the far end: three bars above the line
        for (var i = 0; i < 3; i++) c.DrawLine(left + 2 + i * 2f, y - 9 + i * 3.2f, left + 14 - i * 2f, y - 9 + i * 3.2f, s);
        c.DrawLine(left + 8, y - 9, left + 8, y, s);
        // differential contact, slanted across the line
        var bx = dx - 55;
        using var white = cx.White();
        c.DrawRect(bx - 5, y - 4, 22, 8, white);
        c.DrawLine(bx, y, bx + 13, y - 8.5f, s);
        c.DrawCircle(bx - 0.5f, y, 1.5f, f);
        c.DrawText(board.Feeder, left + 2, y + 14, font, f);
        c.DrawText(board.DifferentialLine1, bx - 8, y + 14, font, f);
        if (board.DifferentialLine2.Length > 0) c.DrawText(board.DifferentialLine2, bx + 4, y + 25, font, f);
        // earth at the busbar's left end
        c.DrawLine(busLeft + 2, BusY, busLeft + 2, BusY + 10, s);
        c.DrawLine(busLeft - 4, BusY + 10, busLeft + 8, BusY + 10, s);
        c.DrawLine(busLeft - 1.5f, BusY + 13.5f, busLeft + 5.5f, BusY + 13.5f, s);
        c.DrawLine(busLeft + 0.2f, BusY + 17, busLeft + 3.8f, BusY + 17, s);
    }

    static void DrawDifferential(SKCanvas c, Ctx cx, AreiBoard board, float x, bool meter, float busLeft, float busRight)
    {
        using var s = cx.Stroke(1.1f); using var thick = cx.Stroke(1.6f); using var f = cx.Fill();
        using var font = cx.Font(7);
        float top = BusY, bottom = BusY + 90;
        c.DrawLine(x, top, x, bottom, s);
        Breaker(c, s, x, top + 30);
        VText(c, board.DifferentialLine1, x + 9, top + 78, font, f);
        if (board.DifferentialLine2.Length > 0) VText(c, board.DifferentialLine2, x + 17, top + 78, font, f);
        // supply line: the full width on the page that shows the meter, a short stub elsewhere
        c.DrawLine(busLeft, bottom, meter ? Right : Math.Min(busLeft + 70, busRight), bottom, thick);
        c.DrawLine(x - 12, bottom, x - 12, bottom + 14, s);
        c.DrawLine(x - 18, bottom + 14, x - 6, bottom + 14, s);
        c.DrawLine(x - 15, bottom + 17.5f, x - 9, bottom + 17.5f, s);
        c.DrawLine(x - 13.5f, bottom + 21, x - 10.5f, bottom + 21, s);
        if (!meter) return;
        c.DrawLine(x + 84, bottom, x + 84, bottom + 14, s);
        using var white = cx.White();
        var r = new SKRect(x + 66, bottom + 14, x + 102, bottom + 36);
        c.DrawRect(r, white); c.DrawRect(r, s);
        using var kwh = cx.Font(7);
        c.DrawText("kWh", r.Left + 10, r.Bottom - 7, kwh, f);
    }

    /// <summary>Breaker contact: wire gap with a slanted blade and a cross-tick, centred on y.</summary>
    static void Breaker(SKCanvas c, SKPaint s, float x, float y)
    {
        c.DrawLine(x, y + 8, x - 5.5f, y - 8, s);
        c.DrawLine(x - 3.5f, y - 11, x + 1, y - 5, s); // cross tick
    }

    static void VText(SKCanvas c, string text, float x, float y, SKFont font, SKPaint paint)
    {
        c.Save(); c.Translate(x, y); c.RotateDegrees(-90); c.DrawText(text, 0, 0, font, paint); c.Restore();
    }

    static List<string> Wrap(string text, int max)
    {
        var lines = new List<string>(); var cur = "";
        foreach (var w in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (cur.Length > 0 && cur.Length + 1 + w.Length > max) { lines.Add(cur); cur = w; }
            else cur = cur.Length == 0 ? w : cur + " " + w;
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }

    static void DrawCircuit(SKCanvas c, Ctx cx, AreiCircuit circ, float x)
    {
        using var s = cx.Stroke(1.1f); using var f = cx.Fill();
        using var font = cx.Font(7); using var bold = cx.Font(7.5f, true); using var letter = cx.Font(11, true);
        if (circ.IsStack) { DrawStack(c, cx, circ, x); return; }
        const float firstY = 93, step = 24;
        var n = Math.Max(1, circ.Points.Count);
        var topY = BusY - firstY - (n - 1) * step;
        // wire from busbar to the top point
        c.DrawLine(x, BusY, x, topY, s);
        // breaker just above the busbar, circuit letter beside it, ratings alongside
        using var white = cx.White();
        c.DrawRect(x - 3, BusY - 34, 6, 22, white);
        Breaker(c, s, x, BusY - 21);
        c.DrawText(circ.Letter, x - 4 - letter.MeasureText(circ.Letter) / 2 - 8, BusY - 8, letter, f);
        VText(c, circ.BreakerText, x + 10, BusY - 6, font, f);
        VText(c, circ.CableText, x + 10, BusY - 44, font, f);
        if (circ.ShortCircuit.Length > 0)
        {
            using var box = cx.Stroke(0.8f);
            c.DrawRect(x - 14, BusY - 42, 8, 22, box);
            VText(c, circ.ShortCircuit, x - 6.5f, BusY - 22, cx.Font(5.5f), f);
        }
        // points
        foreach (var p in circ.Points)
        {
            var y = BusY - firstY - (p.Number - 1) * step;
            c.DrawText(p.Number.ToString(), x - 7 - font.MeasureText(p.Number.ToString()), y + 2.5f, font, f);
            float ix = x;
            using var dot = cx.Fill();
            c.DrawCircle(x, y, 1.6f, dot);
            // Each item is drawn, then its own label. A stored note offset is honoured as given; otherwise the label
            // takes the first free position among a few candidates (above a socket, right of anything else, ...).
            var lastReal = p.Items.LastOrDefault(i => i.Node.Kind != "Nota");
            using var lab = cx.Font(6.5f);
            foreach (var item in p.Items)
            {
                var start = ix;
                // An appliance without a known icon carries its name inside the box.
                var inside = item.Node.Kind == "Toestel" && !KnownAppliance(item.Node) && item.Label.Length > 0;
                ix = DrawItem(c, cx, item.Node, ix, y, inside ? item.Label : null);
                if (inside || item.Label.Length == 0 || item.Node.Kind == "Nota") continue;
                var isOwner = ReferenceEquals(item, lastReal) || item == lastReal;
                var manual = item.NoteX is not null && item.NoteY is not null;
                if (!manual && !isOwner) continue;

                // Labels may span several lines (e.g. make, serial and type of a charger).
                var labelLines = item.Label.Replace("\r", "").Split('\n').Select(l => Clip(l.Trim(), 28)).Where(l => l.Length > 0).ToArray();
                float tx, baseY; bool down = false, center = false;
                if (manual)
                {
                    center = true; tx = (start + ix) / 2 + (float)item.NoteX!.Value * XUnit; baseY = y + (float)item.NoteY!.Value * YUnit + 2.3f;
                    float w = labelLines.Max(l => lab.MeasureText(l));
                    var r = new SKRect(tx - w / 2 - 0.5f, baseY - (labelLines.Length - 1) * 8 - 7, tx + w / 2 + 0.5f, baseY + 2);
                    _occ?.Add(r);
                    _labelsOut?.Add(new LabelBox(item.Node.Id, item.NoteId, item.Label, r, true, (start + ix) / 2, y));
                }
                else
                {
                    // Last resorts sit left of the wire, to the left of the point number.
                    float lw = labelLines.Max(l => lab.MeasureText(l)), leftX = x - 20 - lw;
                    var cands = item.Node.Kind switch
                    {
                        "Contactdoos" => new (float, float, bool)[] { (start + 6, y - 11, false), (start + 6, y + 19, true), (ix + 2, y - 4, false), (ix + 2, y - 15, false), (start - 4, y + 19, true), (leftX, y + 2, false), (leftX, y - 9, false) },
                        "Toestel" => new (float, float, bool)[] { (start + 14, y - 14, false), (start + 14, y + 21, true), (ix + 2, y - 4, false), (leftX, y + 2, false) },
                        _ => new (float, float, bool)[] { (ix + 2, y - 8, false), (ix + 2, y + 14, true), (start, y - 16, false), (start, y + 22, true), (ix + 2, y + 2, false), (leftX, y + 2, false), (leftX, y - 9, false) },
                    };
                    var (idx, rect) = PlaceLabel(labelLines, lab, cands, x);
                    (tx, baseY, down) = cands[idx];
                    _labelsOut?.Add(new LabelBox(item.Node.Id, item.NoteId, item.Label, rect, false, (start + ix) / 2, y));
                }
                for (var li = 0; li < labelLines.Length; li++)
                {
                    var ty = down ? baseY + li * 8f : baseY - (labelLines.Length - 1 - li) * 8f;
                    c.DrawText(labelLines[li], center ? tx - lab.MeasureText(labelLines[li]) / 2 : tx, ty, lab, f);
                }
            }
            // A bare note directly under the cable has no symbol: print its text beside the point.
            if (p.Items.All(i => i.Node.Kind == "Nota") && p.Label.Length > 0)
                c.DrawText(Clip(p.Label, 24), x + 6, y - 4, lab, f);
        }
        // circuit name, wrapped and set vertically above the wire
        var lines = Wrap(circ.Name, 15).Take(5).ToList();
        for (var i = 0; i < lines.Count; i++)
            VText(c, lines[i], x - 6 + (i - lines.Count + 1) * 9.5f + 9.5f * (lines.Count - 1) / 2 + 4, topY - 10, bold, f);
    }

    static bool KnownAppliance(DiagramNode n)
    {
        var t = n.Attributes.TryGetValue("Type", out var v) ? v : "";
        return t is "Kookfornuis" or "ElektrischeOven" or "Koelkast" or "Vaatwasmachine" or "LaadpuntAuto"
            || t.Contains("golf", StringComparison.OrdinalIgnoreCase) || t.Contains("Combi", StringComparison.OrdinalIgnoreCase);
    }

    static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";

    /// <summary>Draws one item at row y, starting at the wire end x; returns the x where the next item begins.</summary>
    static float DrawItem(SKCanvas c, Ctx cx, DiagramNode n, float x, float y, string? inner = null, bool plan = false)
    {
        using var s = cx.Stroke(1f); using var f = cx.Fill(); using var white = cx.White();
        string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
        switch (n.Kind)
        {
            case "Contactdoos":
            {
                // Geometry after Stein Heselmans' openscad-AREI (MIT): wire -> earthing bar, half-ring opening away
                // from the wire, short child-protection ticks at the open ends. Several sockets repeat the unit.
                var count = A("Aantal") switch { "Twee" => 2, "Drie" => 3, "Vier" => 4, _ => 1 };
                const float r = 5.5f, bar = 5.8f, tickFrom = 5.2f, tickTo = 7.1f, pitch = 5.5f;
                if (!plan) c.DrawLine(x, y, x + 3, y, s);
                for (var i = 0; i < count; i++)
                {
                    float bx = x + 3 + i * pitch, ccx = bx + r;
                    c.DrawLine(bx, y - bar, bx, y + bar, s);
                    using var arc = new SKPath(); arc.AddArc(new SKRect(ccx - r, y - r, ccx + r, y + r), 90, 180);
                    c.DrawPath(arc, s);
                    c.DrawLine(ccx, y - tickFrom, ccx, y - tickTo, s);
                    c.DrawLine(ccx, y + tickFrom, ccx, y + tickTo, s);
                }
                return x + 3 + (count - 1) * pitch + r + 6;
            }
            case "Schakelaar":
            {
                // Open circle on the wire with a diagonal and a small flag; two-way adds a leg downwards.
                if (!plan) c.DrawLine(x, y, x + 6, y, s);
                c.DrawCircle(x + 8.5f, y, 2.6f, white); c.DrawCircle(x + 8.5f, y, 2.6f, s);
                c.DrawLine(x + 10.1f, y - 2f, x + 16, y - 11, s);
                c.DrawLine(x + 16, y - 11, x + 21, y - 9.5f, s);
                if (A("Type") == "Wissel")
                {
                    c.DrawLine(x + 6.9f, y + 2f, x + 1.5f, y + 10.5f, s);
                    c.DrawLine(x + 1.5f, y + 10.5f, x - 3.5f, y + 10.5f, s);
                }
                if (A("Dimmer") == "Ja")
                {
                    using var tri = new SKPath(); tri.MoveTo(x + 11.5f, y - 7.5f); tri.LineTo(x + 18, y - 11f); tri.LineTo(x + 14.5f, y - 3.5f); tri.Close();
                    c.DrawPath(tri, s);
                }
                if (A("Trekschakelaar") == "Ja") c.DrawLine(x + 16, y - 11, x + 14, y - 14.5f, s);
                if (A("HalfWaterdicht") == "Ja") c.DrawText("h", x + 5, y - 9, cx.Font(6.5f), f);
                if (A("Verklikkerlamp") == "Ja") c.DrawCircle(x + 4.5f, y - 6f, 1.6f, s);
                if (!plan) c.DrawLine(x + 11.1f, y, x + 24, y, s);
                return x + 24;
            }
            case "Lichtpunt":
            {
                var type = A("Type");
                var wall = A("Wandverlichting") == "Ja";
                var amount = int.TryParse(A("Aantal"), out var q) ? q : 1;
                if (!plan) c.DrawLine(x, y, x + 8, y, s);
                float cx0 = x + 16;
                if (type == "TL")
                {
                    c.DrawLine(x + 8, y, x + 36, y, s);
                    c.DrawLine(x + 36, y - 4, x + 36, y + 4, s);
                    c.DrawLine(x + 8, y - 4, x + 8, y + 4, s);
                    if (amount > 1 && !plan) c.DrawText($"x{amount}", x + 18, y - 6, cx.Font(6.5f), f);
                    return x + 38;
                }
                if (type == "LED")
                {
                    using var tri = new SKPath(); tri.MoveTo(x + 8, y - 5); tri.LineTo(x + 8, y + 5); tri.LineTo(x + 17, y); tri.Close();
                    c.DrawPath(tri, s); c.DrawLine(x + 17, y - 5, x + 17, y + 5, s); c.DrawLine(x + 17, y, x + 21, y, s);
                    c.DrawLine(x + 12, y - 8, x + 15, y - 12, s); c.DrawLine(x + 15, y - 7, x + 18, y - 11, s);
                    if (wall) c.DrawLine(x + 7, y + 9, x + 21, y + 9, s);
                    return x + 24;
                }
                if (type == "Spot")
                {
                    // Cross in a circle, with an open arc on the side facing the wire.
                    c.DrawCircle(cx0, y, 5f, white); c.DrawCircle(cx0, y, 5f, s);
                    c.DrawLine(cx0 - 3.5f, y - 3.5f, cx0 + 3.5f, y + 3.5f, s); c.DrawLine(cx0 - 3.5f, y + 3.5f, cx0 + 3.5f, y - 3.5f, s);
                    using var arc = new SKPath(); arc.AddArc(new SKRect(cx0 - 9, y - 9, cx0 + 9, y + 9), 130, 100);
                    c.DrawPath(arc, s);
                    if (wall) c.DrawLine(cx0 - 6, y + 11, cx0 + 6, y + 11, s);
                    if (amount > 1 && !plan) c.DrawText($"x{amount}", cx0 - 4, y - 9.5f, cx.Font(6f), f);
                    return cx0 + 10;
                }
                // Plain light point: a cross, with a bar underneath when it is a wall light.
                c.DrawLine(cx0 - 5.5f, y - 5.5f, cx0 + 5.5f, y + 5.5f, s);
                c.DrawLine(cx0 - 5.5f, y + 5.5f, cx0 + 5.5f, y - 5.5f, s);
                if (!plan) c.DrawLine(x + 8, y, cx0 - 5.5f, y, s);
                if (wall) c.DrawLine(cx0 - 6.5f, y + 9, cx0 + 6.5f, y + 9, s);
                if (amount > 1 && !plan) c.DrawText($"x{amount}", cx0 - 4, y - 9, cx.Font(6.5f), f);
                return cx0 + 8;
            }
            case "Motor":
                if (!plan) c.DrawLine(x, y, x + 8, y, s);
                c.DrawCircle(x + 14, y, 6.5f, white); c.DrawCircle(x + 14, y, 6.5f, s);
                c.DrawText("M", x + 14 - 3.2f, y + 2.8f, cx.Font(7.5f, true), f);
                return x + 24;
            case "Toestel":
            {
                var lead = inner != null ? 6f : 14f;     // a longer wire leaves room for a label above the device
                if (!plan) c.DrawLine(x, y, x + lead, y, s);
                var r = new SKRect(x + lead, y - 11, x + lead + 24, y + 11);
                c.DrawRect(r, white); c.DrawRect(r, s);
                var type = A("Type");
                if (type == "Kookfornuis") foreach (var (dx, dy) in new[] { (-5f, -4f), (5f, -4f), (-5f, 4f), (5f, 4f) }) c.DrawCircle(r.MidX + dx, r.MidY + dy, 1.8f, f);
                else if (type == "ElektrischeOven") c.DrawCircle(r.MidX, r.MidY + 3, 2f, f);
                else if (type == "LaadpuntAuto")
                {
                    // charging station: housing with a display, and a holster for the plug on the right
                    c.DrawRect(new SKRect(r.Left + 3, r.Top + 3, r.Right - 3, r.Top + 12), s);
                    using var tiny = cx.Font(4.5f);
                    c.DrawText("EV", r.Left + 7, r.Top + 19, tiny, f);
                    c.DrawLine(r.Right + 3, r.Top + 1, r.Right + 3, r.Bottom - 5, s);
                    c.DrawLine(r.Right, r.Top + 1, r.Right + 3, r.Top + 1, s);
                }
                else if (type == "Koelkast") c.DrawText("*", r.MidX - 3, r.MidY + 4, cx.Font(11, true), f);
                else if (type.Contains("golf", StringComparison.OrdinalIgnoreCase) || type.Contains("Combi", StringComparison.OrdinalIgnoreCase))
                    foreach (var dy in new[] { -6f, 0f, 6f })
                    {
                        using var wave = new SKPath(); wave.MoveTo(r.Left + 5, r.MidY + dy);
                        wave.QuadTo(r.Left + 9, r.MidY + dy - 3, r.Left + 12, r.MidY + dy); wave.QuadTo(r.Left + 15, r.MidY + dy + 3, r.Left + 19, r.MidY + dy);
                        c.DrawPath(wave, s);
                    }
                else if (type == "Vaatwasmachine") { c.DrawCircle(r.MidX, r.MidY, 6f, s); c.DrawLine(r.MidX - 4, r.MidY - 4, r.MidX + 4, r.MidY + 4, s); }
                else
                {
                    var t = A("Type");
                    var text = !string.IsNullOrEmpty(inner) ? inner : t.Length > 0 ? t : n.DisplayName;
                    using var tf = cx.Font(5.5f);
                    c.DrawText(Clip(text, 7), r.Left + 2.5f, r.MidY + 2, tf, f);
                }
                return x + lead + 26;
            }
            case "Nota":
                return x;
            default:
            {
                // Generic symbol from the library, scaled to fit the row.
                if (!plan) c.DrawLine(x, y, x + 6, y, s);
                c.Save(); c.Translate(x + 6, y - 7); c.Scale(0.58f);
                foreach (var d in SymbolLibrary.Get(n.Kind)) using (var p = SKPath.ParseSvgPathData(d)) c.DrawPath(p, s);
                c.Restore();
                return x + 24;
            }
        }
    }

    // ---------------------------------------------------------------- stacked circuits

    static void DrawStack(SKCanvas c, Ctx cx, AreiCircuit circ, float x)
    {
        using var s = cx.Stroke(1.1f); using var heavy = cx.Stroke(1.5f); using var f = cx.Fill(); using var white = cx.White();
        using var font = cx.Font(7); using var bold = cx.Font(7.5f, true); using var letter = cx.Font(11, true); using var lab = cx.Font(7);
        // breaker, letter and ratings exactly as on a normal circuit
        c.DrawRect(x - 3, BusY - 34, 6, 22, white);
        Breaker(c, s, x, BusY - 21);
        c.DrawText(circ.Letter, x - 4 - letter.MeasureText(circ.Letter) / 2 - 8, BusY - 8, letter, f);
        VText(c, circ.BreakerText, x + 10, BusY - 6, font, f);

        // devices from the bottom up
        var heights = circ.Points.Select(p => p.Items[0].Node.Kind switch { "Teller" => 34f, "DomoticaModule" or "Omvormer" => 26f, "Zonnepaneel" => 52f, _ => 24f }).ToList();
        float yBottom = BusY - 60;
        var tops = new List<float>();
        foreach (var h in heights) { tops.Add(yBottom - h); yBottom -= h + 12; }
        var topY = tops.Count == 0 ? BusY - 60 : tops[^1];
        c.DrawLine(x, BusY, x, topY, s);
        for (var i = 0; i < circ.Points.Count; i++)
        {
            var p = circ.Points[i]; var n = p.Items[0].Node; var t = tops[i]; var h = heights[i];
            string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
            switch (n.Kind)
            {
                case "Teller":
                {
                    var r = new SKRect(x - 11, t, x + 11, t + h);
                    c.DrawRect(r, white); c.DrawRect(r, heavy);
                    c.DrawLine(x - 5, t, x - 5, t + h, s);
                    c.Save(); c.Translate(x + 5, t + h - 5); c.RotateDegrees(-90); c.DrawText("kWh", 0, 0, cx.Font(7), f); c.Restore();
                    break;
                }
                case "DomoticaModule": case "Omvormer":
                {
                    var r = new SKRect(x - 26, t, x + 26, t + h);
                    c.DrawRect(r, white); c.DrawRect(r, heavy);
                    c.DrawLine(r.Left, r.Bottom, r.Right, r.Top, s);
                    ElectricalKind(c, cx, A("SymboolUitgangen"), r.Left + 8, r.Top + 7);
                    ElectricalKind(c, cx, A("SymboolIngang"), r.Right - 9, r.Bottom - 7);
                    break;
                }
                case "Zonnepaneel":
                {
                    using var poly = new SKPath();
                    poly.MoveTo(x - 7, t + 8); poly.LineTo(x + 7, t); poly.LineTo(x + 7, t + h - 8); poly.LineTo(x - 7, t + h); poly.Close();
                    c.DrawPath(poly, white); c.DrawPath(poly, heavy);
                    for (var k = 1; k <= 4; k++) { var yy = t + k * (h - 8) / 5f; c.DrawLine(x - 7, yy + 8 - 2, x + 7, yy - 2, s); }
                    // sun
                    float sx = x - 28, sy = t + h / 2;
                    c.DrawCircle(sx, sy, 4.5f, white); c.DrawCircle(sx, sy, 4.5f, s);
                    for (var k = 0; k < 8; k++) { var a = k * Math.PI / 4; c.DrawLine(sx + (float)Math.Cos(a) * 6.5f, sy + (float)Math.Sin(a) * 6.5f, sx + (float)Math.Cos(a) * 9.5f, sy + (float)Math.Sin(a) * 9.5f, s); }
                    if (p.Label.Length > 0) c.DrawText(p.Label, x + 14, t + h / 2 + 3, lab, f);
                    break;
                }
                default:
                    DrawItem(c, cx, n, x, t + h / 2);
                    break;
            }
            if (p.Number > 0)
            {
                var half = n.Kind switch { "Teller" => 11f, "DomoticaModule" or "Omvormer" => 26f, _ => 0f };
                c.DrawText(p.Number.ToString(), x - half - 5 - font.MeasureText(p.Number.ToString()), t + 8, font, f);
            }
        }
        var lines = Wrap(circ.Name, 15).Take(5).ToList();
        for (var i = 0; i < lines.Count; i++)
            VText(c, lines[i], x - 6 + (i - lines.Count + 1) * 9.5f + 9.5f * (lines.Count - 1) / 2 + 4, topY - 10, bold, f);
    }

    /// <summary>Small AC (sine) or DC (solid over dashed line) symbol centred at the given point.</summary>
    static void ElectricalKind(SKCanvas c, Ctx cx, string kind, float x, float y)
    {
        using var s = cx.Stroke(0.9f);
        if (kind == "AC")
        {
            using var p = new SKPath(); p.MoveTo(x - 5, y + 1); p.QuadTo(x - 2.5f, y - 4, x, y + 1); p.QuadTo(x + 2.5f, y + 6, x + 5, y + 1);
            c.DrawPath(p, s);
        }
        else
        {
            c.DrawLine(x - 5, y - 1.5f, x + 5, y - 1.5f, s);
            using var dash = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 0.9f, IsAntialias = true, PathEffect = SKPathEffect.CreateDash([1.8f, 1.2f], 0) };
            c.DrawLine(x - 5, y + 1.5f, x + 5, y + 1.5f, dash);
        }
    }

    // ---------------------------------------------------------------- circuit list

    public static int CircuitListPageCount(AreiDocument doc) => Math.Max(1, (int)Math.Ceiling(doc.Circuits.Count() / (double)(PerColumn * 2)));

    const int PerColumn = 22;

    public static void DrawCircuitList(SKCanvas c, SKTypeface regular, SKTypeface bold, AreiDocument doc, int pageIndex)
    {
        var cx = new Ctx(regular, bold);
        using var f = cx.Fill(); using var lf = cx.Font(12, true); using var nf = cx.Font(9.5f);
        using var stripe = new SKPaint { Color = new SKColor(0xEE, 0xF0, 0xF5), Style = SKPaintStyle.Fill };
        using var rule = new SKPaint { Color = new SKColor(0xD8, 0xDB, 0xE2), Style = SKPaintStyle.Stroke, StrokeWidth = 0.6f };
        var items = doc.CircuitsByLetter().Skip(pageIndex * PerColumn * 2).Take(PerColumn * 2).ToList();
        for (var i = 0; i < items.Count; i++)
        {
            int col = i / PerColumn, row = i % PerColumn;
            float x = col == 0 ? 30 : 435, y = 30 + row * 19.7f, w = 400;
            if (row % 2 == 0) c.DrawRect(x, y, w, 19.7f, stripe);
            c.DrawLine(x, y + 19.7f, x + w, y + 19.7f, rule);
            c.DrawText(items[i].Letter, x + 8, y + 14, lf, f);
            c.DrawText(items[i].Name, x + 55, y + 13.5f, nf, f);
        }
    }

    // ---------------------------------------------------------------- situation plan

    public static bool PlanHasContent(PlanPage p) => p.Elements.Count > 0 || p.Nodes.Count > 0;

    public static void DrawPlanPage(SKCanvas c, SKTypeface regular, SKTypeface bold, PlanPage page, AreiDocument arei, IReadOnlyDictionary<string, DiagramNode> byId)
    {
        var cx = new Ctx(regular, bold);
        var pts = page.Elements.Where(e => e.Kind != PlanElementKind.Figure).SelectMany(e => new[] { e.P1, e.P2 })
            .Concat(page.Elements.Where(e => e.Kind == PlanElementKind.Figure).SelectMany(e => new[]
                { new Pt(e.P1.X - e.Width / 2, e.P1.Y - e.Height / 2), new Pt(e.P1.X + e.Width / 2, e.P1.Y + e.Height / 2) }))
            .Concat(page.Nodes.SelectMany(n => new[] { new Pt(n.Position.X - 300, n.Position.Y - 300), new Pt(n.Position.X + 300, n.Position.Y + 300) })).ToList();
        if (pts.Count == 0) return;
        double x0 = pts.Min(p => p.X) - 300, y0 = pts.Min(p => p.Y) - 300, x1 = pts.Max(p => p.X) + 300, y1 = pts.Max(p => p.Y) + 300;
        const float areaX = 30, areaY = 20, areaW = W - 60, areaH = 470;
        var s = (float)Math.Min(areaW / (x1 - x0), areaH / (y1 - y0));
        var offX = areaX + (areaW - (float)(x1 - x0) * s) / 2;
        var offY = areaY + (areaH - (float)(y1 - y0) * s) / 2;
        SKPoint P(Pt p) => new((float)((p.X - x0) * s + offX), (float)((p.Y - y0) * s + offY));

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
        foreach (var f in page.Elements.Where(f => f.Kind == PlanElementKind.Figure && f.Image != null))
        {
            using var bmp = SKBitmap.Decode(f.Image!);
            if (bmp == null) continue;
            c.Save();
            c.RotateDegrees((float)f.AngleDeg, (float)f.P1.X, (float)f.P1.Y);
            using var ip = new SKPaint { IsAntialias = true, Color = SKColors.White.WithAlpha(150) };
            c.DrawBitmap(bmp, new SKRect((float)(f.P1.X - f.Width / 2), (float)(f.P1.Y - f.Height / 2), (float)(f.P1.X + f.Width / 2), (float)(f.P1.Y + f.Height / 2)), ip);
            c.Restore();
        }
        foreach (var e in page.Elements)
            switch (e.Kind)
            {
                case PlanElementKind.Wall: Line(dark, e.Thickness + 40, e.P1, e.P2); Line(grey, e.Thickness - 20, e.P1, e.P2); break;
                case PlanElementKind.Window:
                    Line(dark, e.Thickness + 40, e.P1, e.P2); Line(white, e.Thickness - 30, e.P1, e.P2); Line(dark, 20, e.P1, e.P2); break;
                case PlanElementKind.Door:
                    Line(white, e.Thickness + 60, e.P1, e.P2);
                    if (FloorPlanSvg.DoorGeometry(e) is { } d) { dark.StrokeCap = SKStrokeCap.Round; Line(dark, 45, d.OpenLeafStart, d.Free); dark.StrokeCap = SKStrokeCap.Butt; }
                    break;
                case PlanElementKind.GarageDoor:
                    Line(white, e.Thickness + 60, e.P1, e.P2);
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
        using var f1 = cx.Fill(); using var small = cx.Font(5.5f); using var room = cx.Font(13);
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
            if (arei.Refs.TryGetValue(n.NodeId, out var r))
            {
                c.DrawText($"{r.Letter}{r.Point}", at.X + 7, at.Y + 15, small, f1);
                if (r.Label.Length > 0) VText(c, Clip(r.Label, 14), at.X - 8, at.Y - 8, cx.Font(4.8f), f1);
            }
        }
    }

    /// <summary>A symbol for the situation plan: no wire stubs, centred on the node's position.</summary>
    static void DrawPlanSymbol(SKCanvas c, Ctx cx, DiagramNode n)
    {
        using var s = cx.Stroke(1f); using var heavy = cx.Stroke(1.4f); using var white = cx.White();
        string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
        switch (n.Kind)
        {
            case "Zonnepaneel":
            {
                using var panel = new SKPath();
                panel.MoveTo(-10, 4); panel.LineTo(-5, -4); panel.LineTo(11, -4); panel.LineTo(6, 4); panel.Close();
                c.DrawPath(panel, s);
                for (var k = 1; k <= 3; k++) c.DrawLine(-10 + k * 4.2f, 4 - 0 * k, -5 + k * 4.2f, -4, s);
                float sx = 1, sy = -11;
                c.DrawCircle(sx, sy, 3.2f, s);
                for (var k = 0; k < 8; k++) { var a = k * Math.PI / 4; c.DrawLine(sx + (float)Math.Cos(a) * 4.6f, sy + (float)Math.Sin(a) * 4.6f, sx + (float)Math.Cos(a) * 7f, sy + (float)Math.Sin(a) * 7f, s); }
                break;
            }
            case "DomoticaModule": case "Omvormer":
            {
                var r = new SKRect(-6, -10, 6, 10);
                c.DrawRect(r, white); c.DrawRect(r, heavy);
                c.DrawLine(r.Left, r.Bottom, r.Right, r.Top, s);
                ElectricalKind(c, cx, A("SymboolUitgangen"), r.Left + 3.5f, r.Top + 4);
                ElectricalKind(c, cx, A("SymboolIngang"), r.Right - 3.5f, r.Bottom - 4);
                break;
            }
            case "Teller":
            {
                var r = new SKRect(-5, -8, 5, 8);
                c.DrawRect(r, white); c.DrawRect(r, heavy);
                using var f = cx.Fill(); c.DrawText("kWh", -6, 3, cx.Font(5), f);
                break;
            }
            default:
            {
                c.Translate(-(ItemWidth(n) - 6) / 2, 0);
                DrawItem(c, cx, n, 0, 0, plan: true);
                break;
            }
        }
    }

    public static Dictionary<string, DiagramNode> IndexById(IEnumerable<DiagramNode> roots)
    {
        var d = new Dictionary<string, DiagramNode>();
        void Walk(DiagramNode n) { if (n.Id.Length > 0) d[n.Id] = n; foreach (var k in n.Children.Concat(n.Satellites)) Walk(k); }
        foreach (var r in roots) Walk(r);
        return d;
    }

    // ---------------------------------------------------------------- parts list

    const int PartsPerPage = 16;

    public static int PartsPageCount(int rows) => Math.Max(1, (int)Math.Ceiling(rows / (double)PartsPerPage));

    public static void DrawParts(SKCanvas c, SKTypeface regular, SKTypeface bold, List<PartRow> rows, int pageIndex, bool symbols)
    {
        var cx = new Ctx(regular, bold);
        using var f = cx.Fill(); using var hf = cx.Font(10, true); using var rf = cx.Font(10);
        using var sym = cx.Stroke(1.1f);
        using var stripe = new SKPaint { Color = new SKColor(0xEE, 0xF0, 0xF5), Style = SKPaintStyle.Fill };
        float y = 30;
        c.DrawText("Aantal", 40, y, hf, f); c.DrawText("Toestel", 140, y, hf, f); c.DrawText("Omschrijving", 300, y, hf, f);
        y += 8;
        var page = rows.Skip(pageIndex * PartsPerPage).Take(PartsPerPage).ToList();
        for (var i = 0; i < page.Count; i++, y += 27)
        {
            if (i % 2 == 1) c.DrawRect(30, y, 780, 27, stripe);
            c.DrawText(page[i].Count.ToString(), 44, y + 17, rf, f);
            if (symbols)
            {
                c.Save(); c.Translate(100, y + 3); c.Scale(0.85f);
                foreach (var d in SymbolLibrary.Get(page[i].Kind)) using (var p = SKPath.ParseSvgPathData(d)) c.DrawPath(p, sym);
                c.Restore();
            }
            c.DrawText(DiagramNode.NameFor(page[i].Kind), 140, y + 17, rf, f);
            c.DrawText(Clip(page[i].Description, 70), 300, y + 17, rf, f);
        }
    }
}
