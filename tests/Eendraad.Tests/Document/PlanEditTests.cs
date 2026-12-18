namespace Eendraad.Tests.Document;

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