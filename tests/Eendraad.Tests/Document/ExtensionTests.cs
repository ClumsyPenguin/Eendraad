namespace Eendraad.Tests.Document;

public class ExtensionTests
{
    [Fact]
    public void DocumentsLoadRegardlessOfFileExtension()
    {
        var doc = DraadDocument.CreateNew();
        var a = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".draad");
        var b = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".xml");
        var c = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        doc.Save(a);
        File.Copy(a, b); File.Copy(a, c);
        foreach (var p in new[] { a, b, c })
            Assert.Single(DiagramReader.Read(DraadDocument.Load(p)));
    }
}