using Eendraad.Core.Rendering.Plan;
using Xunit;

public class WallJoinTests
{
    static PlanElement El(PlanElementKind kind, double x1, double y1, double x2, double y2, double thickness = 200) =>
        new(kind, "", new Pt(x1, y1), new Pt(x2, y2), thickness, null, false, null, 0, 0, 0);

    [Fact]
    public void ACornerIsExtendedByTheOtherWall_AFreeEndAndAStraightContinuationAreNot()
    {
        var wall = El(PlanElementKind.Wall, 0, 0, 4000, 0);
        PlanElement[] all = [wall, El(PlanElementKind.Wall, 4000, 0, 4000, 3000, 300), El(PlanElementKind.Wall, -2000, 0, 0, 0, 400)];

        Assert.Equal((0.0, 300.0), WallJoins.Corners(wall, all));
        Assert.Equal((new Pt(0, 0), new Pt(4150, 0)), WallJoins.Extend(wall, 0, 150));
    }

    [Fact]
    public void ADoorCutsThroughTheWholeWallItStandsIn()
    {
        var door = El(PlanElementKind.Door, 1000, 0, 2000, 0, 140);
        Assert.Equal(300, WallJoins.GapThickness(door, [El(PlanElementKind.Wall, 0, 0, 4000, 0, 300), door]));
        Assert.Equal(140, WallJoins.GapThickness(door, [El(PlanElementKind.Wall, 0, 900, 4000, 900, 300), door]));
    }
}
