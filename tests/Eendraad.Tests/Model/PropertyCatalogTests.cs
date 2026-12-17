using Xunit;

public class PropertyCatalogTests
{
    [Fact]
    public void EveryChoiceListHasDistinctNonEmptyValues()
    {
        foreach (var kind in new[] { "Contactdoos", "Schakelaar", "Lichtpunt", "Toestel", "Leiding", "AutomatischeSchakelaar", "DomoticaModule", "Nota" })
            foreach (var def in PropertyCatalog.For(kind).Where(d => d.Choices != null))
            {
                Assert.All(def.Choices!, c => Assert.False(string.IsNullOrWhiteSpace(c), $"{kind}.{def.Attribute}"));
                Assert.Equal(def.Choices!.Count, def.Choices.Distinct().Count());
            }
    }

    [Fact]
    public void AttributesUsedByTheRenderersAreOffered()
    {
        Assert.Contains(PropertyCatalog.For("Contactdoos"), d => d.Attribute == "Aantal" && d.Choices!.Contains("Twee"));
        Assert.Contains(PropertyCatalog.For("Schakelaar"), d => d.Attribute == "Type" && d.Choices!.Contains("Wissel"));
        Assert.Contains(PropertyCatalog.For("Lichtpunt"), d => d.Attribute == "Type" && d.Choices!.Contains("Spot") && d.Choices.Contains("LED") && d.Choices.Contains("TL"));
        Assert.Contains(PropertyCatalog.For("Toestel"), d => d.Attribute == "Type" && d.Choices!.Contains("LaadpuntAuto"));
        Assert.Contains(PropertyCatalog.For("AutomatischeSchakelaar"), d => d.Attribute == "NominaleStroomsterkte");
    }

    [Fact]
    public void UnknownKindsStillGetALabel()
    {
        var defs = PropertyCatalog.For("Motor");
        Assert.Single(defs);
        Assert.Equal("Tekst", defs[0].Attribute);
    }

    [Fact]
    public void FlagsAreNeverChoiceLists() =>
        Assert.All(new[] { "Contactdoos", "Schakelaar", "Lichtpunt", "Leiding" }
            .SelectMany(PropertyCatalog.For).Where(d => d.Kind == PropertyKind.Flag), d => Assert.Null(d.Choices));
}
