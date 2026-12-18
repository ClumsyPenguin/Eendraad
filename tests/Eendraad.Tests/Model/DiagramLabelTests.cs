using Xunit;

public class DiagramLabelTests
{
    [Fact]
    public void SocketsSwitchesAndLightsShowTheirOwnLabelInTheDiagram()
    {
        foreach (var kind in new[] { "Contactdoos", "Schakelaar", "Lichtpunt" })
        {
            var n = new DiagramNode { Kind = kind, Attributes = new Dictionary<string, string> { ["Tekst"] = "Keuken\\nblok" } };
            Assert.Equal("Keuken blok", n.Label);
        }
        Assert.Equal("", new DiagramNode { Kind = "Contactdoos" }.Label);                    // no label, no text
    }
}
