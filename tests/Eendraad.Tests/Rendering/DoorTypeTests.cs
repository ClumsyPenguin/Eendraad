namespace Eendraad.Tests.Rendering;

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