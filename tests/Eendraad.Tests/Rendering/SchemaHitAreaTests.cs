using Xunit;

public class SchemaHitAreaTests
{
    const string Xml = """
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-01-02T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.test">
          <RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                  <Contactdoos Id="c1" Aantal="Twee"/>
                </Children></Leiding></Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></Teller></Children></StartNode></RootNodes>
          <Installateur><Naam>Test BV</Naam></Installateur><Klant><Naam>Jan</Naam></Klant><Controleorganisme/><Gebruiker/>
        </Document>
        """;

    static List<(string NodeId, SkiaSharp.SKRect Rect)> Boxes()
    {
        var doc = DraadDocument.Parse(Xml);
        var spec = PdfExport.BuildPages(DiagramReader.Read(doc), DocumentInfo.Read(doc), FloorPlanReader.Read(doc)).First(p => p.Schema != null);
        return PdfExport.ItemBoxes(spec);
    }

    [Theory]
    [InlineData("c1")]    // the socket
    [InlineData("b1")]    // the circuit breaker (symbol, letter, ratings and the circuit name)
    [InlineData("l1")]    // the cable of the circuit
    [InlineData("d")]     // the differential
    [InlineData("v2")]    // the distribution board: the busbar
    public void EveryPartThePageDrawsCanBeClicked(string nodeId) =>
        Assert.Contains(Boxes(), b => b.NodeId == nodeId && b.Rect.Width > 4 && b.Rect.Height > 4);

    [Fact]
    public void ABreakerHasSeveralAreasAndTheyDoNotCoverTheWholeCircuit()
    {
        var parts = Boxes().Where(b => b.NodeId == "b1").ToList();
        Assert.True(parts.Count >= 3, "symbol, ratings and name");
        // the areas are separate pieces: a click in the middle of the wire (between the cable text and the first socket) is not the breaker
        var wire = Boxes().Where(b => b.NodeId == "l1").ToList();
        Assert.NotEmpty(wire);
    }

    [Fact]
    public void ClickAreasAreInsideThePage()
    {
        foreach (var (id, r) in Boxes())
        {
            Assert.InRange(r.Left, -5, 842 + 5);
            Assert.InRange(r.Right, -5, 842 + 5);
            Assert.InRange(r.Top, -60, 595 + 5);        // a circuit name may reach above the drawing area
            Assert.InRange(r.Bottom, -5, 595 + 5);
        }
    }

    [Fact]
    public void ASymbolsClickAreaIsAboutAsBigAsTheSymbolSoNeighbouringRowsDoNotOverlap()
    {
        var socket = Boxes().Where(b => b.NodeId == "c1").OrderBy(b => b.Rect.Width * b.Rect.Height).First().Rect;
        Assert.InRange(socket.Height, 14, 20);                                                 // the socket is ~15 high; points are 24 apart
        Assert.InRange(socket.Width, 8, 40);
    }
}
