using Eendraad.Core;
using Xunit;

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
