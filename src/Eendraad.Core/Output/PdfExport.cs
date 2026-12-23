using Eendraad.Core.Rendering.Lists;
using Eendraad.Core.Rendering.Page;
using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Schema;
using SkiaSharp;

namespace Eendraad.Core.Output;

public static class PdfExport
{
    /// <summary>One page of the document: its type (for the title block) and how to draw its content.</summary>
    public sealed record PageSpec(string Type, Action<SKCanvas> Draw, SchemaPage? Schema = null);

    /// <summary>The <see cref="PageSpec.Type"/> of a floor plan page.</summary>
    public const string SituationPlanType = "Situatieschema";

    static (SKTypeface Regular, SKTypeface Bold) FontPair() => (Fonts.Regular, Fonts.Bold);

    /// <summary>The ordered pages of the AREI document: schema, situation plans, circuit list, parts list.</summary>
    public static List<PageSpec> BuildPages(IReadOnlyList<DiagramNode> roots, DocumentInfo? info, FloorPlan? plan, bool includePartsList = false)
    {
        var (regular, bold) = FontPair();
        var arei = AreiBuilder.Build(roots, info?.Poles ?? AreiBuilder.Poles);
        var byId = PlanRenderer.IndexById(roots);
        var pages = new List<PageSpec>();
        foreach (var sp in SchemaLayout.PlanSchemaPages(arei))
            pages.Add(new("Eendraadschema", c => SchemaRenderer.Draw(c, regular, bold, sp), sp));
        if (plan != null)
            foreach (var pg in plan.Pages.Where(PlanRenderer.HasContent))
            {
                var page = pg;
                pages.Add(new(SituationPlanType, c => PlanRenderer.Draw(c, regular, bold, page, arei, byId)));
            }
        for (var i = 0; i < CircuitListPage.PageCount(arei); i++)
        {
            var idx = i;
            pages.Add(new("Lijst Kringen", c => CircuitListPage.Draw(c, regular, bold, arei, idx)));
        }
        var parts = Reports.Parts(roots);
        for (var i = 0; includePartsList && parts.Count > 0 && i < PartsListPage.PageCount(parts.Count); i++)
        {
            var idx = i;
            pages.Add(new("Materiaallijst", c => PartsListPage.Draw(c, regular, bold, parts, idx, info?.SymbolsInParts ?? true)));
        }
        return pages;
    }

    /// <summary>Where the labels of a schema page end up (empty for other page types); used for hit testing and dragging.</summary>
    public static List<LabelBox> LabelBoxes(PageSpec page)
    {
        var boxes = new List<LabelBox>();
        if (page.Schema == null) return boxes;
        var (regular, bold) = FontPair();
        using var bmp = new SKBitmap(8, 8);
        using var canvas = new SKCanvas(bmp);
        SchemaRenderer.Draw(canvas, regular, bold, page.Schema, boxes);
        return boxes;
    }

    /// <summary>Where each component of a schema page is drawn, for selecting by clicking.</summary>
    public static List<(string NodeId, SKRect Rect)> ItemBoxes(PageSpec page)
    {
        var items = new List<(string, SKRect)>();
        if (page.Schema == null) return items;
        var (regular, bold) = FontPair();
        using var bmp = new SKBitmap(8, 8);
        using var canvas = new SKCanvas(bmp);
        SchemaRenderer.ItemsOut = items;
        try { SchemaRenderer.Draw(canvas, regular, bold, page.Schema); }
        finally { SchemaRenderer.ItemsOut = null; }
        return items;
    }

    /// <summary>Draws a finished page (content, frame and title block) onto a canvas in A4-landscape points.</summary>
    public static void DrawPage(SKCanvas canvas, PageSpec page, int number, int total, DocumentInfo? info)
    {
        var (regular, bold) = FontPair();
        page.Draw(canvas);
        PageFrame.Draw(canvas, regular, bold, info, page.Type, number, total);
    }

    /// <summary>Renders one page to PNG bytes; <paramref name="pixelsPerPoint"/> 2 gives roughly 1700x1200.</summary>
    public static byte[] RenderPng(PageSpec page, int number, int total, DocumentInfo? info, float pixelsPerPoint = 2f)
    {
        var w = (int)(PageGeometry.W * pixelsPerPoint); var h = (int)(PageGeometry.H * pixelsPerPoint);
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
            using var canvas = doc.BeginPage(PageGeometry.W * scale, PageGeometry.H * scale);
            canvas.Scale(scale);
            DrawPage(canvas, pages[i], i + 1, pages.Count, info);
            doc.EndPage();
        }
        doc.Close();
    }
}
