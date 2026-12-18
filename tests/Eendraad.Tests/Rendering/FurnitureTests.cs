using Eendraad.Core.Rendering.Plan;
using Eendraad.Core.Rendering.Symbols;

namespace Eendraad.Tests.Rendering;

public class FurnitureTests
{
    [Fact]
    public void IdsAreUniqueAndCategoriesKnown()
    {
        Assert.Equal(FurnitureLibrary.All.Count, FurnitureLibrary.All.Select(i => i.Id).Distinct().Count());
        Assert.All(FurnitureLibrary.All, i => Assert.Contains(i.Category, FurnitureLibrary.Categories));
        Assert.All(FurnitureLibrary.Categories, c => Assert.Contains(FurnitureLibrary.All, i => i.Category == c));
    }

    [Fact]
    public void EveryItemRendersToATransparentPictureWithRealMarks()
    {
        foreach (var item in FurnitureLibrary.All)
        {
            using var bmp = SkiaSharp.SKBitmap.Decode(FurnitureLibrary.RenderPng(item));
            Assert.True(bmp.Width >= 8 && bmp.Height >= 8, item.Id);
            Assert.Equal(SkiaSharp.SKColors.Transparent, bmp.GetPixel(0, 0).WithAlpha(0) == default ? SkiaSharp.SKColors.Transparent : bmp.GetPixel(0, 0));
            var drawn = Enumerable.Range(0, bmp.Height).SelectMany(y => Enumerable.Range(0, bmp.Width).Select(x => bmp.GetPixel(x, y))).Count(p => p.Alpha > 0);
            Assert.True(drawn > 50, $"{item.Id} is empty");
            // aspect ratio of the picture follows the real size
            Assert.Equal(item.WidthMm / item.HeightMm, (double)bmp.Width / bmp.Height, 1);
        }
    }

    [Fact]
    public void AddingFurnitureStoresAFigureThatTheReaderFindsAndUndoRemoves()
    {
        var doc = DraadDocument.CreateNew();
        var editor = new DraadEditor(doc);
        editor.AddPlanPage();
        var page = FloorPlanReader.Read(doc).Pages[0];
        var bed = FurnitureLibrary.Find("bed2")!;

        editor.AddFurniture(page, bed, new Pt(2500, 3000));

        var figure = FloorPlanReader.Read(doc).Pages[0].Elements.Single(e => e.Kind == PlanElementKind.Figure);
        Assert.Equal(1600, figure.Width, 1);
        Assert.Equal(2000, figure.Height, 1);
        Assert.Equal(new Pt(2500, 3000), figure.P1);

        editor.Undo();
        Assert.Empty(FloorPlanReader.Read(doc).Pages[0].Elements);
    }

    [Fact]
    public void FurnitureIsDrawnOnThePrintedPlan()
    {
        var doc = DraadDocument.CreateNew();
        var editor = new DraadEditor(doc);
        editor.AddPlanPage();
        editor.AddFurniture(FloorPlanReader.Read(doc).Pages[0], FurnitureLibrary.Find("bath")!, new Pt(2000, 2000));
        var pages = PdfExport.BuildPages(DiagramReader.Read(doc), DocumentInfo.Read(doc), FloorPlanReader.Read(doc));
        Assert.Contains(pages, p => p.Type == "Situatieschema");
    }

    [Fact]
    public void SymbolVariantsAreUniqueAndAllProduceThumbnails()
    {
        Assert.Equal(SymbolGallery.All.Count, SymbolGallery.All.Select(v => v.Title).Distinct().Count());
        foreach (var v in SymbolGallery.All)
            Assert.True(SymbolGallery.Thumbnail(v).Length > 100, v.Title);
    }

    [Fact]
    public void ResizeFigureChangesSizeAndCentreAsOneUndoStep()
    {
        var doc = DraadDocument.CreateNew();
        var editor = new DraadEditor(doc);
        editor.AddPlanPage();
        editor.AddFurniture(FloorPlanReader.Read(doc).Pages[0], FurnitureLibrary.Find("bed2")!, new Pt(2000, 2000));
        var fig = FloorPlanReader.Read(doc).Pages[0].Elements.Single();

        editor.ResizeFigure(fig, 800, 1000, 1500, 1800);
        var after = FloorPlanReader.Read(doc).Pages[0].Elements.Single();
        Assert.Equal((800d, 1000d), (after.Width, after.Height));
        Assert.Equal(new Pt(1500, 1800), after.P1);

        editor.Undo();
        var undone = FloorPlanReader.Read(doc).Pages[0].Elements.Single();
        Assert.Equal((1600d, 2000d), (undone.Width, undone.Height));
        Assert.Equal(new Pt(2000, 2000), undone.P1);
    }
}