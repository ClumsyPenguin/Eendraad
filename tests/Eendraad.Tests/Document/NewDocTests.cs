using Eendraad.Core;
using Xunit;

public class NewDocTests
{
    [Fact]
    public void NewDocumentIsUsable()
    {
        var d = DraadDocument.CreateNew();
        var ed = new DraadEditor(d);
        var root = DiagramReader.Read(d).Single();
        var id = ed.AddChild(root.Id, "Verdeelbord");
        Assert.Equal(1, FloorPlanReader.Read(d).Pages.Count);
        ed.AddPlanPage();
        Assert.Equal(2, FloorPlanReader.Read(d).Pages.Count);
        ed.PlaceNodeOnPlan(FloorPlanReader.Read(d).Pages[1], id, 500, 500);
        ed.DeletePlanPage(FloorPlanReader.Read(d).Pages[1]);
        Assert.Equal(1, FloorPlanReader.Read(d).Pages.Count);
        Assert.Throws<InvalidOperationException>(() => ed.DeletePlanPage(FloorPlanReader.Read(d).Pages[0]));
        var path = Path.GetTempFileName() + ".draad";
        ed.Save(path);
        Assert.Equal(root.Id, DiagramReader.Read(DraadDocument.Load(path)).Single().Id);
        PdfExport.Write(Path.GetTempFileName() + ".pdf", DiagramReader.Read(d), "n", DocumentInfo.Read(d), FloorPlanReader.Read(d));
    }
}
