using SkiaSharp;
using static Eendraad.Core.Rendering.PageGeometry;
using static Eendraad.Core.Rendering.DrawHelpers;
using static Eendraad.Core.Rendering.ItemSymbols;
using static Eendraad.Core.Rendering.SchemaLayout;
using static Eendraad.Core.Rendering.LabelPlacement;

namespace Eendraad.Core.Rendering;

/// <summary>The circuit list page (letter and name, two columns).</summary>
public static class CircuitListPage
{
    public static int PageCount(AreiDocument doc) => Math.Max(1, (int)Math.Ceiling(doc.Circuits.Count() / (double)(PerColumn * 2)));

    internal const int PerColumn = 22;

    public static void Draw(SKCanvas c, SKTypeface regular, SKTypeface bold, AreiDocument doc, int pageIndex)
    {
        var cx = new Ctx(regular, bold);
        using var f = Ctx.Fill(); using var lf = cx.Font(12, true); using var nf = cx.Font(9.5f);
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
}
