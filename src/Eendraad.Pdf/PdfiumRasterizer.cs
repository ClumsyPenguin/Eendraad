using System.Runtime.InteropServices;
using Docnet.Core;
using Docnet.Core.Models;
using Eendraad.Core.Rendering.Plan;
using SkiaSharp;

namespace Eendraad.Pdf;

/// <summary>Renders the first page of a PDF with PDFium.</summary>
public sealed class PdfiumRasterizer : IPdfRasterizer
{
    const double MaxEnlargement = 4;          // a tiny page is not blown up beyond this

    public Task<byte[]> RenderFirstPageAsync(byte[] pdf, int maxSide) => Task.Run(() =>
    {
        try { return Render(pdf, maxSide); }
        catch (Exception ex) when (ex is not InvalidDataException)
        {
            throw new InvalidDataException("The PDF could not be read (it may be damaged or password protected).", ex);
        }
    });

    static byte[] Render(byte[] pdf, int maxSide)
    {
        // measure the page, then render it at the scale that gives the wanted size
        double width, height;
        using (var probe = DocLib.Instance.GetDocReader(pdf, new PageDimensions(1.0)))
        {
            if (probe.GetPageCount() < 1) throw new InvalidDataException("The PDF has no pages.");
            using var first = probe.GetPageReader(0);
            width = first.GetPageWidth(); height = first.GetPageHeight();
        }
        if (width < 1 || height < 1) throw new InvalidDataException("The PDF page has no size.");
        var scale = Math.Min(MaxEnlargement, maxSide / Math.Max(width, height));

        using var reader = DocLib.Instance.GetDocReader(pdf, new PageDimensions(scale));
        using var page = reader.GetPageReader(0);
        int w = page.GetPageWidth(), h = page.GetPageHeight();
        var raw = page.GetImage();

        // PDFium gives transparent pixels where nothing is drawn; a plan should be black on white
        using var drawn = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Unpremul));
        Marshal.Copy(raw, 0, drawn.GetPixels(), Math.Min(raw.Length, w * h * 4));
        using var sheet = new SKBitmap(w, h);
        using (var canvas = new SKCanvas(sheet))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawBitmap(drawn, 0, 0);
        }
        using var image = SKImage.FromBitmap(sheet);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }
}
