using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using Eendraad.Core.Rendering.Plan;

namespace Eendraad.Browser;

/// <summary>Reads PDFs with pdf.js, which ships with the web page (see wwwroot/pdfjs and main.js).</summary>
[SupportedOSPlatform("browser")]
internal sealed partial class BrowserPdfRasterizer : IPdfRasterizer
{
    [JSImport("globalThis.eendraadPdfToPng")]
    private static partial Task<string> PdfToPng(byte[] pdf, int maxSide);

    public async Task<byte[]> RenderFirstPageAsync(byte[] pdf, int maxSide)
    {
        try { return Convert.FromBase64String(await PdfToPng(pdf, maxSide)); }
        catch (JSException ex) { throw new InvalidDataException("The PDF could not be read (it may be damaged or password protected): " + ex.Message, ex); }
    }
}
