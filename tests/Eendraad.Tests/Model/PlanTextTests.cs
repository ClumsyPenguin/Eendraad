using Eendraad.Core;
using Xunit;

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
