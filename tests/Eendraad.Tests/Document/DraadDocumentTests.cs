namespace Eendraad.Tests.Document;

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