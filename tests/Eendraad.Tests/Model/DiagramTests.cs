namespace Eendraad.Tests.Model;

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