using Eendraad.Core.Rendering.Symbols;
using Xunit;

public class PlanVariantTests
{
    [Fact]
    public void PlanSymbolsFollowTheOptionsOfTheirSchemaNode()
    {
        const string xml = """
            <?xml version="1.0"?>
            <Document Version="1.5.88.0" Papierformaat="A4"><RootNodes><StartNode Id="s"><Children>
              <Geluidsbron Id="a" Type="Sirene"/><Geluidsbron Id="b" Type="Bel"/><Verwarmingstoestel Id="h" Accumulatie="Ja"/>
            </Children></StartNode></RootNodes>
            <Grondplan><Pages><GrondplanPage Id="p"><Muren/><GrondplanElementen/><GrondplanNodes>
              <GrondplanNode><NodeId>a</NodeId><Position X="1" Y="1"/><Rotation>0</Rotation></GrondplanNode>
              <GrondplanNode><NodeId>b</NodeId><Position X="2" Y="2"/><Rotation>0</Rotation></GrondplanNode>
              <GrondplanNode><NodeId>h</NodeId><Position X="3" Y="3"/><Rotation>0</Rotation></GrondplanNode>
            </GrondplanNodes></GrondplanPage></Pages><Breedte>100</Breedte><Hoogte>100</Hoogte></Grondplan></Document>
            """;
        var nodes = FloorPlanReader.Read(DraadDocument.Parse(xml)).Pages[0].Nodes;
        var siren = SymbolLibrary.Get(nodes[0]); var bell = SymbolLibrary.Get(nodes[1]); var storage = SymbolLibrary.Get(nodes[2]);
        Assert.NotEqual(siren, bell);
        Assert.NotEqual(SymbolLibrary.Get("Verwarmingstoestel"), storage);
    }
}
