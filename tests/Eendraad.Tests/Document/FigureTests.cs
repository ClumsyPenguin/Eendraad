using Eendraad.Core;
using Xunit;

public class FigureTests
{
    [Fact]
    public void AddMoveDeleteFigure()
    {
        var d = DraadDocument.CreateNew(); var ed = new DraadEditor(d);
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");
        ed.AddFigure(FloorPlanReader.Read(d).Pages[0], png, new Pt(1000, 1000), 900, 450);
        var f = FloorPlanReader.Read(d).Pages[0].Elements.Single();
        Assert.Equal(PlanElementKind.Figure, f.Kind);
        Assert.Equal(png, f.Image);
        ed.MoveFigure(f, 1500, 1200);
        Assert.Equal(new Pt(1500, 1200), FloorPlanReader.Read(d).Pages[0].Elements.Single().P1);
        ed.Undo();
        Assert.Equal(new Pt(1000, 1000), FloorPlanReader.Read(d).Pages[0].Elements.Single().P1);
        ed.SetPlanElementAttribute(f, "Hoek", "90");
        Assert.Equal(90, FloorPlanReader.Read(d).Pages[0].Elements.Single().AngleDeg);
        ed.DeletePlanElement(f);
        Assert.Empty(FloorPlanReader.Read(d).Pages[0].Elements);
    }
}
