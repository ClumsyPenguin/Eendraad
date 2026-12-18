using Eendraad.Core.Rendering.Schema;

namespace Eendraad.Tests.Model;

public class ReferenceLayoutTests
{
    // Mirrors a real installation: two boards fed by a cable, fixed letters, a solar stack, half-waterproof sockets.
    const string Xml = """
                       <Document><RootNodes><StartNode Id="s"><Children>
                       <Leiding Id="f1" GeleiderType="XVB" AantalGeleiders="3" GeleiderDoorsnede="10" Beschermingsgeleider="Nee"><Children>
                         <AutomatischeSchakelaar Id="d1" VerliesStroomsterkte="30" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40" Uitschakelcurve="C"><Children><Verdeelbord Id="v1"><Children>
                           <AutomatischeSchakelaar Id="b1" NaamKring="Zonnepanelen" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                             <Teller Id="t"><Children><DomoticaModule Id="inv" SymboolIngang="AC" SymboolUitgangen="DC"><Children><Zonnepaneel Id="pv"><Children><Nota Id="n" Tekst="x19"/></Children></Zonnepaneel></Children></DomoticaModule></Children></Teller>
                           </Children></AutomatischeSchakelaar>
                           <AutomatischeSchakelaar Id="b2" NaamKring="Stopcontacten" VasteLetter="C" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                             <Leiding Id="l2" GeleiderType="XVB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children><Contactdoos Id="c" HalfWaterdicht="Ja"/></Children></Leiding>
                           </Children></AutomatischeSchakelaar>
                         </Children></Verdeelbord></Children></AutomatischeSchakelaar>
                       </Children></Leiding>
                       <Leiding Id="f2" GeleiderType="XVB" AantalGeleiders="3" GeleiderDoorsnede="10" Beschermingsgeleider="Nee"><Children>
                         <AutomatischeSchakelaar Id="d2" VerliesStroomsterkte="30" NominaleStroomsterkte="32"><Children><Verdeelbord Id="v2"><Children>
                           <AutomatischeSchakelaar Id="b3" NaamKring="Laadpaal" NominaleStroomsterkte="32" Uitschakelcurve="C"><Children>
                             <Leiding Id="l3" GeleiderType="XVB" AantalGeleiders="5" GeleiderDoorsnede="6"><Children><Toestel Id="ev" Type="LaadpuntAuto"/></Children></Leiding>
                           </Children></AutomatischeSchakelaar>
                         </Children></Verdeelbord></Children></AutomatischeSchakelaar>
                       </Children></Leiding>
                       </Children></StartNode></RootNodes></Document>
                       """;

    static AreiDocument Doc() => AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(Xml)));

    [Fact]
    public void FixedLettersAreKeptAndOthersTakeTheFirstFreeLetter()
    {
        var d = Doc();
        var letters = d.Circuits.ToDictionary(c => c.Name, c => c.Letter);
        Assert.Equal("A", letters["Zonnepanelen"]);
        Assert.Equal("C", letters["Stopcontacten"]);     // fixed
        Assert.Equal("B", letters["Laadpaal"]);          // skips the reserved C, not "next in tree order"
        Assert.Equal(["A", "B", "C"], d.CircuitsByLetter().Select(c => c.Letter));
    }

    [Fact]
    public void FeederCableAndMeterAreDetectedPerBoard()
    {
        var d = Doc();
        Assert.Equal(2, d.Boards.Count);
        Assert.All(d.Boards, b => Assert.Equal("XVB 3x10", b.Feeder));
        Assert.All(d.Boards, b => Assert.False(b.MeterAbove));
        Assert.Equal("Type A - Δ30mA", d.Boards[0].DifferentialLine1);
        Assert.Equal("2P - C 40A", d.Boards[0].DifferentialLine2);
    }

    [Fact]
    public void SolarCircuitIsAVerticalStackWithUnnumberedPanels()
    {
        var solar = Doc().Circuits.Single(c => c.Name == "Zonnepanelen");
        Assert.True(solar.IsStack);
        Assert.Equal(["Teller", "DomoticaModule", "Zonnepaneel"], solar.Points.Select(p => p.Items[0].Node.Kind));
        Assert.Equal([1, 2, 0], solar.Points.Select(p => p.Number));
        Assert.Equal("x19", solar.Points[2].Label);
    }

    [Fact]
    public void HalfWaterproofSocketGetsAnH()
    {
        var sockets = Doc().Circuits.Single(c => c.Name == "Stopcontacten");
        Assert.Equal("h", sockets.Points[0].Label);
    }

    [Fact]
    public void TwoBoardsShareOnePageAndAllRenderWithoutErrors()
    {
        var d = Doc();
        var pages = SchemaLayout.PlanSchemaPages(d);
        Assert.Single(pages);
        Assert.Equal(2, pages[0].Blocks.Count);
        var path = Path.GetTempFileName() + ".pdf";
        PdfExport.Write(path, DiagramReader.Read(DraadDocument.Parse(Xml)), "t");
        Assert.True(new FileInfo(path).Length > 1000);
    }
}