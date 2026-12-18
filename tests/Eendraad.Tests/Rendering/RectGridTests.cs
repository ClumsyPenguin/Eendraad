using Eendraad.Core.Rendering.Plan;
using SkiaSharp;

namespace Eendraad.Tests.Rendering;

public class RectGridTests
{
    [Fact]
    public void GridGivesTheSameOverlapAsComparingEveryRectangle()
    {
        var rng = new Random(7);
        var grid = new RectGrid();
        var all = new List<SKRect>();
        for (var i = 0; i < 500; i++)
        {
            var r = SKRect.Create((float)rng.NextDouble() * 900 - 50, (float)rng.NextDouble() * 600 - 50, 1 + (float)rng.NextDouble() * 120, 1 + (float)rng.NextDouble() * 60);
            all.Add(r); grid.Add(r);
        }
        for (var q = 0; q < 300; q++)
        {
            var probe = SKRect.Create((float)rng.NextDouble() * 900 - 50, (float)rng.NextDouble() * 600 - 50, 1 + (float)rng.NextDouble() * 150, 1 + (float)rng.NextDouble() * 80);
            float expected = 0;
            foreach (var r in all) { var i = SKRect.Intersect(r, probe); if (i.Width > 0 && i.Height > 0) expected += i.Width * i.Height; }
            Assert.Equal(expected, grid.OverlapArea(probe), 0);                 // the sums are added in a different order
        }
    }

    [Fact]
    public void ARectangleSpanningManyCellsIsCountedOnce()
    {
        var grid = new RectGrid();
        grid.Add(new SKRect(0, 0, 400, 400));                                    // covers a hundred cells
        Assert.Equal(100 * 100, grid.OverlapArea(new SKRect(100, 100, 200, 200)), 2);
    }
}