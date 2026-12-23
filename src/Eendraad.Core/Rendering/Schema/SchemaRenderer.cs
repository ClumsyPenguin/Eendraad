using Eendraad.Core.Rendering.Page;
using SkiaSharp;
using static Eendraad.Core.Rendering.Page.PageGeometry;
using static Eendraad.Core.Rendering.Page.DrawHelpers;
using static Eendraad.Core.Rendering.Symbols.ItemSymbols;
using static Eendraad.Core.Rendering.Schema.SchemaLayout;
using static Eendraad.Core.Rendering.Schema.LabelPlacement;

namespace Eendraad.Core.Rendering.Schema;

/// <summary>Draws the AREI schema page: busbars, circuits, differentials and feeders.</summary>
public static class SchemaRenderer
{
    /// <summary>Where each drawn component sits on the page (node id and rectangle); filled while drawing when set. Used to select by clicking.</summary>
    [ThreadStatic] internal static List<(string NodeId, SKRect Rect)>? ItemsOut;

    /// <summary>A clickable area for a node (several areas may belong to one node: its symbol, its text ...).</summary>
    static void Hit(DiagramNode? n, SKRect rect)
    {
        if (n != null && n.Id.Length > 0) ItemsOut?.Add((n.Id, rect));
    }

    /// <summary>Half the height of what an item draws, so its click area fits it and neighbouring rows (24 apart) never overlap.</summary>
    static float ItemHalfHeight(DiagramNode n) => n.Kind switch
    {
        "Toestel" => 12f,
        "Schakelaar" => 11f,
        "Contactdoos" or "Motor" => 8f,
        "Lichtpunt" => n.Attributes.GetValueOrDefault("Wandverlichting") == "Ja" ? 10f : 8f,
        "Nota" => 6f,
        _ => 9f,
    };

    /// <summary>
    /// The breaker as one area: its symbol, its letter and short-circuit rating, and its ratings text set upwards beside the wire
    /// (at x + 10, so it occupies x + 3 to x + 12). The cable's text begins where the ratings end, at BusY - 44.
    /// </summary>
    static void HitBreaker(AreiCircuit circ, float x, SKFont font)
    {
        var top = Math.Max(BusY - 44, BusY - 8 - font.MeasureText(circ.BreakerText));
        Hit(circ.Breaker, new SKRect(x - 24, top, x + 12, BusY - 3));
    }

    static void Record(DiagramNode n, float x0, float x1, float y)
    {
        var h = ItemHalfHeight(n) + 1;
        ItemsOut?.Add((n.Id, new SKRect(x0 - 1, y - h, x1 + 1, y + h)));
    }

    public static void Draw(SKCanvas c, SKTypeface regular, SKTypeface bold, SchemaPage page, List<LabelBox>? labelBoxes = null)
    {
        var cx = new Ctx(regular, bold);
        using var bus = Ctx.Stroke(1.6f);
        Occ = BuildOccupancy(cx, page);
        LabelsOut = labelBoxes;
        try
        {
            foreach (var block in page.Blocks)
            {
                var (xs, end) = LayoutBlock(block);
                for (var i = 0; i < block.Circuits.Count; i++) DrawCircuit(c, cx, block.Circuits[i], xs[i]);
                c.DrawLine(block.X + 6, BusY, end, BusY, bus);
                Hit(block.Board.BoardNode, new SKRect(block.X + 6, BusY - 2, end, BusY + 4));                  // the busbar is the distribution board
                if (block.First && block.Board.FedByLetter.Length > 0)
                {
                    // a subboard says which circuit feeds it (printed text, so always Dutch); below whatever is drawn under the busbar
                    using var fed = cx.Font(7); using var ink = Ctx.Fill();
                    var below = block.Board.Differential == null ? 14 : block.Board.Feeder.Length > 0 ? 66 : 102;
                    c.DrawText($"Gevoed door kring {block.Board.FedByLetter}", block.X + 30, BusY + below, fed, ink);
                }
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
        finally { Occ = null; LabelsOut = null; }
    }

    /// <summary>Feeder below the busbar: supply symbol, cable, and the differential drawn horizontally.</summary>
    internal static void DrawFeeder(SKCanvas c, Ctx cx, AreiBoard board, float dx, float busLeft)
    {
        using var s = Ctx.Stroke(1.1f); using var thick = Ctx.Stroke(1.6f); using var f = Ctx.Fill();
        using var font = cx.Font(7.5f);
        float y = BusY + 30, left = Math.Max(busLeft + 6, dx - 150);
        c.DrawLine(dx, BusY, dx, y, s);
        c.DrawLine(left, y, dx, y, s);
        // supply symbol at the far end: three bars above the line
        for (var i = 0; i < 3; i++) c.DrawLine(left + 2 + i * 2f, y - 9 + i * 3.2f, left + 14 - i * 2f, y - 9 + i * 3.2f, s);
        c.DrawLine(left + 8, y - 9, left + 8, y, s);
        // differential contact, slanted across the line
        var bx = dx - 55;
        using var white = Ctx.White();
        c.DrawRect(bx - 5, y - 4, 22, 8, white);
        c.DrawLine(bx, y, bx + 13, y - 8.5f, s);
        c.DrawCircle(bx - 0.5f, y, 1.5f, f);
        using (var dash = Ctx.Stroke(0.8f)) using (var eff = SKPathEffect.CreateDash([2.5f, 2f], 0))
        {
            dash.PathEffect = eff;
            using var link = new SKPath(); link.MoveTo(bx + 6.5f, y - 4.2f); link.LineTo(bx + 6.5f, y - 12); link.LineTo(bx + 26, y - 12); link.LineTo(bx + 26, y - 5.5f);
            c.DrawPath(link, dash);
        }
        c.DrawOval(new SKRect(bx + 22, y - 5.5f, bx + 30, y + 5.5f), s);
        c.DrawText(board.Feeder, left + 2, y + 14, font, f);
        c.DrawText(board.DifferentialLine1, bx - 8, y + 14, font, f);
        if (board.DifferentialLine2.Length > 0) c.DrawText(board.DifferentialLine2, bx + 4, y + 25, font, f);
        Hit(board.FeederCable, new SKRect(left, y - 5, bx - 8, y + 5));                                              // the cable along the feeder line
        Hit(board.FeederCable, new SKRect(left, y + 5, Math.Max(left + 12, left + 2 + font.MeasureText(board.Feeder)), y + 17));
        Hit(board.Differential, new SKRect(bx - 10, y - 12, bx + 70, y + 28));                                       // the differential and its ratings
        // earth at the busbar's left end
        c.DrawLine(busLeft + 2, BusY, busLeft + 2, BusY + 10, s);
        c.DrawLine(busLeft - 4, BusY + 10, busLeft + 8, BusY + 10, s);
        c.DrawLine(busLeft - 1.5f, BusY + 13.5f, busLeft + 5.5f, BusY + 13.5f, s);
        c.DrawLine(busLeft + 0.2f, BusY + 17, busLeft + 3.8f, BusY + 17, s);
    }

    internal static void DrawDifferential(SKCanvas c, Ctx cx, AreiBoard board, float x, bool meter, float busLeft, float busRight)
    {
        using var s = Ctx.Stroke(1.1f); using var thick = Ctx.Stroke(1.6f); using var f = Ctx.Fill();
        using var font = cx.Font(7);
        float top = BusY, bottom = BusY + 90;
        c.DrawLine(x, top, x, bottom, s);
        Breaker(c, s, x, top + 30);
        // earth-leakage sensing: a ring round the wire, linked to the contact by a dashed line
        using (var dash = Ctx.Stroke(0.8f)) using (var eff = SKPathEffect.CreateDash([2.5f, 2f], 0))
        {
            dash.PathEffect = eff;
            using var link = new SKPath(); link.MoveTo(x - 2.8f, top + 30); link.LineTo(x - 11, top + 30); link.LineTo(x - 11, top + 50); link.LineTo(x - 5, top + 50);
            c.DrawPath(link, dash);
        }
        c.DrawOval(new SKRect(x - 5.5f, top + 46.5f, x + 5.5f, top + 53.5f), s);
        VText(c, board.DifferentialLine1, x + 12, top + 78, font, f);
        if (board.DifferentialLine2.Length > 0) VText(c, board.DifferentialLine2, x + 20, top + 78, font, f);
        Hit(board.Differential, new SKRect(x - 13, top + 6, x + 29, top + 84));                                       // the differential, its symbol and ratings
        // supply line: the full width on the page that shows the meter, a short stub elsewhere
        c.DrawLine(busLeft, bottom, meter ? Right : Math.Min(busLeft + 70, busRight), bottom, thick);
        c.DrawLine(x - 12, bottom, x - 12, bottom + 14, s);
        c.DrawLine(x - 18, bottom + 14, x - 6, bottom + 14, s);
        c.DrawLine(x - 15, bottom + 17.5f, x - 9, bottom + 17.5f, s);
        c.DrawLine(x - 13.5f, bottom + 21, x - 10.5f, bottom + 21, s);
        if (!meter) return;
        c.DrawLine(x + 84, bottom, x + 84, bottom + 14, s);
        using var white = Ctx.White();
        var r = new SKRect(x + 66, bottom + 14, x + 102, bottom + 36);
        c.DrawRect(r, white); c.DrawRect(r, s);
        using var kwh = cx.Font(7);
        c.DrawText("kWh", r.Left + 10, r.Bottom - 7, kwh, f);
        Hit(board.Meter, r);
    }

    /// <summary>
    /// AREI cable markings on the circuit wire: slashes for the number of conductors (one per conductor up to three,
    /// otherwise one slash and the number) and a sign for the way the cable is laid (in a wall, on a wall, in a conduit,
    /// underground, overhead).
    /// </summary>
    internal static void CableMarks(SKCanvas c, Ctx cx, DiagramNode cable, float x)
    {
        using var s = Ctx.Stroke(0.9f); using var f = Ctx.Fill();
        cable.Attributes.TryGetValue("AantalGeleiders", out var count);
        if (int.TryParse(count, out var n) && n > 0)
        {
            var slashes = n <= 3 ? n : 1;
            for (var i = 0; i < slashes; i++)
            {
                var y = BusY - 54 - i * 3.5f;
                c.DrawLine(x - 3.5f, y + 3, x + 3.5f, y - 3, s);
            }
            if (n > 3) { using var small = cx.Font(6, true); c.DrawText(n.ToString(), x - 4 - small.MeasureText(n.ToString()), BusY - 57, small, f); }
        }
        cable.Attributes.TryGetValue("Plaatsing", out var place);
        cable.Attributes.TryGetValue("InBuis", out var conduit);
        var my = BusY - 70f;
        switch (place)
        {
            case "InWand": Comb(c, s, x, my, 1); break;      // comb on the wire: laid in a wall
            case "OpWand": Comb(c, s, x, my, 1); c.DrawLine(x - 6, my - 6, x - 6, my + 6, s); break;   // comb with a line beside it: laid on a wall
            case "Ondergronds":                              // three shortening lines: the earth
                c.DrawLine(x - 4, my, x + 4, my, s); c.DrawLine(x - 2.7f, my + 2.5f, x + 2.7f, my + 2.5f, s); c.DrawLine(x - 1.3f, my + 5, x + 1.3f, my + 5, s);
                break;
            case "Luchtleiding": c.DrawCircle(x, my, 2.6f, s); break;   // a ring on the wire: overhead line
        }
        if (conduit == "Ja") c.DrawCircle(x - 11, my - 0.5f, 2.4f, s);   // a ring beside the wire: in a conduit
    }

    static void Comb(SKCanvas c, SKPaint s, float x, float y, int side)
    {
        // the wire is vertical; the comb stands to the left (laid in) or right (laid on) with two short teeth
        var w = 4 * -side;
        c.DrawLine(x, y - 4, x + w, y - 4, s); c.DrawLine(x + w, y - 4, x + w, y + 4, s); c.DrawLine(x + w, y + 4, x, y + 4, s);
        c.DrawLine(x + w, y, x, y, s);
    }

    internal static void DrawCircuit(SKCanvas c, Ctx cx, AreiCircuit circ, float x)
    {
        using var s = Ctx.Stroke(1.1f); using var f = Ctx.Fill();
        using var font = cx.Font(7); using var bold = cx.Font(7.5f, true); using var letter = cx.Font(11, true);
        if (circ.IsStack) { DrawStack(c, cx, circ, x); return; }
        const float firstY = 93, step = 24;
        var n = Math.Max(1, circ.Points.Count);
        var topY = BusY - firstY - (n - 1) * step;
        // wire from busbar to the top point
        c.DrawLine(x, BusY, x, topY, s);
        // breaker just above the busbar, circuit letter beside it, ratings alongside
        using var white = Ctx.White();
        c.DrawRect(x - 3, BusY - 34, 6, 22, white);
        Breaker(c, s, x, BusY - 21);
        c.DrawText(circ.Letter, x - 4 - letter.MeasureText(circ.Letter) / 2 - 8, BusY - 8, letter, f);
        VText(c, circ.BreakerText, x + 10, BusY - 6, font, f);
        VText(c, circ.CableText, x + 10, BusY - 44, font, f);
        // clickable: the breaker with its letter and ratings, the cable (its text and the wire), the circuit name
        HitBreaker(circ, x, font);
        if (circ.CableText.Length > 0) Hit(circ.Cable, new SKRect(x + 3, BusY - 44 - font.MeasureText(circ.CableText) - 1, x + 12, BusY - 45));      // the text, set upwards at x + 10
        Hit(circ.Cable, new SKRect(x - 3, topY, x + 3, BusY - 46));
        if (circ.Cable != null) CableMarks(c, cx, circ.Cable, x);
        if (circ.ShortCircuit.Length > 0)
        {
            using var box = Ctx.Stroke(0.8f);
            c.DrawRect(x - 14, BusY - 42, 8, 22, box);
            VText(c, circ.ShortCircuit, x - 6.5f, BusY - 22, cx.Font(5.5f), f);
        }
        // points
        foreach (var p in circ.Points)
        {
            var y = BusY - firstY - (p.Number - 1) * step;
            c.DrawText(p.Number.ToString(), x - 7 - font.MeasureText(p.Number.ToString()), y + 2.5f, font, f);
            float ix = x;
            using var dot = Ctx.Fill();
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
                Record(item.Node, start, ix, y);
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
                    Occ?.Add(r);
                    LabelsOut?.Add(new LabelBox(item.Node.Id, item.NoteId, item.Label, r, true, (start + ix) / 2, y));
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
                    LabelsOut?.Add(new LabelBox(item.Node.Id, item.NoteId, item.Label, rect, false, (start + ix) / 2, y));
                }
                for (var li = 0; li < labelLines.Length; li++)
                {
                    var ty = down ? baseY + li * 8f : baseY - (labelLines.Length - 1 - li) * 8f;
                    c.DrawText(labelLines[li], center ? tx - lab.MeasureText(labelLines[li]) / 2 : tx, ty, lab, f);
                }
            }
            // A bare note directly under the cable has no symbol: print its text beside the point.
            if (p.Items.All(i => i.Node.Kind == "Nota") && p.Label.Length > 0)
            {
                var text = Clip(p.Label, 24);
                c.DrawText(text, x + 6, y - 4, lab, f);
                // the text itself is what is clicked to select the note
                ItemsOut?.Add((p.Items[0].Node.Id, new SKRect(x + 4, y - 14, x + 8 + lab.MeasureText(text), y + 4)));
            }
        }
        // circuit name, wrapped and set vertically above the wire
        var lines = Wrap(circ.Name, 15).Take(5).ToList();
        for (var i = 0; i < lines.Count; i++)
            VText(c, lines[i], x - 6 + (i - lines.Count + 1) * 9.5f + 9.5f * (lines.Count - 1) / 2 + 4, topY - 10, bold, f);
        if (lines.Count > 0)
        {
            // the lines are set upwards, one baseline each (the same positions as above): the box spans exactly those
            var baselines = Enumerable.Range(0, lines.Count).Select(i => x - 6 + (i - lines.Count + 1) * 9.5f + 9.5f * (lines.Count - 1) / 2 + 4).ToList();
            var nameWidth = lines.Max(l => bold.MeasureText(l));
            Hit(circ.Breaker, new SKRect(baselines.Min() - 8, topY - 10 - nameWidth - 2, baselines.Max() + 3, topY - 8));
        }
    }

    internal static void DrawStack(SKCanvas c, Ctx cx, AreiCircuit circ, float x)
    {
        using var s = Ctx.Stroke(1.1f); using var heavy = Ctx.Stroke(1.5f); using var f = Ctx.Fill(); using var white = Ctx.White();
        using var font = cx.Font(7); using var bold = cx.Font(7.5f, true); using var letter = cx.Font(11, true); using var lab = cx.Font(7);
        // breaker, letter and ratings exactly as on a normal circuit
        c.DrawRect(x - 3, BusY - 34, 6, 22, white);
        Breaker(c, s, x, BusY - 21);
        c.DrawText(circ.Letter, x - 4 - letter.MeasureText(circ.Letter) / 2 - 8, BusY - 8, letter, f);
        VText(c, circ.BreakerText, x + 10, BusY - 6, font, f);
        HitBreaker(circ, x, font);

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
                    Hit(n, r);
                    break;
                }
                case "DomoticaModule": case "Omvormer":
                {
                    var r = new SKRect(x - 26, t, x + 26, t + h);
                    c.DrawRect(r, white); c.DrawRect(r, heavy);
                    c.DrawLine(r.Left, r.Bottom, r.Right, r.Top, s);
                    ElectricalKind(c, cx, A("SymboolUitgangen"), r.Left + 8, r.Top + 7);
                    ElectricalKind(c, cx, A("SymboolIngang"), r.Right - 9, r.Bottom - 7);
                    Hit(n, r);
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
                    Hit(n, new SKRect(x - 34, t - 2, x + 16, t + h + 2));
                    break;
                }
                default:
                    { var end = DrawItem(c, cx, n, x, t + h / 2); Record(n, x, end, t + h / 2); }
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
}
