using Eendraad.Core.Rendering.Page;
using SkiaSharp;
using static Eendraad.Core.Rendering.Page.DrawHelpers;
using static Eendraad.Core.Rendering.Schema.SchemaLayout;

namespace Eendraad.Core.Rendering.Symbols;

/// <summary>Drawing of single items (sockets, switches, lights, appliances) for the schema and the situation plan.</summary>
internal static class ItemSymbols
{
    /// <summary>How many sockets a Contactdoos stands for (the format counts "Een" ... "Tien").</summary>
    internal static int SocketCount(DiagramNode n) => n.Attributes.GetValueOrDefault("Aantal") switch
    {
        "Twee" => 2, "Drie" => 3, "Vier" => 4, "Vijf" => 5, "Zes" => 6, "Zeven" => 7, "Acht" => 8, "Negen" => 9, "Tien" => 10, _ => 1,
    };

    internal static bool KnownAppliance(DiagramNode n)
    {
        var t = n.Attributes.TryGetValue("Type", out var v) ? v : "";
        return t is "Kookfornuis" or "ElektrischeOven" or "Koelkast" or "Vaatwasmachine" or "LaadpuntAuto" or "Diepvriezer" or "Wasmachine" or "Droogkast"
            || t.Contains("golf", StringComparison.OrdinalIgnoreCase) || t.Contains("Combi", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Draws one item at row y, starting at the wire end x; returns the x where the next item begins.</summary>
    internal static float DrawItem(SKCanvas c, Ctx cx, DiagramNode n, float x, float y, string? inner = null, bool plan = false)
    {
        using var s = Ctx.Stroke(1f); using var f = Ctx.Fill(); using var white = Ctx.White();
        string A(string k) => n.Attributes.TryGetValue(k, out var v) ? v : "";
        switch (n.Kind)
        {
            case "Contactdoos":
            {
                // Geometry after Stein Heselmans' openscad-AREI (MIT): wire -> earthing bar, half-ring opening away
                // from the wire, short child-protection ticks at the open ends. Several sockets repeat the unit.
                var count = SocketCount(n);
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
                var sx = x + 3 + r;      // centre of the first socket
                if (A("HalfWaterdicht") == "Ja") c.DrawText("h", sx + 1, y - 8.5f, cx.Font(6.5f, true), f);
                if (A("IngebouwdeSchakelaar") is "Enkelpolig" or "Dubbelpolig" or "Driepolig" or "Vierpolig")
                {
                    // a switch built into the socket: a blade with a flag on the wire side, two-pole gets a second flag
                    c.DrawLine(x + 3, y - 1, x + 9, y - 11, s); c.DrawLine(x + 9, y - 11, x + 13, y - 10, s);
                    if (A("IngebouwdeSchakelaar") != "Enkelpolig") c.DrawLine(x + 7.8f, y - 9, x + 11.6f, y - 7.8f, s);
                }
                if (A("IngebouwdeTransformator") == "Ja") { c.DrawCircle(sx - 1.5f, y + 10, 2.6f, s); c.DrawCircle(sx + 1.5f, y + 10, 2.6f, s); }
                return x + 3 + (count - 1) * pitch + r + 6;
            }
            case "Schakelaar":
            {
                // Open circle on the wire with a diagonal and a small flag; two-way adds a leg downwards.
                if (!plan) c.DrawLine(x, y, x + 6, y, s);
                c.DrawCircle(x + 8.5f, y, 2.6f, white); c.DrawCircle(x + 8.5f, y, 2.6f, s);
                c.DrawLine(x + 10.1f, y - 2f, x + 16, y - 11, s);
                c.DrawLine(x + 16, y - 11, x + 21, y - 9.5f, s);
                var type = A("Type");
                // Two-way (and the crossing/double variants) add legs: down-left for a two-way, plus mirrored legs for a cross.
                if (type is "Wissel" or "DubbeleWissel" or "Kruis")
                {
                    c.DrawLine(x + 6.9f, y + 2f, x + 1.5f, y + 10.5f, s);
                    c.DrawLine(x + 1.5f, y + 10.5f, x - 3.5f, y + 10.5f, s);
                }
                if (type == "Kruis")
                {
                    // the other two legs of a four-way switch: up-left and down-right
                    c.DrawLine(x + 6.9f, y - 2f, x + 1.5f, y - 10.5f, s);
                    c.DrawLine(x + 1.5f, y - 10.5f, x - 3.5f, y - 10.5f, s);
                    c.DrawLine(x + 10.1f, y + 2f, x + 15.5f, y + 10.5f, s);
                    c.DrawLine(x + 15.5f, y + 10.5f, x + 20.5f, y + 9f, s);
                }
                if (type is "DubbeleAansteking" or "DubbeleWissel")
                {
                    // a second, parallel contact
                    c.DrawLine(x + 11.6f, y - 0.5f, x + 17.5f, y - 9.5f, s);
                    c.DrawLine(x + 17.5f, y - 9.5f, x + 22.5f, y - 8f, s);
                }
                // Poles beyond one are shown as short ticks across the contact.
                var ticks = A("AantalPolen") switch { "Dubbelpolig" => 2, "Driepolig" => 3, "Vierpolig" => 4, _ => 0 };
                for (var k = 0; k < ticks; k++)
                {
                    float t = 0.45f + k * 0.14f, px = x + 10.1f + 5.9f * t, py = y - 2f - 9f * t;
                    c.DrawLine(px - 1.8f, py - 1.5f, px + 1.8f, py + 1.5f, s);
                }
                if (A("Dimmer") == "Ja")
                {
                    using var tri = new SKPath(); tri.MoveTo(x + 11.5f, y - 7.5f); tri.LineTo(x + 18, y - 11f); tri.LineTo(x + 14.5f, y - 3.5f); tri.Close();
                    c.DrawPath(tri, s);
                }
                if (A("Trekschakelaar") == "Ja") c.DrawLine(x + 16, y - 11, x + 14, y - 14.5f, s);
                if (A("HalfWaterdicht") == "Ja") c.DrawText("h", x + 5, y - 9, cx.Font(6.5f), f);
                if (A("Verklikkerlamp") == "Ja") c.DrawCircle(x + 4.5f, y - 6f, 1.6f, s);
                if (A("VertraagdeOpening") == "Ja") c.DrawText("t", x + 18, y - 9, cx.Font(6.5f, true), f);
                if (A("Signalisatielamp") == "Ja")
                {
                    // the lamp lights when the device switched on is running: a crossed circle, tied to the switch
                    c.DrawLine(x + 3, y, x + 3, y + 8, s); c.DrawCircle(x + 3, y + 11, 3f, white); c.DrawCircle(x + 3, y + 11, 3f, s);
                    c.DrawLine(x + 1, y + 9, x + 5, y + 13, s); c.DrawLine(x + 5, y + 9, x + 1, y + 13, s);
                }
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
                var emergency = A("NoodverlivhtingType");
                c.DrawLine(cx0 - 5.5f, y - 5.5f, cx0 + 5.5f, y + 5.5f, s);
                c.DrawLine(cx0 - 5.5f, y + 5.5f, cx0 + 5.5f, y - 5.5f, s);
                if (!plan) c.DrawLine(x + 8, y, cx0 - 5.5f, y, s);
                if (wall) c.DrawLine(cx0 - 6.5f, y + 9, cx0 + 6.5f, y + 9, s);
                if (emergency is "Centraal" or "Decentraal") c.DrawCircle(cx0, y, 1.9f, f);     // filled dot: safety light
                if (emergency == "Decentraal") c.DrawRect(new SKRect(cx0 - 8, y - 8, cx0 + 8, y + 8), s);   // framed: stand-alone unit
                if (A("IngebouwdeSchakelaar") == "Ja") { c.DrawLine(cx0 + 5.5f, y - 5.5f, cx0 + 9, y - 8.5f, s); c.DrawLine(cx0 + 9, y - 8.5f, cx0 + 11.5f, y - 7.5f, s); }
                if (A("HalfWaterdicht") == "Ja") c.DrawText("h", cx0 + 6, y + 9, cx.Font(6.5f, true), f);
                if (amount > 1 && !plan) c.DrawText($"x{amount}", cx0 - 4, y - 9, cx.Font(6.5f), f);
                return cx0 + (emergency == "Decentraal" ? 11 : 8);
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
                else if (type == "Diepvriezer") c.DrawText("***", r.MidX - 8, r.MidY + 4.5f, cx.Font(11, true), f);
                else if (type == "Wasmachine") { c.DrawCircle(r.MidX, r.MidY, 7, s); c.DrawCircle(r.MidX, r.MidY, 2.6f, f); }
                else if (type == "Droogkast")
                {
                    c.DrawCircle(r.MidX - 3.5f, r.MidY - 4, 2.6f, s); c.DrawCircle(r.MidX + 3.5f, r.MidY - 4, 2.6f, s); c.DrawCircle(r.MidX, r.MidY + 5, 2.2f, f);
                }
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
                foreach (var d in SymbolLibrary.Get(n)) using (var p = SKPath.ParseSvgPathData(d)) c.DrawPath(p, s);
                c.Restore();
                if (n.Kind == "Smeltveiligheid" && !plan)
                {
                    // the rating above the fuse, like "gG 16A"
                    var rating = string.Join(" ", new[] { A("Type"), A("NominaleStroomsterkte").Length > 0 ? A("NominaleStroomsterkte") + "A" : "" }.Where(t => t.Length > 0));
                    if (rating.Length > 0) c.DrawText(rating, x + 6, y - 9, cx.Font(6f), f);
                }
                return x + 24;
            }
        }
    }

    /// <summary>Small AC (sine) or DC (solid over dashed line) symbol centred at the given point.</summary>
    internal static void ElectricalKind(SKCanvas c, Ctx cx, string kind, float x, float y)
    {
        using var s = Ctx.Stroke(0.9f);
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

    /// <summary>A symbol for the situation plan: no wire stubs, centred on the node's position.</summary>
    internal static void DrawPlanSymbol(SKCanvas c, Ctx cx, DiagramNode n)
    {
        using var s = Ctx.Stroke(1f); using var heavy = Ctx.Stroke(1.4f); using var white = Ctx.White();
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
                using var f = Ctx.Fill(); c.DrawText("kWh", -6, 3, cx.Font(5), f);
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
}
