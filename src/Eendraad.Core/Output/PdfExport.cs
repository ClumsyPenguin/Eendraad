using SkiaSharp;

namespace Eendraad.Core.Output;

public static class PdfExport
{
    /// <summary>One page of the document: its type (for the title block) and how to draw its content.</summary>
    public sealed record PageSpec(string Type, Action<SKCanvas> Draw, AreiPages.SchemaPage? Schema = null);

    static (SKTypeface Regular, SKTypeface Bold) Fonts() =>
        (SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default,
         SKTypeface.FromFamilyName("Helvetica", SKFontStyle.Bold) ?? SKTypeface.Default);

    /// <summary>The ordered pages of the AREI document: schema, situation plans, circuit list, parts list.</summary>
    public static List<PageSpec> BuildPages(IReadOnlyList<DiagramNode> roots, DocumentInfo? info, FloorPlan? plan, bool includePartsList = false)
    {
        var (regular, bold) = Fonts();
        var arei = AreiBuilder.Build(roots, info?.Poles ?? AreiBuilder.Poles);
        var byId = AreiPages.IndexById(roots);
        var pages = new List<PageSpec>();
        foreach (var sp in AreiPages.PlanSchemaPages(arei))
            pages.Add(new("Eendraadschema", c => AreiPages.DrawSchemaPage(c, regular, bold, sp), sp));
        if (plan != null)
            foreach (var pg in plan.Pages.Where(AreiPages.PlanHasContent))
            {
                var page = pg;
                pages.Add(new("Situatieschema", c => AreiPages.DrawPlanPage(c, regular, bold, page, arei, byId)));
            }
        for (var i = 0; i < AreiPages.CircuitListPageCount(arei); i++)
        {
            var idx = i;
            pages.Add(new("Lijst Kringen", c => AreiPages.DrawCircuitList(c, regular, bold, arei, idx)));
        }
        var parts = Reports.Parts(roots);
        for (var i = 0; includePartsList && parts.Count > 0 && i < AreiPages.PartsPageCount(parts.Count); i++)
        {
            var idx = i;
            pages.Add(new("Materiaallijst", c => AreiPages.DrawParts(c, regular, bold, parts, idx, info?.SymbolsInParts ?? true)));
        }
        return pages;
    }

    /// <summary>Where the labels of a schema page end up (empty for other page types); used for hit testing and dragging.</summary>
    public static List<AreiPages.LabelBox> LabelBoxes(PageSpec page)
    {
        var boxes = new List<AreiPages.LabelBox>();
        if (page.Schema == null) return boxes;
        var (regular, bold) = Fonts();
        using var bmp = new SKBitmap(8, 8);
        using var canvas = new SKCanvas(bmp);
        AreiPages.DrawSchemaPage(canvas, regular, bold, page.Schema, boxes);
        return boxes;
    }

    /// <summary>Draws a finished page (content, frame and title block) onto a canvas in A4-landscape points.</summary>
    public static void DrawPage(SKCanvas canvas, PageSpec page, int number, int total, DocumentInfo? info)
    {
        var (regular, bold) = Fonts();
        page.Draw(canvas);
        AreiPages.Frame(canvas, regular, bold, info, page.Type, number, total);
    }

    /// <summary>Renders one page to PNG bytes; <paramref name="pixelsPerPoint"/> 2 gives roughly 1700x1200.</summary>
    public static byte[] RenderPng(PageSpec page, int number, int total, DocumentInfo? info, float pixelsPerPoint = 2f)
    {
        var w = (int)(AreiPages.W * pixelsPerPoint); var h = (int)(AreiPages.H * pixelsPerPoint);
        using var bmp = new SKBitmap(w, h);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.White);
        canvas.Scale(pixelsPerPoint);
        DrawPage(canvas, page, number, total, info);
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>
    /// Writes an AREI-style document: eendraadschema pages, situation plans, circuit list and parts list,
    /// each with a frame and title block.
    /// </summary>
    public static void Write(string path, IReadOnlyList<DiagramNode> roots, string title, DocumentInfo? info = null, FloorPlan? plan = null, bool includePartsList = false)
    {
        var scale = info?.Paper == "A3" ? 1.41421f : 1f;
        var pages = BuildPages(roots, info, plan, includePartsList);
        using var stream = SKFileWStream.OpenStream(path);
        using var doc = SKDocument.CreatePdf(stream, new SKDocumentPdfMetadata { Title = title });
        for (var i = 0; i < pages.Count; i++)
        {
            using var canvas = doc.BeginPage(AreiPages.W * scale, AreiPages.H * scale);
            canvas.Scale(scale);
            DrawPage(canvas, pages[i], i + 1, pages.Count, info);
            doc.EndPage();
        }
        doc.Close();
    }
}
