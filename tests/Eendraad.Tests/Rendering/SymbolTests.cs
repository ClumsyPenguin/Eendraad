using Eendraad.Core.Rendering.Page;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Tests.Rendering;

public class SymbolTests
{
    [Fact]
    public void EverySymbolParsesAndStaysInBox()
    {
        Assert.True(SymbolLibrary.Known.Count >= 40);
        foreach (var kind in SymbolLibrary.Known)
        foreach (var d in SymbolLibrary.Get(kind))
        {
            using var path = SkiaSharp.SKPath.ParseSvgPathData(d);
            Assert.True(path != null, $"{kind}: {d}");
            var b = path!.Bounds;
            Assert.True(b.Left >= -0.5 && b.Top >= -0.5 && b.Right <= 24.5 && b.Bottom <= 24.5, $"{kind} out of box: {b}");
        }
    }
}

public class VariantDrawingTests
{
    static float Width(string kind, params (string, string)[] attrs)
    {
        var node = new DiagramNode { Kind = kind, Attributes = attrs.ToDictionary(a => a.Item1, a => a.Item2) };
        using var bmp = new SkiaSharp.SKBitmap(200, 80); using var canvas = new SkiaSharp.SKCanvas(bmp);
        return ItemSymbols.DrawItem(canvas, new Ctx(SkiaSharp.SKTypeface.Default, SkiaSharp.SKTypeface.Default), node, 0, 40);
    }

    [Theory]
    [InlineData("Een", 1)] [InlineData("Twee", 2)] [InlineData("Tien", 10)] [InlineData("", 1)]
    public void SocketCountFollowsTheFormatNames(string aantal, int expected)
    {
        var n = new DiagramNode { Kind = "Contactdoos", Attributes = aantal == "" ? new Dictionary<string, string>() : new Dictionary<string, string> { ["Aantal"] = aantal } };
        Assert.Equal(expected, ItemSymbols.SocketCount(n));
    }

    [Fact]
    public void MoreSocketsAreWiderAndEverySwitchTypeDraws()
    {
        Assert.True(Width("Contactdoos", ("Aantal", "Zes")) > Width("Contactdoos", ("Aantal", "Twee")));
        foreach (var type in new[] { "Gewoon", "Wissel", "Kruis", "DubbeleAansteking", "DubbeleWissel" })
        foreach (var poles in new[] { "Enkelpolig", "Dubbelpolig", "Driepolig", "Vierpolig" })
            Assert.True(Width("Schakelaar", ("Type", type), ("AantalPolen", poles)) > 0, $"{type}/{poles}");
    }
}