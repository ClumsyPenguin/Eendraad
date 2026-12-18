using Eendraad.Core.Rendering.Plan;
using SkiaSharp;
using Xunit;

public class BackgroundTests
{
    static byte[] Picture(int w, int h, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bmp = new SKBitmap(w, h);
        using (var c = new SKCanvas(bmp)) { c.Clear(SKColors.White); using var p = new SKPaint { Color = SKColors.Black, StrokeWidth = 3 }; c.DrawLine(0, 0, w, h, p); }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(format, 90).ToArray();
    }

    static (DraadDocument Doc, DraadEditor Editor) NewDoc()
    {
        var doc = DraadDocument.CreateNew();
        var editor = new DraadEditor(doc);
        editor.AddPlanPage();
        return (doc, editor);
    }

    static PlanPage Page(DraadDocument d) => FloorPlanReader.Read(d).Pages[0];

    [Fact]
    public void ABackgroundIsAFlaggedLockedHalfTransparentFigureUnderEverythingElse()
    {
        var (doc, editor) = NewDoc();
        editor.AddPlanElement(Page(doc), PlanElementKind.Wall, new Pt(0, 0), new Pt(3000, 0));

        editor.AddBackgroundImage(Page(doc), Picture(400, 200), new Pt(4000, 2500));

        var elements = Page(doc).Elements;
        Assert.Equal(PlanElementKind.Figure, elements[0].Kind);                      // first, so it is drawn first (underneath)
        Assert.True(elements[0].IsBackground);
        Assert.True(elements[0].IsLocked);
        Assert.Equal(0.5, elements[0].Opacity, 3);
        Assert.Equal(10000, elements[0].Width, 1);                                   // 10 m on the long side until the scale is set
        Assert.Equal(5000, elements[0].Height, 1);                                   // aspect ratio kept
        Assert.False(elements[1].IsBackground);                                      // the wall is an ordinary element
    }

    [Fact]
    public void OrdinaryFiguresAreNotBackgrounds()
    {
        var (doc, editor) = NewDoc();
        editor.AddFigure(Page(doc), Picture(50, 50), new Pt(1000, 1000), 900, 900);
        var fig = Page(doc).Elements.Single();
        Assert.False(fig.IsBackground);
        Assert.True(fig.IsLocked);                                                   // "locked" only matters for backgrounds
    }

    [Fact]
    public void OpacityAndLockAreStoredAsAttributesAndUndoable()
    {
        var (doc, editor) = NewDoc();
        editor.AddBackgroundImage(Page(doc), Picture(100, 100), new Pt(0, 0));
        var bg = Page(doc).Elements[0];
        editor.SetPlanElementAttribute(bg, "Dekking", "30");
        editor.SetPlanElementAttribute(bg, "Vergrendeld", "Nee");
        var now = Page(doc).Elements[0];
        Assert.Equal(0.3, now.Opacity, 3);
        Assert.False(now.IsLocked);
        editor.Undo(); editor.Undo();
        Assert.Equal(0.5, Page(doc).Elements[0].Opacity, 3);
        Assert.True(Page(doc).Elements[0].IsLocked);
    }

    [Fact]
    public void CalibrationScalesThePictureAboutTheFirstPointInOneUndoStep()
    {
        var (doc, editor) = NewDoc();
        editor.AddBackgroundImage(Page(doc), Picture(400, 200), new Pt(4000, 2500));         // 10000 x 5000, centred at 4000,2500
        var bg = Page(doc).Elements[0];
        // two points 500 mm apart on screen that are really 2 m apart: everything becomes four times as big
        var a = new Pt(1000, 1000); var b = new Pt(1500, 1000);

        editor.CalibrateFigure(bg, a, b, 2000);

        var s = Page(doc).Elements[0];
        Assert.Equal(40000, s.Width, 1);
        Assert.Equal(20000, s.Height, 1);
        // the first point stayed on the same spot of the picture: the centre moved away from it by the same factor
        Assert.Equal(1000 + (4000 - 1000) * 4, s.P1.X, 1);
        Assert.Equal(1000 + (2500 - 1000) * 4, s.P1.Y, 1);

        editor.Undo();
        var back = Page(doc).Elements[0];
        Assert.Equal(10000, back.Width, 1);
        Assert.Equal(new Pt(4000, 2500), back.P1);
    }

    [Fact]
    public void CalibrationRejectsNonsense()
    {
        var (doc, editor) = NewDoc();
        editor.AddBackgroundImage(Page(doc), Picture(100, 100), new Pt(0, 0));
        var bg = Page(doc).Elements[0];
        Assert.Throws<ArgumentException>(() => editor.CalibrateFigure(bg, new Pt(5, 5), new Pt(5, 5), 1000));
        Assert.Throws<ArgumentException>(() => editor.CalibrateFigure(bg, new Pt(0, 0), new Pt(100, 0), 0));
        Assert.Throws<ArgumentException>(() => editor.CalibrateFigure(bg, new Pt(0, 0), new Pt(100, 0), -5));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    public void PngAndJpgAreAccepted_LargePicturesAreReduced_AndTheyAreStoredAsPng(SKEncodedImageFormat format)
    {
        var (png, w, h) = PlanImages.Prepare(Picture(5000, 2500, format));
        Assert.Equal(PlanImages.MaxSide, w);
        Assert.Equal(PlanImages.MaxSide / 2, h);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));            // a PNG signature
    }

    [Fact]
    public void SmallPicturesKeepTheirSize()
    {
        var (_, w, h) = PlanImages.Prepare(Picture(300, 120));
        Assert.Equal((300, 120), (w, h));
    }

    [Fact]
    public void ANonImageIsRefusedWithAClearMessage()
    {
        var ex = Assert.Throws<InvalidDataException>(() => PlanImages.Prepare(new byte[] { 1, 2, 3, 4, 5 }));
        Assert.Contains("PNG or JPG", ex.Message);
    }

    [Fact]
    public void ABackgroundNeitherPrintsNorStretchesThePrintedArea()
    {
        var (doc, editor) = NewDoc();
        editor.AddPlanElement(Page(doc), PlanElementKind.Wall, new Pt(1000, 1000), new Pt(4000, 1000));
        var without = PlanGeometry.For(Page(doc))!;

        editor.AddBackgroundImage(Page(doc), Picture(200, 100), new Pt(30000, 30000), 60000);           // far away and huge
        var with = PlanGeometry.For(Page(doc))!;

        Assert.Equal(without.Scale, with.Scale);                                      // the printed plan is fitted to the real drawing only
        Assert.Equal((without.X0, without.Y0, without.X1, without.Y1), (with.X0, with.Y0, with.X1, with.Y1));
        Assert.DoesNotContain("<image", FloorPlanSvg.Render(FloorPlanReader.Read(doc), 0));     // and it is not in the SVG export either
    }

    [Fact]
    public void FileSavesAndReloadsWithTheBackground()
    {
        var (doc, editor) = NewDoc();
        editor.AddBackgroundImage(Page(doc), Picture(100, 100), new Pt(0, 0));
        var path = Path.Combine(Path.GetTempPath(), $"bg-{Guid.NewGuid():N}.draad");
        editor.Save(path);
        var back = FloorPlanReader.Read(DraadDocument.Load(path)).Pages[0].Elements[0];
        Assert.True(back.IsBackground);
        Assert.NotNull(back.Image);
        File.Delete(path);
    }
}
