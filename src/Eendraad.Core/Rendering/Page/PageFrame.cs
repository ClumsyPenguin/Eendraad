using SkiaSharp;
using static Eendraad.Core.Rendering.PageGeometry;
using static Eendraad.Core.Rendering.DrawHelpers;
using static Eendraad.Core.Rendering.ItemSymbols;
using static Eendraad.Core.Rendering.SchemaLayout;
using static Eendraad.Core.Rendering.LabelPlacement;

namespace Eendraad.Core.Rendering;

/// <summary>Frame and title block drawn on every page.</summary>
public static class PageFrame
{
    public static void Draw(SKCanvas c, SKTypeface regular, SKTypeface bold, DocumentInfo? info, string type, int page, int pages, bool block = true)
    {
        var cx = new Ctx(regular, bold);
        using var frame = Ctx.Stroke(1.6f);
        c.DrawRect(6, 6, W - 12, H - 12, frame);
        if (!block) return;
        using var thin = Ctx.Stroke(1.1f);
        using var t = Ctx.Fill();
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

    internal static string FormatDate(string? iso) =>
        DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d.ToString("dd/MM/yyyy") : "";
}
