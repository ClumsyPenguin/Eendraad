namespace Eendraad.Tests.Document;

public class EditorTests
{
    const string Xml = """<Document><RootNodes><StartNode Id="s"><Children><Leiding Id="a"/><Leiding Id="b"/></Children></StartNode></RootNodes></Document>""";

    static (DraadEditor, DraadDocument) Make() { var d = DraadDocument.Parse(Xml); return (new DraadEditor(d), d); }

    [Fact]
    public void SetAttributeUndoRedo()
    {
        var (ed, d) = Make();
        ed.SetAttribute("a", "GeleiderType", "XVB");
        Assert.Equal("XVB", ed.Find("a")!.Attribute("GeleiderType")!.Value);
        ed.Undo();
        Assert.Null(ed.Find("a")!.Attribute("GeleiderType"));
        ed.Redo();
        Assert.Equal("XVB", ed.Find("a")!.Attribute("GeleiderType")!.Value);
    }

    [Fact]
    public void AddChildCreatesContainerAndUndoRemovesIt()
    {
        var (ed, d) = Make();
        var id = ed.AddChild("a", "Contactdoos");
        Assert.NotNull(ed.Find("a")!.Element("Children"));
        ed.Undo();
        Assert.Null(ed.Find("a")!.Element("Children"));
        Assert.Null(ed.Find(id));
    }

    [Fact]
    public void DeleteKeepsOrderOnUndo()
    {
        var (ed, d) = Make();
        ed.Delete("a");
        Assert.Null(ed.Find("a"));
        ed.Undo();
        var ids = d.Root.Descendants("Leiding").Select(e => e.Attribute("Id")!.Value).ToArray();
        Assert.Equal(new[] { "a", "b" }, ids);
        Assert.Throws<InvalidOperationException>(() => ed.Delete("s"));
    }

    [Fact]
    public void DeletingANodeTakesItsPlanSymbolsAlongInOneUndoStep()
    {
        var d = DraadDocument.CreateNew();
        var ed = new DraadEditor(d);
        var page = FloorPlanReader.Read(d).Pages[0];
        var circuit = ed.AddCircuit("Kring 1");
        ed.PlaceNewSymbol(page, circuit, "Contactdoos", null, new Pt(100, 100));
        ed.Delete(circuit);
        Assert.Empty(d.Root.Descendants("GrondplanNode"));
        ed.Undo();
        Assert.Single(d.Root.Descendants("GrondplanNode"));
        Assert.NotNull(ed.Find(circuit));
    }

    [Fact]
    public void SaveReplacesTheFileAndAFailedSaveLeavesNothingBehind()
    {
        var dir = Directory.CreateTempSubdirectory("eendraad-save").FullName;
        var path = Path.Combine(dir, "a.draad");
        File.WriteAllText(path, "old");
        DraadDocument.CreateNew().Save(path);
        Assert.NotNull(DraadDocument.Load(path));
        Assert.Equal([path], Directory.GetFiles(dir));                               // no temporary file stays
        var blocked = Path.Combine(dir, "folder");
        Directory.CreateDirectory(blocked);
        Assert.ThrowsAny<Exception>(() => DraadDocument.CreateNew().Save(blocked));  // a folder is in the way
        Assert.Equal([path], Directory.GetFiles(dir));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void AFreePathNeverPointsAtAnExistingFile()
    {
        var dir = Directory.CreateTempSubdirectory("eendraad-free").FullName;
        var path = Path.Combine(dir, "new.draad");
        Assert.Equal(path, RecentFiles.FreePath(path));
        File.WriteAllText(path, "");
        Assert.Equal(Path.Combine(dir, "new (2).draad"), RecentFiles.FreePath(path));
        Directory.Delete(dir, true);
    }
}
