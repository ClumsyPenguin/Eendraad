namespace Eendraad.Tests.Model;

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