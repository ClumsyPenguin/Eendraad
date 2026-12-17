using SkiaSharp;
using static Eendraad.Core.Rendering.PageGeometry;
using static Eendraad.Core.Rendering.DrawHelpers;
using static Eendraad.Core.Rendering.ItemSymbols;
using static Eendraad.Core.Rendering.SchemaLayout;
using static Eendraad.Core.Rendering.LabelPlacement;

namespace Eendraad.Core.Rendering;

/// <summary>Small drawing helpers shared by all page renderers.</summary>
internal static class DrawHelpers
{
    /// <summary>Breaker contact: wire gap with a slanted blade and a cross-tick, centred on y.</summary>
    internal static void Breaker(SKCanvas c, SKPaint s, float x, float y)
    {
        c.DrawLine(x, y + 8, x - 5.5f, y - 8, s);
        c.DrawLine(x - 3.5f, y - 11, x + 1, y - 5, s); // cross tick
    }

    internal static void VText(SKCanvas c, string text, float x, float y, SKFont font, SKPaint paint)
    {
        c.Save(); c.Translate(x, y); c.RotateDegrees(-90); c.DrawText(text, 0, 0, font, paint); c.Restore();
    }

    internal static List<string> Wrap(string text, int max)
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

    internal static string Clip(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
}
