namespace Eendraad.Tests.Output;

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