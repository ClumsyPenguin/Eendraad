using Eendraad.Core.Rendering.Plan;
using Eendraad.Pdf;
using SkiaSharp;
using Xunit;

/// <summary>One class, because they share the static renderer of the host.</summary>
public class PdfImportTests
{
    const string Xml = """
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-01-02T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.test">
          <RootNodes><StartNode Id="s"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children><Contactdoos Id="c1"/></Children></Leiding>
              </Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></StartNode></RootNodes>
          <Installateur/><Klant><Naam>Jan</Naam></Klant><Controleorganisme/><Gebruiker/>
        </Document>
        """;

    static byte[] RealPdf()
    {
        var doc = DraadDocument.Parse(Xml);
        var path = Path.Combine(Path.GetTempPath(), $"real-{Guid.NewGuid():N}.pdf");
        PdfExport.Write(path, DiagramReader.Read(doc), "test", DocumentInfo.Read(doc), FloorPlanReader.Read(doc), false);
        var bytes = File.ReadAllBytes(path);
        File.Delete(path);
        return bytes;
    }

    [Fact]
    public void PdfsAreRecognisedByTheirFirstBytes()
    {
        Assert.True(PdfImport.IsPdf(RealPdf()));
        Assert.True(PdfImport.IsPdf("%PDF-1.7 rest"u8.ToArray()));
        Assert.False(PdfImport.IsPdf([]));
        Assert.False(PdfImport.IsPdf([0x89, 0x50, 0x4E, 0x47, 0x0D]));            // a PNG
        Assert.False(PdfImport.IsPdf("PDF"u8.ToArray()));
    }

    [Fact]
    public async Task AHostWithoutARendererSaysSoInsteadOfFailingObscurely()
    {
        var before = PdfImport.Rasterizer;
        PdfImport.Rasterizer = null;
        try { await Assert.ThrowsAsync<NotSupportedException>(() => PdfImport.ToImageAsync(RealPdf())); }
        finally { PdfImport.Rasterizer = before; }
    }

    [Fact]
    public async Task PdfiumRendersTheFirstPageAsABlackOnWhitePictureOfTheRequestedSize()
    {
        var png = await new PdfiumRasterizer().RenderFirstPageAsync(RealPdf(), 1200);

        using var bitmap = SKBitmap.Decode(png);
        Assert.InRange(Math.Max(bitmap.Width, bitmap.Height), 1198, 1202);               // the longer side is what was asked for
        Assert.Equal(842.0 / 595.0, (double)bitmap.Width / bitmap.Height, 2);             // the page proportions (A4 landscape)
        Assert.Equal(SKColors.White, bitmap.GetPixel(2, bitmap.Height / 2).WithAlpha(255));   // paper is white, not transparent
        var dark = 0;
        for (var y = 0; y < bitmap.Height; y += 2)
            for (var x = 0; x < bitmap.Width; x += 2)
                if (bitmap.GetPixel(x, y) is { Red: < 100, Green: < 100, Blue: < 100 }) dark++;
        Assert.True(dark > 200, $"the page has drawing on it ({dark} dark samples)");
        Assert.Equal(255, bitmap.GetPixel(2, 2).Alpha);
    }

    [Fact]
    public async Task TheRenderedPageCanBecomeABackground()
    {
        var png = await new PdfiumRasterizer().RenderFirstPageAsync(RealPdf(), 2400);
        var doc = DraadDocument.CreateNew();
        var editor = new DraadEditor(doc);
        editor.AddPlanPage();
        editor.AddBackgroundImage(FloorPlanReader.Read(doc).Pages[0], png);
        var bg = FloorPlanReader.Read(doc).Pages[0].Elements[0];
        Assert.True(bg.IsBackground);
        Assert.Equal(10000, Math.Max(bg.Width, bg.Height), 1);
    }

    [Fact]
    public async Task DamagedOrEmptyInputGivesAClearError()
    {
        var rasterizer = new PdfiumRasterizer();
        await Assert.ThrowsAsync<InvalidDataException>(() => rasterizer.RenderFirstPageAsync("%PDF-1.4 this is not really a pdf"u8.ToArray(), 1000));
        await Assert.ThrowsAsync<InvalidDataException>(() => rasterizer.RenderFirstPageAsync([], 1000));
    }
}
