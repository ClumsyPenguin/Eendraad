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
}