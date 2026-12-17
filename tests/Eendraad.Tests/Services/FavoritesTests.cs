using Eendraad.Core;
using Xunit;

public class FavoritesTests
{
    const string Xml = """<Document><RootNodes><StartNode Id="s"><Children><AutomatischeSchakelaar Id="a" NaamKring="K1"><Children><Leiding Id="l"><Children><Contactdoos Id="c"/></Children></Leiding></Children></AutomatischeSchakelaar></Children></StartNode></RootNodes></Document>""";

    [Fact]
    public void CopyPasteGivesFreshIds()
    {
        var d = DraadDocument.Parse(Xml); var ed = new DraadEditor(d);
        var xml = ed.CopySubtree("a");
        var newId = ed.PasteSubtree("s", xml);
        Assert.NotEqual("a", newId);
        var ids = d.DiagramNodes().Select(e => e.Attribute("Id")!.Value).ToList();
        Assert.Equal(7, ids.Count);                  // start + 3 original + 3 pasted
        Assert.Equal(7, ids.Distinct().Count());     // all ids unique
        ed.Undo();
        Assert.Equal(4, d.DiagramNodes().Count());
        Assert.Throws<InvalidOperationException>(() => ed.PasteSubtree("a", ed.CopySubtree("s")));
    }

    [Fact]
    public void StoreRoundTrips()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var store = new FavoritesStore(path);
        store.Add("Kring B", "<Leiding Id=\"x\"/>");
        store.Add("Kring A", "<Contactdoos Id=\"y\"/>");
        Assert.Equal(["Kring A", "Kring B"], store.Load().Select(f => f.Name));
        store.Remove("Kring A");
        Assert.Single(store.Load());
        File.WriteAllText(path, "not json");
        Assert.Empty(store.Load());
    }
}
