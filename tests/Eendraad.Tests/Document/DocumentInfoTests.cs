namespace Eendraad.Tests.Document;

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