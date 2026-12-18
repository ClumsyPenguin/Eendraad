using Xunit;

public class PlanFirstTests
{
    static (DraadDocument Doc, DraadEditor Editor) Blank()
    {
        var doc = DraadDocument.CreateNew();
        return (doc, new DraadEditor(doc));
    }

    static PlanPage Page(DraadDocument d) => FloorPlanReader.Read(d).Pages[0];
    static AreiDocument Arei(DraadDocument d) => AreiBuilder.Build(DiagramReader.Read(d), DocumentInfo.Read(d).Poles);

    [Fact]
    public void TheFirstCircuitOfABlankDocumentGetsABoardAndADifferential()
    {
        var (doc, editor) = Blank();
        editor.AddCircuit("Stopcontacten", 20);

        var arei = Arei(doc);
        var board = Assert.Single(arei.Boards);
        Assert.NotNull(board.Differential);                                                   // so the page has the differential and the checks are quiet
        Assert.Equal("30", board.Differential!.Attributes["VerliesStroomsterkte"]);
        var circuit = Assert.Single(board.Circuits);
        Assert.Equal(("A", "Stopcontacten"), (circuit.Letter, circuit.Name));
        Assert.Equal("2P - C 20A", circuit.BreakerText);
        Assert.DoesNotContain(AreiChecks.Run(arei, DocumentInfo.Read(doc)), f => f.Message.Contains("no differential"));
    }

    [Fact]
    public void FurtherCircuitsShareTheBoardAndGetTheNextLetters()
    {
        var (doc, editor) = Blank();
        editor.AddCircuit("Stopcontacten", 20);
        editor.AddCircuit("Verlichting", 16);
        editor.AddCircuit("Fornuis", 32);

        var board = Assert.Single(Arei(doc).Boards);
        Assert.Equal(["A", "B", "C"], board.Circuits.Select(c => c.Letter).Order());
        Assert.Equal(1, doc.Root.Descendants("Verdeelbord").Count(b => b.Element("Children")?.Elements("AutomatischeSchakelaar").Any(a => a.Attribute("NaamKring") != null) == true));
    }

    [Fact]
    public void ACircuitAddedToAnExistingInstallationGoesOnItsBoard()
    {
        var doc = DraadDocument.Parse(SchemaHitAreaTestsXml);
        var editor = new DraadEditor(doc);
        editor.AddCircuit("Nieuw", 16);
        var board = Assert.Single(Arei(doc).Boards);
        Assert.Equal(2, board.Circuits.Count);
        Assert.Single(doc.Root.Descendants("AutomatischeSchakelaar").Where(a => a.Attribute("VerliesStroomsterkte") != null));    // no second differential
    }

    const string SchemaHitAreaTestsXml = """
        <?xml version="1.0"?>
        <Document Version="1.5.88.0" Papierformaat="A4" Datum="2026-01-02T10:00:00" PrintDatum="true" PrintVersie="Automatisch" VersieAutomatisch="V.test">
          <RootNodes><StartNode Id="s"><Children><Teller Id="t"><Children><Verdeelbord Id="v"><Children>
            <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" VerliesstroomschakelaarType="Type A" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v2"><Children>
              <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
                <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children><Contactdoos Id="c1" Aantal="Twee"/></Children></Leiding>
              </Children></AutomatischeSchakelaar>
            </Children></Verdeelbord></Children></AutomatischeSchakelaar>
          </Children></Verdeelbord></Children></Teller></Children></StartNode></RootNodes>
          <Installateur/><Klant/><Controleorganisme/><Gebruiker/>
          <Grondplan><Pages><GrondplanPage Id="p"><Muren/><GrondplanElementen/><GrondplanNodes/></GrondplanPage></Pages><Breedte>8000</Breedte><Hoogte>6000</Hoogte></Grondplan>
        </Document>
        """;

    [Theory]
    [InlineData(10, "1,5")] [InlineData(16, "1,5")] [InlineData(20, "2,5")] [InlineData(25, "4")] [InlineData(32, "6")] [InlineData(40, "10")] [InlineData(63, "16")] [InlineData(100, "16")]
    public void TheCableSizeFollowsTheBreaker(int amps, string expected) => Assert.Equal(expected, AreiChecks.MinimumSectionFor(amps));

    [Fact]
    public void PlacingASymbolCreatesItsPointCableAndPlanNodeAsOneUndoStep()
    {
        var (doc, editor) = Blank();
        var breaker = editor.AddCircuit("Stopcontacten", 20);
        var changes = 0; editor.Changed += () => changes++;

        var id = editor.PlaceNewSymbol(Page(doc), breaker, "Contactdoos", new Dictionary<string, string> { ["Aantal"] = "Twee" }, new Pt(1500, 2000));

        Assert.Equal(1, changes);                                                              // one announcement for the whole thing
        var circuit = Arei(doc).Boards[0].Circuits[0];
        Assert.Equal("VOB 3G2,5", circuit.CableText);                                          // a cable was created, sized for 20 A
        var point = Assert.Single(circuit.Points);
        Assert.Equal("Contactdoos", point.Items[0].Node.Kind);
        Assert.Equal("Twee", point.Items[0].Node.Attributes["Aantal"]);
        var onPlan = Assert.Single(Page(doc).Nodes);
        Assert.Equal((id, new Pt(1500, 2000)), (onPlan.NodeId, onPlan.Position));

        editor.Undo();                                                                         // symbol, cable and plan position all go in one step
        Assert.Empty(Page(doc).Nodes);
        Assert.Empty(Arei(doc).Boards[0].Circuits[0].Points);
        Assert.Equal("", Arei(doc).Boards[0].Circuits[0].CableText);
        editor.Redo();
        Assert.Single(Page(doc).Nodes);
        Assert.Equal("VOB 3G2,5", Arei(doc).Boards[0].Circuits[0].CableText);
    }

    [Fact]
    public void SeveralSymbolsOnOneCircuitShareTheCableAndGetNumberedPoints()
    {
        var (doc, editor) = Blank();
        var breaker = editor.AddCircuit("Verlichting", 16);
        editor.PlaceNewSymbol(Page(doc), breaker, "Lichtpunt", null, new Pt(1000, 1000));
        editor.PlaceNewSymbol(Page(doc), breaker, "Schakelaar", null, new Pt(2000, 1000));

        var circuit = Arei(doc).Boards[0].Circuits[0];
        Assert.Equal("VOB 3G1,5", circuit.CableText);
        Assert.Equal(2, circuit.Points.Count);
        Assert.Equal(1, doc.Root.Descendants("Leiding").Count());                              // one cable, not one per symbol
        Assert.Equal(2, Page(doc).Nodes.Count);
        // the plan labels each symbol with its circuit and point, like a printed plan
        Assert.All(Page(doc).Nodes, n => Assert.True(Arei(doc).Refs.ContainsKey(n.NodeId)));
        Assert.Equal(["A1", "A2"], Page(doc).Nodes.Select(n => $"{Arei(doc).Refs[n.NodeId].Letter}{Arei(doc).Refs[n.NodeId].Point}").Order());
    }

    [Fact]
    public void BatchesNestAndAFailingStepStillLeavesWhatWasDoneUndoable()
    {
        var (doc, editor) = Blank();
        editor.Batch(() => { editor.AddCircuit("A", 16); editor.Batch(() => editor.AddCircuit("B", 16)); });
        Assert.Equal(2, Arei(doc).Boards[0].Circuits.Count);
        editor.Undo();                                                                         // the whole outer batch, board included
        Assert.Empty(Arei(doc).Boards);

        Assert.Throws<KeyNotFoundException>(() => editor.PlaceNewSymbol(Page(doc), "missing", "Contactdoos", null, new Pt(0, 0)));
    }

    [Fact]
    public void ALightPlacedAfterItsSwitchSharesThePointAndTheChainGrows()
    {
        var (doc, editor) = Blank();
        var breaker = editor.AddCircuit("Verlichting", 16);
        var sw = editor.PlaceNewSymbol(Page(doc), breaker, "Schakelaar", null, new Pt(1000, 1000));

        var light = editor.PlaceNewSymbolAfter(Page(doc), sw, "Lichtpunt", null, new Pt(2000, 1000));
        var second = editor.PlaceNewSymbolAfter(Page(doc), sw, "Lichtpunt", null, new Pt(3000, 1000));     // after the switch's chain: it goes to the end

        var circuit = Arei(doc).Boards[0].Circuits[0];
        var point = Assert.Single(circuit.Points);                                             // one point: the switch with what it switches
        Assert.Equal(["Schakelaar", "Lichtpunt", "Lichtpunt"], point.Items.Select(i => i.Node.Kind));
        Assert.Equal([sw, light, second], point.Items.Select(i => i.Node.Id));
        Assert.Equal(3, Page(doc).Nodes.Count);
        Assert.Equal(1, doc.Root.Descendants("Leiding").Count());
    }

    [Fact]
    public void ChainingIsOneUndoStepAndIgnoresNotesOnTheSymbol()
    {
        var (doc, editor) = Blank();
        var breaker = editor.AddCircuit("Verlichting", 16);
        var sw = editor.PlaceNewSymbol(Page(doc), breaker, "Schakelaar", null, new Pt(1000, 1000));
        editor.AddChild(sw, "Nota", new Dictionary<string, string> { ["Tekst"] = "gang" });       // a label on the switch is not part of the chain

        var light = editor.PlaceNewSymbolAfter(Page(doc), sw, "Lichtpunt", null, new Pt(2000, 1000));
        Assert.Equal("Schakelaar", doc.Root.Descendants("Lichtpunt").Single().Parent!.Parent!.Name.LocalName);   // the light hangs on the switch, not on the note

        editor.Undo();
        Assert.Empty(doc.Root.Descendants("Lichtpunt"));
        Assert.Single(Page(doc).Nodes);
        Assert.Single(doc.Root.Descendants("Nota"));
        Assert.Throws<KeyNotFoundException>(() => editor.PlaceNewSymbolAfter(Page(doc), "missing", "Lichtpunt", null, new Pt(0, 0)));
    }

    [Fact]
    public void TheCircuitOfAnyNodeIsItsBreaker()
    {
        var (doc, editor) = Blank();
        var a = editor.AddCircuit("A-kring", 16);
        var b = editor.AddCircuit("B-kring", 20);
        var onA = editor.AddNodeToCircuit(a, "Lichtpunt");
        var onB = editor.AddNodeToCircuit(b, "Contactdoos");
        Assert.Equal(a, editor.CircuitOf(onA));
        Assert.Equal(b, editor.CircuitOf(onB));
        Assert.Equal(a, editor.CircuitOf(a));
        Assert.Null(editor.CircuitOf("missing"));
    }
}
