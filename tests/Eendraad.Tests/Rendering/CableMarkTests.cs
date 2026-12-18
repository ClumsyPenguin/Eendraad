using Xunit;

public class CableMarkTests
{
    static string Xml(string cable) => $"""
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-01-02T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.test">
          <RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                <Leiding Id="l1" GeleiderType="VOB" GeleiderDoorsnede="2,5" {cable}><Children><Contactdoos Id="c1"/></Children></Leiding></Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></Teller></Children></StartNode></RootNodes>
          <Installateur><Naam>Test BV</Naam></Installateur><Klant><Naam>Jan</Naam></Klant><Controleorganisme/><Gebruiker/>
        </Document>
        """;

    static byte[] Render(string cable)
    {
        var doc = DraadDocument.Parse(Xml(cable));
        var spec = PdfExport.BuildPages(DiagramReader.Read(doc), DocumentInfo.Read(doc), FloorPlanReader.Read(doc)).First(p => p.Schema != null);
        return PdfExport.RenderPng(spec, 1, 1, null, 3f);
    }

    [Theory]
    [InlineData("AantalGeleiders=\"3\"")]
    [InlineData("AantalGeleiders=\"5\" Plaatsing=\"InWand\"")]
    [InlineData("AantalGeleiders=\"2\" Plaatsing=\"OpWand\" InBuis=\"Ja\"")]
    [InlineData("AantalGeleiders=\"3\" Plaatsing=\"Ondergronds\"")]
    [InlineData("AantalGeleiders=\"3\" Plaatsing=\"Luchtleiding\"")]
    public void MarkedCablesDifferFromBareOnes(string cable)
    {
        var plain = Render("AantalGeleiders=\"\"");
        var marked = Render(cable);
        Assert.NotEqual(plain, marked);
        if (Environment.GetEnvironmentVariable("EENDRAAD_DUMP") is { Length: > 0 } dir)
            File.WriteAllBytes(Path.Combine(dir, "cable-" + Math.Abs(cable.GetHashCode()) + ".png"), marked);
    }
}
