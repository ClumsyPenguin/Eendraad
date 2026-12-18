namespace Eendraad.Tests.Model;

public class AreiModelTests
{
    const string Xml = """
                       <Document><RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
                       <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
                         <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                           <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                             <Contactdoos Id="c1" Aantal="Twee"><Satellites><Nota Id="n1" Tekst="Hal"/></Satellites></Contactdoos>
                             <Schakelaar Id="s1"><Children><Lichtpunt Id="p1"><Satellites><Nota Id="n2" Tekst="Keuken"/></Satellites></Lichtpunt></Children></Schakelaar>
                           </Children></Leiding></Children></AutomatischeSchakelaar>
                         <AutomatischeSchakelaar Id="b2" NaamKring="Oven" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
                           <Leiding Id="l2" GeleiderType="XVB" AantalGeleiders="3" GeleiderDoorsnede="6"><Children><Toestel Id="o"/></Children></Leiding>
                         </Children></AutomatischeSchakelaar>
                       </Children></Verdeelbord></Children></AutomatischeSchakelaar>
                       </Children></Verdeelbord></Children></Teller></Children></StartNode></RootNodes></Document>
                       """;

    [Fact]
    public void BuildsBoardsCircuitsAndPoints()
    {
        var a = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(Xml)));
        var board = Assert.Single(a.Boards);
        Assert.Equal("Type A  Δ300mA".Replace("  ", " - ").Replace("Type A - ", "Type A - ") , "Type A - Δ300mA");
        Assert.StartsWith("Type A - Δ300mA", board.DifferentialText);
        Assert.Equal(["A", "B"], board.Circuits.Select(c => c.Letter));
        var c1 = board.Circuits[0];
        Assert.Equal("2P - C 20A", c1.BreakerText);
        Assert.Equal("VOB 3G2,5", c1.CableText);
        Assert.Equal(2, c1.Points.Count);
        Assert.Equal(2, c1.Points[1].Items.Count);          // switch + light chained on one point
        Assert.Equal("Keuken", c1.Points[1].Label);
        Assert.Equal(new AreiRef("A", 1, "Hal"), a.Refs["c1"]);
        Assert.Equal("XVB 3G6", board.Circuits[1].CableText);
    }

    [Fact]
    public void LettersContinueAfterZ()
    {
        Assert.Equal("Z", AreiBuilder.LetterFor(25));
        Assert.Equal("AA", AreiBuilder.LetterFor(26));
        Assert.Equal("AB", AreiBuilder.LetterFor(27));
    }
}
