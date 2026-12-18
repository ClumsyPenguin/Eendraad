namespace Eendraad.Core.Rendering.Plan;

/// <summary>Turns the first page of a PDF into a picture. Each host provides its own (PDFium on a desktop, pdf.js in a browser).</summary>
public interface IPdfRasterizer
{
    /// <summary>Renders page 1 as a PNG whose longer side is about <paramref name="maxSide"/> pixels.</summary>
    Task<byte[]> RenderFirstPageAsync(byte[] pdf, int maxSide);
}

/// <summary>Importing a PDF (an architect's plan, for instance) as a picture.</summary>
public static class PdfImport
{
    /// <summary>The renderer of this host; null where PDFs cannot be read.</summary>
    public static IPdfRasterizer? Rasterizer { get; set; }

    /// <summary>True when the bytes start like a PDF file ("%PDF").</summary>
    public static bool IsPdf(byte[] bytes) =>
        bytes.Length > 4 && bytes[0] == (byte)'%' && bytes[1] == (byte)'P' && bytes[2] == (byte)'D' && bytes[3] == (byte)'F';

    /// <exception cref="NotSupportedException">This host has no PDF renderer.</exception>
    public static Task<byte[]> ToImageAsync(byte[] pdf, int maxSide = PlanImages.MaxSide) =>
        (Rasterizer ?? throw new NotSupportedException("PDF import is not available in this version.")).RenderFirstPageAsync(pdf, maxSide);
}
