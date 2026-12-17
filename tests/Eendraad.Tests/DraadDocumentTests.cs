using Eendraad.Core;
using Xunit;

public class DraadDocumentTests
{
    const string Sample = """
        <?xml version="1.0"?>
        <Document Version="1.0.0.0"><RootNodes><StartNode Id="1"><Children>
        <AutomatischeSchakelaar Id="2" NaamKring="K1" Foo="bar"/><Leiding Id="3"/>
        </Children></StartNode></RootNodes><Grondplan><GrondplanPage/></Grondplan></Document>
        """;

    [Fact]
    public void CountsNodes()
    {
        var d = DraadDocument.Parse(Sample);
        Assert.Equal("1.0.0.0", d.Version);
        Assert.Equal(1, d.DiagramNodeCounts()["Leiding"]);
        Assert.Equal(1, d.FloorPlanPageCount);
    }

    [Fact]
    public void RoundTripKeepsUnknownAttributes()
    {
        var d = DraadDocument.Parse(Sample);
        var path = Path.GetTempFileName();
        d.Save(path);
        Assert.Contains("Foo=\"bar\"", File.ReadAllText(path));
    }
}

public class DiagramTests
{
    const string Xml = """
        <Document><RootNodes><StartNode Id="1"><Children>
        <Leiding Id="2" GeleiderType="XVB" AantalGeleiders="3" GeleiderDoorsnede="10"><Children>
        <AutomatischeSchakelaar Id="3" NaamKring="K1" NominaleStroomsterkte="16"/>
        <AutomatischeSchakelaar Id="4" NaamKring="K2" NominaleStroomsterkte="20"/>
        </Children></Leiding></Children></StartNode></RootNodes></Document>
        """;

    [Fact]
    public void ReadsTreeAndLabels()
    {
        var roots = DiagramReader.Read(DraadDocument.Parse(Xml));
        var leiding = roots[0].Children[0];
        Assert.Equal("XVB 3G10", leiding.Label);
        Assert.Equal("K1 16A", leiding.Children[0].Label);
    }

    [Fact]
    public void LayoutStacksSiblingsAndCentersParent()
    {
        var placed = DiagramLayout.Layout(DiagramReader.Read(DraadDocument.Parse(Xml)));
        Assert.Equal(4, placed.Count);
        var kids = placed.Where(p => p.Node.Kind == "AutomatischeSchakelaar").ToList();
        Assert.True(kids[1].Y > kids[0].Y);
        var parent = placed.Single(p => p.Node.Kind == "Leiding");
        Assert.Equal((kids[0].Y + kids[1].Y) / 2, parent.Y, 6);
        Assert.Equal(parent.X + DiagramLayout.NodeW + DiagramLayout.GapX, kids[0].X, 6);
    }

    [Fact]
    public void SvgContainsLabels()
    {
        var svg = SvgExport.Render(DiagramLayout.Layout(DiagramReader.Read(DraadDocument.Parse(Xml))));
        Assert.Contains("K1 16A", svg);
    }
}

public class FloorPlanTests
{
    const string Xml = """
        <Document><RootNodes><StartNode Id="n1"><Children><Contactdoos Id="n2"/></Children></StartNode></RootNodes>
        <Grondplan><Pages><GrondplanPage Id="p1"><Muren/><GrondplanElementen>
        <Muur><P1 X="0" Y="0"/><P2 X="1000" Y="0"/></Muur>
        <Deur Type="RechtsDraaiend" Gespiegeld="Nee" Breedte="140"><P1 X="100" Y="0"/><P2 X="900" Y="0"/></Deur>
        </GrondplanElementen><GrondplanNodes><GrondplanNode><NodeId>n2</NodeId><Position X="500" Y="300"/><Rotation>1.5</Rotation></GrondplanNode></GrondplanNodes>
        </GrondplanPage></Pages><Breedte>2000</Breedte><Hoogte>1500</Hoogte></Grondplan></Document>
        """;

    [Fact]
    public void ReadsPlan()
    {
        var plan = FloorPlanReader.Read(DraadDocument.Parse(Xml));
        Assert.Equal(2000, plan.Width);
        var page = plan.Pages.Single();
        Assert.Equal(2, page.Elements.Count);
        Assert.Equal(PlanElementKind.Door, page.Elements[1].Kind);
        Assert.Equal("Contactdoos", page.Nodes[0].Kind);
        Assert.Contains("<svg", FloorPlanSvg.Render(plan, 0));
    }
}

public class EditorTests
{
    const string Xml = """<Document><RootNodes><StartNode Id="s"><Children><Leiding Id="a"/><Leiding Id="b"/></Children></StartNode></RootNodes></Document>""";

    static (DraadEditor, DraadDocument) Make() { var d = DraadDocument.Parse(Xml); return (new DraadEditor(d), d); }

    [Fact]
    public void SetAttributeUndoRedo()
    {
        var (ed, d) = Make();
        ed.SetAttribute("a", "GeleiderType", "XVB");
        Assert.Equal("XVB", ed.Find("a")!.Attribute("GeleiderType")!.Value);
        ed.Undo();
        Assert.Null(ed.Find("a")!.Attribute("GeleiderType"));
        ed.Redo();
        Assert.Equal("XVB", ed.Find("a")!.Attribute("GeleiderType")!.Value);
    }

    [Fact]
    public void AddChildCreatesContainerAndUndoRemovesIt()
    {
        var (ed, d) = Make();
        var id = ed.AddChild("a", "Contactdoos");
        Assert.NotNull(ed.Find("a")!.Element("Children"));
        ed.Undo();
        Assert.Null(ed.Find("a")!.Element("Children"));
        Assert.Null(ed.Find(id));
    }

    [Fact]
    public void DeleteKeepsOrderOnUndo()
    {
        var (ed, d) = Make();
        ed.Delete("a");
        Assert.Null(ed.Find("a"));
        ed.Undo();
        var ids = d.Root.Descendants("Leiding").Select(e => e.Attribute("Id")!.Value).ToArray();
        Assert.Equal(new[] { "a", "b" }, ids);
        Assert.Throws<InvalidOperationException>(() => ed.Delete("s"));
    }
}

public class ReportTests
{
    const string Xml = """
        <Document><RootNodes><StartNode Id="s"><Children>
        <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
        <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
        <Contactdoos Id="c1"/><Contactdoos Id="c2"/></Children></Leiding></Children></AutomatischeSchakelaar>
        </Children></StartNode></RootNodes></Document>
        """;

    [Fact]
    public void CircuitSummary()
    {
        var roots = DiagramReader.Read(DraadDocument.Parse(Xml));
        var c = Reports.Circuits(roots).Single();
        Assert.Equal("Stopcontacten", c.Name);
        Assert.Equal("16A C", c.Breaker);
        Assert.Equal("VOB 3G2,5", c.Cable);
        Assert.Equal("2x Stopcontact", c.Points);
        Assert.Equal(2, Reports.Parts(roots).Single(p => p.Kind == "Contactdoos").Count);
    }

    [Fact]
    public void XlsxAndPdfAreWritten()
    {
        var roots = DiagramReader.Read(DraadDocument.Parse(Xml));
        var x = Path.GetTempFileName() + ".xlsx"; var p = Path.GetTempFileName() + ".pdf";
        Reports.WriteXlsx(x, roots); PdfExport.Write(p, roots, "t");
        Assert.True(new FileInfo(x).Length > 1000);
        Assert.StartsWith("%PDF", File.ReadAllText(p)[..5]);
    }
}

public class PlanEditTests
{
    [Fact]
    public void MovePlanNodeUndo()
    {
        var d = DraadDocument.Parse("""<Document><RootNodes/><Grondplan><Pages><GrondplanPage><GrondplanNodes><GrondplanNode><NodeId>n</NodeId><Position X="1" Y="2"/><Rotation>0</Rotation></GrondplanNode></GrondplanNodes></GrondplanPage></Pages></Grondplan></Document>""");
        var ed = new DraadEditor(d);
        ed.MovePlanNode("n", 100.5, 200);
        var pos = FloorPlanReader.Read(d).Pages[0].Nodes[0].Position;
        Assert.Equal(new Pt(100.5, 200), pos);
        ed.Undo();
        Assert.Equal(new Pt(1, 2), FloorPlanReader.Read(d).Pages[0].Nodes[0].Position);
    }
}

public class PlanDrawTests
{
    const string Xml = """<Document><RootNodes><StartNode Id="s"><Children><Contactdoos Id="c"/></Children></StartNode></RootNodes><Grondplan><Pages><GrondplanPage Id="p"><Muren/><GrondplanElementen/><GrondplanNodes/></GrondplanPage></Pages><Breedte>5000</Breedte><Hoogte>5000</Hoogte></Grondplan></Document>""";

    [Fact]
    public void DrawPlaceRotateDeleteUndo()
    {
        var d = DraadDocument.Parse(Xml);
        var ed = new DraadEditor(d);
        FloorPlanReader.Read(d); // sanity
        var page = FloorPlanReader.Read(d).Pages[0];
        ed.AddPlanElement(page, PlanElementKind.Wall, new Pt(0, 0), new Pt(1000, 0));
        ed.AddPlanElement(page, PlanElementKind.Door, new Pt(100, 0), new Pt(900, 0));
        ed.PlaceNodeOnPlan(page, "c", 500, 400);

        var plan = FloorPlanReader.Read(d).Pages[0];
        Assert.Equal(2, plan.Elements.Count);
        Assert.Equal("Contactdoos", plan.Nodes.Single().Kind);

        ed.RotatePlanNode(plan.Nodes[0], Math.PI / 2);
        Assert.Equal(Math.PI / 2, FloorPlanReader.Read(d).Pages[0].Nodes[0].RotationRad, 4);
        ed.Undo();
        Assert.Equal(0, FloorPlanReader.Read(d).Pages[0].Nodes[0].RotationRad, 4);

        ed.DeletePlanElement(plan.Elements[0]);
        Assert.Single(FloorPlanReader.Read(d).Pages[0].Elements);
        ed.Undo();
        Assert.Equal(2, FloorPlanReader.Read(d).Pages[0].Elements.Count);
        Assert.Throws<KeyNotFoundException>(() => ed.PlaceNodeOnPlan(page, "nope", 0, 0));
    }
}

public class DocumentInfoTests
{
    const string Xml = """<Document Papierformaat="A3" PrintDatum="true" Datum="2025-02-20T10:48:20" PrintVersie="Automatisch" VersieAutomatisch="V.1" LijstKringenSorteerMethode="Alfabetisch"><RootNodes/><Klant><Naam>Jan</Naam><Adres><Straat>Dorp</Straat><Nummer>1</Nummer><Postcode>9000</Postcode><Gemeente>Gent</Gemeente></Adres></Klant><Gebruiker Naam="Bob"/></Document>""";

    [Fact]
    public void ReadsInfo()
    {
        var i = DocumentInfo.Read(DraadDocument.Parse(Xml));
        Assert.Equal("A3", i.Paper); Assert.True(i.SortAlphabetically);
        Assert.Equal("Jan", i.Client); Assert.Equal("Dorp 1, 9000 Gent", i.ClientAddress);
        Assert.Equal("Bob", i.User); Assert.Equal("V.1", i.Version); Assert.Equal("2025-02-20", i.Date);
    }

    [Fact]
    public void SetFieldCreatesAndUndoes()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetField("Installateur/Adres/Straat", "Laan");
        Assert.Equal("Laan", DocumentInfo.Get(d, "Installateur/Adres/Straat"));
        ed.Undo();
        Assert.Null(d.Root.Element("Installateur"));
        ed.SetField("Klant/Naam", "Piet"); ed.Undo();
        Assert.Equal("Jan", DocumentInfo.Get(d, "Klant/Naam"));
        ed.SetField("Gebruiker/@Naam", "Zed"); Assert.Equal("Zed", DocumentInfo.Read(d).User);
        ed.Undo(); Assert.Equal("Bob", DocumentInfo.Read(d).User);
    }

    [Fact]
    public void NaturalSortAndPdfWithTitleBlock()
    {
        var d = DraadDocument.Parse("""<Document><RootNodes><StartNode Id="s"><Children><AutomatischeSchakelaar Id="a" NaamKring="K10"/><AutomatischeSchakelaar Id="b" NaamKring="K2"/></Children></StartNode></RootNodes></Document>""");
        var roots = DiagramReader.Read(d);
        Assert.Equal(["K2", "K10"], Reports.Circuits(roots, true).Select(c => c.Name));
        Assert.Equal(["K10", "K2"], Reports.Circuits(roots, false).Select(c => c.Name));
        var p = Path.GetTempFileName() + ".pdf";
        PdfExport.Write(p, roots, "t", DocumentInfo.Read(DraadDocument.Parse(Xml)));
        Assert.True(new FileInfo(p).Length > 500);
    }
}

public class NewDocTests
{
    [Fact]
    public void NewDocumentIsUsable()
    {
        var d = DraadDocument.CreateNew();
        var ed = new DraadEditor(d);
        var root = DiagramReader.Read(d).Single();
        var id = ed.AddChild(root.Id, "Verdeelbord");
        Assert.Equal(1, FloorPlanReader.Read(d).Pages.Count);
        ed.AddPlanPage();
        Assert.Equal(2, FloorPlanReader.Read(d).Pages.Count);
        ed.PlaceNodeOnPlan(FloorPlanReader.Read(d).Pages[1], id, 500, 500);
        ed.DeletePlanPage(FloorPlanReader.Read(d).Pages[1]);
        Assert.Equal(1, FloorPlanReader.Read(d).Pages.Count);
        Assert.Throws<InvalidOperationException>(() => ed.DeletePlanPage(FloorPlanReader.Read(d).Pages[0]));
        var path = Path.GetTempFileName() + ".draad";
        ed.Save(path);
        Assert.Equal(root.Id, DiagramReader.Read(DraadDocument.Load(path)).Single().Id);
        PdfExport.Write(Path.GetTempFileName() + ".pdf", DiagramReader.Read(d), "n", DocumentInfo.Read(d), FloorPlanReader.Read(d));
    }
}

public class DoorTypeTests
{
    [Fact]
    public void GatHasNoSwing()
    {
        var e = new PlanElement(PlanElementKind.Door, "Deur", new Pt(0, 0), new Pt(900, 0), 140, "Gat", false, null, 0, 0, 0);
        Assert.Null(FloorPlanSvg.DoorGeometry(e));
        var l = e with { DoorType = "LinksDraaiend" };
        var r = e with { DoorType = "RechtsDraaiend" };
        Assert.Equal(new Pt(900, 0), FloorPlanSvg.DoorGeometry(l)!.Value.Hinge);
        Assert.Equal(new Pt(0, 0), FloorPlanSvg.DoorGeometry(r)!.Value.Hinge);
        Assert.Equal(new Pt(0, 0), FloorPlanSvg.DoorGeometry(l with { Mirrored = true })!.Value.Hinge);
    }
}

public class FigureTests
{
    [Fact]
    public void AddMoveDeleteFigure()
    {
        var d = DraadDocument.CreateNew(); var ed = new DraadEditor(d);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
        ed.AddFigure(FloorPlanReader.Read(d).Pages[0], png, new Pt(1000, 1000), 900, 450);
        var f = FloorPlanReader.Read(d).Pages[0].Elements.Single();
        Assert.Equal(PlanElementKind.Figure, f.Kind);
        Assert.Equal(png, f.Image);
        ed.MoveFigure(f, 1500, 1200);
        Assert.Equal(new Pt(1500, 1200), FloorPlanReader.Read(d).Pages[0].Elements.Single().P1);
        ed.Undo();
        Assert.Equal(new Pt(1000, 1000), FloorPlanReader.Read(d).Pages[0].Elements.Single().P1);
        ed.SetPlanElementAttribute(f, "Hoek", "90");
        Assert.Equal(90, FloorPlanReader.Read(d).Pages[0].Elements.Single().AngleDeg);
        ed.DeletePlanElement(f);
        Assert.Empty(FloorPlanReader.Read(d).Pages[0].Elements);
    }
}

public class SymbolTests
{
    [Fact]
    public void EverySymbolParsesAndStaysInBox()
    {
        Assert.True(SymbolLibrary.Known.Count >= 40);
        foreach (var kind in SymbolLibrary.Known)
            foreach (var d in SymbolLibrary.Get(kind))
            {
                using var path = SkiaSharp.SKPath.ParseSvgPathData(d);
                Assert.True(path != null, $"{kind}: {d}");
                var b = path!.Bounds;
                Assert.True(b.Left >= -0.5 && b.Top >= -0.5 && b.Right <= 24.5 && b.Bottom <= 24.5, $"{kind} out of box: {b}");
            }
    }
}

public class FavoritesTests
{
    const string Xml = """<Document><RootNodes><StartNode Id="s"><Children><AutomatischeSchakelaar Id="a" NaamKring="K1"><Children><Leiding Id="l"><Children><Contactdoos Id="c"/></Children></Leiding></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>""";

    [Fact]
    public void CopyPasteGivesFreshIds()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        var xml = ed.CopySubtree("a");
        var newId = ed.PasteSubtree("s", xml);
        Assert.NotEqual("a", newId);
        var ids = d.DiagramNodes().Select(e => e.Attribute("Id")!.Value).ToList();
        Assert.Equal(7, ids.Count);                  // start + 3 original + 3 pasted
        Assert.Equal(7, ids.Distinct().Count());     // all ids unique
        ed.Undo();
        Assert.Equal(4, d.DiagramNodes().Count());
        Assert.Throws<InvalidOperationException>(() => ed.PasteSubtree("a", ed.CopySubtree("s")));
    }

    [Fact]
    public void StoreRoundTrips()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var store = new FavoritesStore(path);
        store.Add("Kring B", "<Leiding Id=\"x\"/>");
        store.Add("Kring A", "<Contactdoos Id=\"y\"/>");
        Assert.Equal(["Kring A", "Kring B"], store.Load().Select(f => f.Name));
        store.Remove("Kring A");
        Assert.Single(store.Load());
        File.WriteAllText(path, "not json");
        Assert.Empty(store.Load());
    }
}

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

public class ChecksTests
{
    static AreiDocument Doc(string breakerA, string section, bool diff = true, string name = "Kring") => AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse($$"""
        <Document><RootNodes><StartNode Id="s"><Children>
        {{(diff ? """<AutomatischeSchakelaar Id="d" VerliesStroomsterkte="300" NominaleStroomsterkte="40"><Children>""" : "")}}
        <AutomatischeSchakelaar Id="b" NaamKring="{{name}}" NominaleStroomsterkte="{{breakerA}}" Uitschakelcurve="C"><Children>
          <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="{{section}}"><Children><Contactdoos Id="c"/></Children></Leiding>
        </Children></AutomatischeSchakelaar>
        {{(diff ? "</Children></AutomatischeSchakelaar>" : "")}}
        </Children></StartNode></RootNodes></Document>
        """)));

    [Fact]
    public void FlagsBreakerTooLargeForCable()
    {
        var f = AreiChecks.Run(Doc("20", "1,5"), null);
        Assert.Contains(f, x => x.Severity == Severity.Warning && x.Message.Contains("above the usual maximum of 16 A for 1,5 mm²"));
        Assert.DoesNotContain(AreiChecks.Run(Doc("20", "2,5"), null), x => x.Message.Contains("above the usual maximum"));
        Assert.DoesNotContain(AreiChecks.Run(Doc("16", "1,5"), null), x => x.Message.Contains("above the usual maximum"));
    }

    [Fact]
    public void FlagsMissingDifferentialAndSocketOn300mA()
    {
        Assert.Contains(AreiChecks.Run(Doc("16", "2,5", diff: false), null), x => x.Message.Contains("no differential"));
        Assert.Contains(AreiChecks.Run(Doc("16", "2,5"), null), x => x.Severity == Severity.Info && x.Message.Contains("300 mA"));
    }

    [Fact]
    public void FlagsMissingIdentification()
    {
        var info = new DocumentInfo("A4", true, "", "", false, "", "", "", "", "");
        var f = AreiChecks.Run(Doc("16", "2,5"), info);
        Assert.Contains(f, x => x.Message.Contains("Client name"));
        Assert.Contains(f, x => x.Message.Contains("Installer name"));
    }
}

public class RecentFilesTests
{
    [Fact]
    public void NewestFirstNoDuplicatesDropsMissingAndCaps()
    {
        var dir = Path.Combine(Path.GetTempPath(), "recent-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string F(string n) { var p = Path.Combine(dir, n); File.WriteAllText(p, "x"); return p; }
        var r = new RecentFiles(Path.Combine(dir, "recent.txt"), max: 3);
        var a = F("a.draad"); var b = F("b.draad"); var c = F("c.draad"); var d = F("d.draad");
        r.Add(a); r.Add(b); r.Add(c);
        Assert.Equal([c, b, a], r.Load());
        r.Add(a);
        Assert.Equal([a, c, b], r.Load());
        r.Add(d);
        Assert.Equal([d, a, c], r.Load());           // capped at 3
        File.Delete(a);
        Assert.Equal([d, c], r.Load());               // missing files are dropped
    }
}

public class PlanTextTests
{
    [Fact]
    public void NotesOnThePlanCarryTheirText()
    {
        var d = DraadDocument.Parse("""<Document><RootNodes><StartNode Id="s"><Children><Nota Id="r" Tekst="Slaapkamer 1"/></Children></StartNode></RootNodes><Grondplan><Pages><GrondplanPage><GrondplanNodes><GrondplanNode><NodeId>r</NodeId><Position X="1" Y="2"/><Rotation>0</Rotation></GrondplanNode></GrondplanNodes></GrondplanPage></Pages></Grondplan></Document>""");
        var n = FloorPlanReader.Read(d).Pages[0].Nodes.Single();
        Assert.Equal("Nota", n.Kind);
        Assert.Equal("Slaapkamer 1", n.Text);
    }
}

public class ExtensionTests
{
    [Fact]
    public void DocumentsLoadRegardlessOfFileExtension()
    {
        var doc = DraadDocument.CreateNew();
        var a = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".draad");
        var b = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        var c = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        doc.Save(a);
        File.Copy(a, b); File.Copy(a, c);
        foreach (var p in new[] { a, b, c })
            Assert.Single(DiagramReader.Read(DraadDocument.Load(p)));
    }
}

public class NotePositionTests
{
    [Fact]
    public void NoteOffsetsAndOwnTextLabelsAreRead()
    {
        var d = DraadDocument.Parse("""
            <Document><RootNodes><StartNode Id="s"><Children>
            <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
              <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                <Contactdoos Id="c1" Tekst="Zolder"/>
                <Lichtpunt Id="p"><Satellites><Nota Id="n" Tekst="Keuken"><Position X="4.5" Y="-7.5"/></Nota></Satellites></Lichtpunt>
              </Children></Leiding></Children></AutomatischeSchakelaar>
            </Children></StartNode></RootNodes></Document>
            """);
        var c = AreiBuilder.Build(DiagramReader.Read(d)).Circuits.Single();
        Assert.Equal("Zolder", c.Points[0].Label);                 // the socket's own text
        Assert.Null(c.Points[0].Items[0].NoteX);                   // no stored offset
        var light = c.Points[1].Items[0];
        Assert.Equal("Keuken", light.Label);
        Assert.Equal(4.5, light.NoteX);
        Assert.Equal(-7.5, light.NoteY);
    }
}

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
        var pages = AreiPages.PlanSchemaPages(d);
        Assert.Single(pages);
        Assert.Equal(2, pages[0].Blocks.Count);
        var path = Path.GetTempFileName() + ".pdf";
        PdfExport.Write(path, DiagramReader.Read(DraadDocument.Parse(Xml)), "t");
        Assert.True(new FileInfo(path).Length > 1000);
    }
}

public class UnsupportedPlanElementTests
{
    [Fact]
    public void UnknownPlanElementsProduceAWarningButStayInTheFile()
    {
        var d = DraadDocument.Parse("""
            <Document><RootNodes><StartNode Id="s"><Children/></StartNode></RootNodes>
            <Grondplan><Pages><GrondplanPage><Muren/><GrondplanElementen>
              <Muur><P1 X="0" Y="0"/><P2 X="1000" Y="0"/></Muur>
              <Draaitrap><P1 X="0" Y="0"/><P2 X="500" Y="500"/></Draaitrap>
              <Draaitrap><P1 X="0" Y="0"/><P2 X="500" Y="500"/></Draaitrap>
            </GrondplanElementen><GrondplanNodes/></GrondplanPage></Pages></Grondplan></Document>
            """);
        var f = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(d)), null, FloorPlanReader.Read(d));
        Assert.Contains(f, x => x.Severity == Severity.Warning && x.Where == "Floor plan page 1" && x.Message.Contains("2 element(s) of type 'Draaitrap'"));
        Assert.Equal(2, d.Root.Descendants("Draaitrap").Count());     // nothing is dropped from the document
    }

    [Fact]
    public void SupportedElementsDoNotWarn()
    {
        var d = DraadDocument.CreateNew();
        var f = AreiChecks.Run(AreiBuilder.Build(DiagramReader.Read(d)), null, FloorPlanReader.Read(d));
        Assert.DoesNotContain(f, x => x.Where.StartsWith("Floor plan"));
    }
}

public class SupplyTypeTests
{
    [Theory]
    [InlineData("2 x 230V ~ 50Hz", 2)]
    [InlineData("3 x 230V ~ 50Hz", 3)]
    [InlineData("3 x 400V ~ 50Hz", 3)]
    [InlineData("3N x 400V ~ 50Hz", 4)]
    [InlineData("", 2)]
    public void PolesFollowTheSupplyType(string current, int poles) => Assert.Equal(poles, DocFields.PolesFor(current));

    const string Xml = """
        <Document Stroomtype="3N x 400V ~ 50Hz" NetSysteem="TT" PrintNetSysteem="true" Datum="2026-01-02T00:00:00"><RootNodes><StartNode Id="s"><Children>
        <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v"><Children>
          <AutomatischeSchakelaar Id="b" NaamKring="Laadpaal" NominaleStroomsterkte="32" Uitschakelcurve="C"><Children>
            <Leiding Id="l" GeleiderType="XVB" AantalGeleiders="5" GeleiderDoorsnede="6"><Children><Toestel Id="ev" Type="LaadpuntAuto"/></Children></Leiding>
          </Children></AutomatischeSchakelaar>
        </Children></Verdeelbord></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
        """;

    [Fact]
    public void ThreePhaseDocumentGives4PolesEverywhere()
    {
        var d = DraadDocument.Parse(Xml);
        var info = DocumentInfo.Read(d);
        Assert.Equal("3N x 400V ~ 50Hz", info.Current); Assert.Equal("TT", info.NetSystem); Assert.True(info.PrintNetSystem);
        var arei = AreiBuilder.Build(DiagramReader.Read(d), info.Poles);
        Assert.Equal("4P - C 32A", arei.Circuits.Single().BreakerText);
        Assert.Equal("4P - 40A", arei.Boards[0].DifferentialLine2);
        // five conductors on a 4P installation is fine ...
        Assert.DoesNotContain(AreiChecks.Run(arei, info), f => f.Message.Contains("conductors"));
        // ... but is flagged on a single-phase one
        var single = AreiBuilder.Build(DiagramReader.Read(d), 2);
        Assert.Contains(AreiChecks.Run(single, null), f => f.Message.Contains("5 conductors") && f.Message.Contains("2P"));
    }

    [Fact]
    public void DefaultsAndEditing()
    {
        var d = DraadDocument.CreateNew();
        Assert.Equal("2 x 230V ~ 50Hz", DocumentInfo.Read(d).Current);
        Assert.Equal(2, DocumentInfo.Read(d).Poles);
        var ed = new DraadEditor(d);
        ed.SetRootAttribute("Stroomtype", "3N x 400V ~ 50Hz");
        Assert.Equal(4, DocumentInfo.Read(d).Poles);
        ed.Undo();
        Assert.Equal(2, DocumentInfo.Read(d).Poles);
    }

    [Fact]
    public void TitleBlockShowsTheSupplyTypeAndNetwork()
    {
        var d = DraadDocument.Parse(Xml);
        var path = Path.GetTempFileName() + ".pdf";
        PdfExport.Write(path, DiagramReader.Read(d), "t", DocumentInfo.Read(d), FloorPlanReader.Read(d));
        Assert.True(new FileInfo(path).Length > 1000);
    }
}

public class LabelPlacementTests
{
    // Several sockets with labels in neighbouring circuits, which used to overlap each other and the circuit names.
    const string Xml = """
        <Document><RootNodes><StartNode Id="s"><Children>
        <AutomatischeSchakelaar Id="d" VerliesStroomsterkte="30" NominaleStroomsterkte="40"><Children><Verdeelbord Id="v"><Children>
          <AutomatischeSchakelaar Id="b1" NaamKring="Stopcontacten keuken en berging" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
            <Leiding Id="l1" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
              <Contactdoos Id="a1" Tekst="Keuken"/><Contactdoos Id="a2" Tekst="Keuken boven"/><Contactdoos Id="a3" Tekst="Quooker"/>
            </Children></Leiding></Children></AutomatischeSchakelaar>
          <AutomatischeSchakelaar Id="b2" NaamKring="Stopcontacten slaapkamers" NominaleStroomsterkte="20" Uitschakelcurve="C"><Children>
            <Leiding Id="l2" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
              <Contactdoos Id="c1" Tekst="Badkamer boven"/><Contactdoos Id="c2" Tekst="Slpk 1"/><Contactdoos Id="c3" Tekst="Slpk 2"/>
            </Children></Leiding></Children></AutomatischeSchakelaar>
        </Children></Verdeelbord></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
        """;

    [Fact]
    public void AutomaticLabelsDoNotOverlapEachOther()
    {
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(Xml)));
        var page = AreiPages.PlanSchemaPages(arei).Single();
        var boxes = new List<AreiPages.LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        AreiPages.DrawSchemaPage(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, page, boxes);

        Assert.Equal(6, boxes.Count);
        for (var i = 0; i < boxes.Count; i++)
            for (var j = i + 1; j < boxes.Count; j++)
            {
                var inter = SkiaSharp.SKRect.Intersect(boxes[i].Rect, boxes[j].Rect);
                Assert.True(inter.Width <= 0 || inter.Height <= 0, $"'{boxes[i].Text}' overlaps '{boxes[j].Text}'");
            }
    }

    [Fact]
    public void StoredOffsetsAreHonouredAndMarkedManual()
    {
        var xml = Xml.Replace("<Contactdoos Id=\"a1\" Tekst=\"Keuken\"/>", "<Contactdoos Id=\"a1\"><Satellites><Nota Id=\"na\" Tekst=\"Keuken\"><Position X=\"4\" Y=\"-6\"/></Nota></Satellites></Contactdoos>");
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(xml)));
        var boxes = new List<AreiPages.LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        AreiPages.DrawSchemaPage(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, AreiPages.PlanSchemaPages(arei).Single(), boxes);
        var manual = Assert.Single(boxes, b => b.Manual);
        Assert.Equal("a1", manual.NodeId);
    }
}

public class LabelOffsetEditingTests
{
    const string Xml = """
        <Document><RootNodes><StartNode Id="s"><Children>
        <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
          <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
            <Contactdoos Id="own" Tekst="Zolder"/>
            <Lichtpunt Id="withNote"><Satellites><Nota Id="note" Tekst="Keuken"/></Satellites></Lichtpunt>
          </Children></Leiding></Children></AutomatischeSchakelaar>
        </Children></StartNode></RootNodes></Document>
        """;

    static AreiCircuit Circuit(DraadDocument d) => AreiBuilder.Build(DiagramReader.Read(d)).Circuits.Single();

    [Fact]
    public void NoteOffsetsGoIntoThePositionOfTheNote()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("withNote", "note", 4.5, -7.25);

        var pos = ed.Find("note")!.Element("Position")!;
        Assert.Equal("4.5", pos.Attribute("X")!.Value);
        Assert.Equal("-7.25", pos.Attribute("Y")!.Value);
        var item = Circuit(d).Points[1].Items[0];
        Assert.Equal(4.5, item.NoteX); Assert.Equal(-7.25, item.NoteY);

        ed.Undo();
        Assert.Null(ed.Find("note")!.Element("Position"));
        Assert.Null(Circuit(d).Points[1].Items[0].NoteX);
    }

    [Fact]
    public void OwnTextOffsetsAreKeptOnTheNodeAndUndoRestoresThem()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("own", "", 3, -5);
        Assert.Equal("3", ed.Find("own")!.Attribute("LabelX")!.Value);
        Assert.Equal(3, Circuit(d).Points[0].Items[0].NoteX);
        Assert.Equal(-5, Circuit(d).Points[0].Items[0].NoteY);

        ed.SetLabelOffset("own", "", 6, -2);             // moving it again replaces the value
        ed.Undo();
        Assert.Equal("3", ed.Find("own")!.Attribute("LabelX")!.Value);
        ed.Undo();
        Assert.Null(ed.Find("own")!.Attribute("LabelX"));
    }

    [Fact]
    public void ClearingReturnsToAutomaticPlacementAndIsUndoable()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        ed.SetLabelOffset("withNote", "note", 1, 1);
        ed.SetLabelOffset("own", "", 2, 2);
        ed.ClearLabelOffset("withNote", "note");
        ed.ClearLabelOffset("own", "");
        Assert.All(Circuit(d).Points.SelectMany(p => p.Items), i => Assert.Null(i.NoteX));
        ed.Undo(); ed.Undo();
        Assert.All(Circuit(d).Points.SelectMany(p => p.Items), i => Assert.NotNull(i.NoteX));
    }

    [Fact]
    public void OffsetFromARectangleRoundTripsThroughTheLayoutUnits()
    {
        var box = new AreiPages.LabelBox("n", "", "x", new SkiaSharp.SKRect(100, 40, 130, 49), true, AnchorX: 110, AnchorY: 60);
        var (nx, ny) = box.ToOffset(box.Rect);
        // centre of the rectangle = anchor + offset * unit
        Assert.Equal(box.Rect.MidX, 110 + nx * AreiPages.XUnit, 3);
        Assert.Equal(box.Rect.Bottom - 2, 60 + ny * AreiPages.YUnit + 2.3, 3);
    }
}

public class LabelStaysOnPageTests
{
    [Fact]
    public void NoAutomaticLabelLeavesThePageFrame()
    {
        // first circuit right at the left edge, labelled sockets: the label used to be pushed outside the frame
        var xml = """
            <Document><RootNodes><StartNode Id="s"><Children>
            <AutomatischeSchakelaar Id="b" NaamKring="K" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
              <Leiding Id="l" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="2,5"><Children>
                <Contactdoos Id="a" Tekst="Living" Aantal="Twee"/><Contactdoos Id="b2" Tekst="Living"/>
              </Children></Leiding></Children></AutomatischeSchakelaar>
            <AutomatischeSchakelaar Id="c" NaamKring="L" NominaleStroomsterkte="16" Uitschakelcurve="C"><Children>
              <Leiding Id="l2" GeleiderType="VOB" AantalGeleiders="3" GeleiderDoorsnede="1,5"><Children><Lichtpunt Id="x" Tekst="Hal"/></Children></Leiding>
            </Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>
            """;
        var arei = AreiBuilder.Build(DiagramReader.Read(DraadDocument.Parse(xml)));
        var boxes = new List<AreiPages.LabelBox>();
        using var bmp = new SkiaSharp.SKBitmap(10, 10); using var canvas = new SkiaSharp.SKCanvas(bmp);
        AreiPages.DrawSchemaPage(canvas, SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default, AreiPages.PlanSchemaPages(arei).Single(), boxes);
        Assert.NotEmpty(boxes);
        Assert.All(boxes.Where(b => !b.Manual), b =>
        {
            Assert.True(b.Rect.Left >= 14 && b.Rect.Right <= AreiPages.W - 14 && b.Rect.Top >= 14, $"'{b.Text}' sticks out: {b.Rect}");
        });
    }
}
