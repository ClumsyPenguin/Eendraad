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

    static AreiDocument Installation(string content) => AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(
        $"<Document><RootNodes><StartNode Id=\"s\"><Children><Verdeelbord Id=\"v\"><Children>{content}</Children></Verdeelbord></Children></StartNode></RootNodes></Document>")));

    static string Circuit(string name) => $"<AutomatischeSchakelaar Id=\"{name}\" NaamKring=\"{name}\" NominaleStroomsterkte=\"16\"/>";

    static string Differential(string id, string attributes, string content) =>
        $"<AutomatischeSchakelaar Id=\"{id}\" {attributes}><Children><Verdeelbord Id=\"{id}v\"><Children>{content}</Children></Verdeelbord></Children></AutomatischeSchakelaar>";

    static string[] Under(AreiDocument a, string? differentialId) =>
        a.Boards.Single(b => b.Differential?.Id == differentialId).Circuits.Select(c => c.Name).ToArray();

    [Fact]
    public void CircuitAfterANestedDifferentialStaysOnTheOuterOne()
    {
        var a = Installation(Differential("d300", "VerliesStroomsterkte=\"300\"",
            Circuit("Oven") + Differential("d30", "VerliesStroomsterkte=\"30\"", Circuit("Badkamer")) + Circuit("Garage")));
        Assert.Equal(["Oven", "Garage"], Under(a, "d300"));
        Assert.Equal(["Badkamer"], Under(a, "d30"));
        Assert.Equal(["A", "B", "C"], new[] { "Oven", "Badkamer", "Garage" }.Select(n => a.Circuits.Single(c => c.Name == n).Letter));   // letters keep the order of the document
    }

    [Fact]
    public void CircuitBesideADifferentialIsUnprotectedAndFlagged()
    {
        var a = Installation(Circuit("Voor") + Differential("d30", "VerliesStroomsterkte=\"30\"", Circuit("Badkamer")) + Circuit("Na"));
        Assert.Equal(["Badkamer"], Under(a, "d30"));
        Assert.Equal(["Voor", "Na"], Under(a, null));
        Assert.Contains(AreiChecks.Run(a, null), f => f.Message.Contains("A, C") && f.NodeId == "Voor");
    }

    [Fact]
    public void CircuitAfterAFedSubboardStaysOnTheOuterDifferential()
    {
        var feeder = "<AutomatischeSchakelaar Id=\"f\" NominaleStroomsterkte=\"25\"><Children><Leiding Id=\"l\"><Children>"
                     + Differential("sub", "VerliesStroomsterkte=\"30\"", Circuit("Tuinhuis")) + "</Children></Leiding></Children></AutomatischeSchakelaar>";
        var a = Installation(Differential("main", "VerliesStroomsterkte=\"300\"", feeder + Circuit("Keuken")));
        Assert.Equal(["Keuken"], Under(a, "main"));
        Assert.Equal(["Tuinhuis"], Under(a, "sub"));
    }

    [Fact]
    public void DifferentialWithoutSensitivityIsStillADifferentialAndFlagged()
    {
        var a = Installation(Differential("d", "VerliesstroomschakelaarType=\"Type A\"", Circuit("Keuken")));
        Assert.Equal(["Keuken"], Under(a, "d"));
        Assert.Equal("Type A", a.Boards[0].DifferentialLine1);
        Assert.Contains(AreiChecks.Run(a, null), f => f.NodeId == "d" && f.Message.Contains("sensitivity"));
        // a named circuit breaker that merely carries the type attribute stays a circuit
        var plain = Installation("<AutomatischeSchakelaar Id=\"k\" NaamKring=\"Kring\" VerliesstroomschakelaarType=\"Type A\"/>");
        Assert.Equal(["Kring"], Under(plain, null));
    }

    [Fact]
    public void SubboardFedByANamedCircuitIsDrawnOnABusbarOfItsOwn()
    {
        var a = Installation(Differential("main", "VerliesStroomsterkte=\"300\"",
            "<AutomatischeSchakelaar Id=\"f\" NaamKring=\"Bord garage\" NominaleStroomsterkte=\"32\"><Children><Leiding Id=\"l\"><Children><Verdeelbord Id=\"sub\"><Children>"
            + Circuit("Poort") + Differential("d30", "VerliesStroomsterkte=\"30\"", Circuit("Werkbank"))
            + "</Children></Verdeelbord></Children></Leiding></Children></AutomatischeSchakelaar>" + Circuit("Keuken")));
        Assert.Equal(["Bord garage", "Keuken"], Under(a, "main"));
        Assert.Equal(["Werkbank"], Under(a, "d30"));
        var sub = a.Boards.Single(b => b.BoardNode?.Id == "sub");
        Assert.Equal(["Poort"], sub.Circuits.Select(c => c.Name));
        Assert.Equal("main", sub.ProtectedBy!.Id);                                    // no differential of its own, but not unprotected
        Assert.Equal("A", sub.FedByLetter);
        Assert.DoesNotContain(AreiChecks.Run(a, null), f => f.Message.Contains("no differential"));
        // on the feeding circuit the subboard is one symbol; its circuits are not strung behind it
        Assert.Equal(["Verdeelbord"], a.Circuits.Single(c => c.Name == "Bord garage").Points.Single().Items.Select(i => i.Node.Kind));
        Assert.Equal(4, a.Circuits.Select(c => c.Letter).Distinct().Count());
    }

    [Fact]
    public void EverythingBehindASwitchAndEveryCableIsDrawn()
    {
        var a = Installation(Differential("d", "VerliesStroomsterkte=\"30\"",
            "<AutomatischeSchakelaar Id=\"k\" NaamKring=\"Licht\"><Children>"
            + "<Leiding Id=\"l1\"><Children><Schakelaar Id=\"s1\"><Children><Lichtpunt Id=\"p1\"/><Lichtpunt Id=\"p2\"/></Children></Schakelaar></Children></Leiding>"
            + "<Leiding Id=\"l2\"><Children><Contactdoos Id=\"c1\"/></Children></Leiding></Children></AutomatischeSchakelaar>"));
        var points = a.Circuits.Single().Points;
        Assert.Equal(["s1", "p1", "p2"], points[0].Items.Select(i => i.Node.Id));     // both lights, not only the first
        Assert.Equal("c1", points[1].Items.Single().Node.Id);                         // the second cable too
        Assert.Equal(2, a.Refs["c1"].Point);
    }

    [Fact]
    public void CombinedDifferentialAndBreakerIsACircuit()
    {
        var a = Installation("<AutomatischeSchakelaar Id=\"r\" NaamKring=\"Badkamer\" VerliesStroomsterkte=\"30\"><Children><Leiding Id=\"l\"><Children><Contactdoos Id=\"c\"/></Children></Leiding></Children></AutomatischeSchakelaar>");
        Assert.Equal(["Badkamer"], Under(a, "r"));
        Assert.Single(a.Circuits.Single().Points);
        // but a named differential above other circuits is not a circuit itself
        Assert.Equal(["Oven"], Installation(Differential("h", "NaamKring=\"Hoofd\" VerliesStroomsterkte=\"300\"", Circuit("Oven"))).Circuits.Select(c => c.Name));
    }

    [Fact]
    public void LettersContinueAfterZ()
    {
        Assert.Equal("Z", AreiBuilder.LetterFor(25));
        Assert.Equal("AA", AreiBuilder.LetterFor(26));
        Assert.Equal("AB", AreiBuilder.LetterFor(27));
    }
}
