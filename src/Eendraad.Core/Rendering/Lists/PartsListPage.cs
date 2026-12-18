using SkiaSharp;
using static Eendraad.Core.Rendering.PageGeometry;
using static Eendraad.Core.Rendering.DrawHelpers;
using static Eendraad.Core.Rendering.ItemSymbols;
using static Eendraad.Core.Rendering.SchemaLayout;
using static Eendraad.Core.Rendering.LabelPlacement;

namespace Eendraad.Core.Rendering;

/// <summary>The parts list page (optional).</summary>
public static class PartsListPage
{
    internal const int PartsPerPage = 16;

    public static int PageCount(int rows) => Math.Max(1, (int)Math.Ceiling(rows / (double)PartsPerPage));

    public static void Draw(SKCanvas c, SKTypeface regular, SKTypeface bold, List<PartRow> rows, int pageIndex, bool symbols)
    {
        var cx = new Ctx(regular, bold);
        using var f = Ctx.Fill(); using var hf = cx.Font(10, true); using var rf = cx.Font(10);
        using var sym = Ctx.Stroke(1.1f);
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
