namespace Eendraad.Tests.Services;

public class RecentFilesTests
{
    [Fact]
    public void NewestFirstNoDuplicatesDropsMissingAndCaps()
    {
        var dir = Path.Combine(Path.GetTempPath(), "recent-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string F(string n) { var p = Path.Combine(dir, n); File.WriteAllText(p, "x"); return p; }
        var r = new RecentFiles(Path.Combine(dir, "recent.txt"), max: 3);
        var a = F("a.draad"); var b = F("b.draad"); var c = F("c.draad"); var d = F("d.draad");
        r.Add(a); r.Add(b); r.Add(c);
        Assert.Equal([c, b, a], r.Load());
        r.Add(a);
        Assert.Equal([a, c, b], r.Load());
        r.Add(d);
        Assert.Equal([d, a, c], r.Load());           // capped at 3
        File.Delete(a);
        Assert.Equal([d, c], r.Load());               // missing files are dropped
    }
}