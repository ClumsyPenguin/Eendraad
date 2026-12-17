using Eendraad.Core;
using Xunit;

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
