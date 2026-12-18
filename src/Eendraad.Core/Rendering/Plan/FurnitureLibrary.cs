using Eendraad.Core.Rendering.Page;
using SkiaSharp;

namespace Eendraad.Core.Rendering.Plan;

/// <summary>One piece of furniture or a fixture for the floor plan, drawn top-down in a rectangle of <see cref="WidthMm"/> x <see cref="HeightMm"/>.</summary>
public sealed record FurnitureItem(string Id, string Name, string Category, double WidthMm, double HeightMm, Action<SKCanvas, FurnitureItem, FurniturePaints> Draw);

public sealed record FurniturePaints(SKPaint Line, SKPaint Thin, SKPaint Fill, SKPaint Soft);

/// <summary>
/// The built-in library of plan furniture. All shapes are drawn here from simple geometry (nothing is copied from other programs),
/// in the soft grey used for furniture on a situation plan. An item is added to a plan as a picture, the way the file format stores figures.
/// </summary>
public static class FurnitureLibrary
{
    public static readonly string[] Categories = ["Living", "Bedroom", "Bathroom", "Kitchen", "Other"];

    public static IReadOnlyList<FurnitureItem> All { get; } = Build();
    public static FurnitureItem? Find(string id) => All.FirstOrDefault(i => i.Id == id);

    private static FurnitureItem I(string id, string name, string cat, double w, double h, Action<SKCanvas, FurnitureItem, FurniturePaints> draw) => new(id, name, cat, w, h, draw);

    private static SKRect R(FurnitureItem f, float inset = 0) => new(inset, inset, (float)f.WidthMm - inset, (float)f.HeightMm - inset);

    private static void Box(SKCanvas c, FurniturePaints p, SKRect r, float radius = 0)
    {
        if (radius > 0) { c.DrawRoundRect(r, radius, radius, p.Fill); c.DrawRoundRect(r, radius, radius, p.Line); }
        else { c.DrawRect(r, p.Fill); c.DrawRect(r, p.Line); }
    }

    private static void Ellipse(SKCanvas c, FurniturePaints p, SKRect r) { c.DrawOval(r, p.Fill); c.DrawOval(r, p.Line); }

    private static void Pillow(SKCanvas c, FurniturePaints p, float x, float y, float w, float h) => Box(c, p, new SKRect(x, y, x + w, y + h), Math.Min(w, h) / 4);

    private static List<FurnitureItem> Build() =>
    [
        // ---------------------------------------------------------------- living
        I("sofa2", "Sofa 2-seat", "Living", 1800, 900, (c, f, p) =>
        {
            Box(c, p, R(f), 80);
            Box(c, p, new SKRect(0, 0, 1800, 220), 80);                              // back
            Box(c, p, new SKRect(0, 120, 180, 900), 80); Box(c, p, new SKRect(1620, 120, 1800, 900), 80);   // arms
            c.DrawLine(900, 230, 900, 880, p.Thin);                                  // cushion split
        }),
        I("sofa3", "Sofa 3-seat", "Living", 2200, 900, (c, f, p) =>
        {
            Box(c, p, R(f), 80); Box(c, p, new SKRect(0, 0, 2200, 220), 80);
            Box(c, p, new SKRect(0, 120, 180, 900), 80); Box(c, p, new SKRect(2020, 120, 2200, 900), 80);
            c.DrawLine(733, 230, 733, 880, p.Thin); c.DrawLine(1466, 230, 1466, 880, p.Thin);
        }),
        I("armchair", "Armchair", "Living", 850, 850, (c, f, p) =>
        {
            Box(c, p, R(f), 80); Box(c, p, new SKRect(0, 0, 850, 200), 80);
            Box(c, p, new SKRect(0, 100, 160, 850), 70); Box(c, p, new SKRect(690, 100, 850, 850), 70);
        }),
        I("coffee", "Coffee table", "Living", 1100, 600, (c, f, p) => { Box(c, p, R(f), 40); Box(c, p, R(f, 60), 20); }),
        I("dining", "Dining table", "Living", 1800, 900, (c, f, p) =>
        {
            Box(c, p, R(f), 40); Box(c, p, R(f, 70), 20);
        }),
        I("diningRound", "Round table", "Living", 1200, 1200, (c, f, p) => { Ellipse(c, p, R(f)); Ellipse(c, p, R(f, 90)); }),
        I("chair", "Chair", "Living", 450, 450, (c, f, p) => { Box(c, p, R(f), 40); Box(c, p, new SKRect(0, 0, 450, 90), 30); }),
        I("tvunit", "TV unit", "Living", 1600, 450, (c, f, p) =>
        {
            Box(c, p, R(f), 20);
            Box(c, p, new SKRect(500, 110, 1100, 160));                              // screen
        }),
        I("bookcase", "Bookcase", "Living", 1000, 300, (c, f, p) =>
        {
            Box(c, p, R(f)); for (var x = 250f; x < 1000; x += 250) c.DrawLine(x, 0, x, 300, p.Thin);
        }),

        // ---------------------------------------------------------------- bedroom
        I("bed1", "Single bed", "Bedroom", 900, 2000, (c, f, p) =>
        {
            Box(c, p, R(f), 40);
            Pillow(c, p, 130, 90, 640, 330);
            c.DrawLine(0, 620, 900, 620, p.Thin);                                    // fold of the duvet
        }),
        I("bed2", "Double bed", "Bedroom", 1600, 2000, (c, f, p) =>
        {
            Box(c, p, R(f), 40);
            Pillow(c, p, 130, 90, 600, 330); Pillow(c, p, 870, 90, 600, 330);
            c.DrawLine(0, 620, 1600, 620, p.Thin);
        }),
        I("bed2l", "Large bed", "Bedroom", 1800, 2000, (c, f, p) =>
        {
            Box(c, p, R(f), 40);
            Pillow(c, p, 150, 90, 680, 330); Pillow(c, p, 970, 90, 680, 330);
            c.DrawLine(0, 620, 1800, 620, p.Thin);
        }),
        I("cot", "Cot", "Bedroom", 700, 1300, (c, f, p) => { Box(c, p, R(f), 30); Box(c, p, R(f, 80), 20); }),
        I("wardrobe", "Wardrobe", "Bedroom", 1500, 600, (c, f, p) =>
        {
            Box(c, p, R(f)); c.DrawLine(750, 0, 750, 600, p.Thin);
            c.DrawLine(0, 0, 750, 600, p.Thin); c.DrawLine(750, 600, 1500, 0, p.Thin);      // door swing hints
        }),
        I("nightstand", "Bedside table", "Bedroom", 450, 400, (c, f, p) => { Box(c, p, R(f), 20); Box(c, p, R(f, 60), 10); }),
        I("dresser", "Dresser", "Bedroom", 1200, 500, (c, f, p) =>
        {
            Box(c, p, R(f), 20); c.DrawLine(400, 0, 400, 500, p.Thin); c.DrawLine(800, 0, 800, 500, p.Thin);
        }),
        I("desk", "Desk", "Bedroom", 1400, 700, (c, f, p) => { Box(c, p, R(f), 20); Box(c, p, new SKRect(1000, 0, 1400, 500)); }),

        // ---------------------------------------------------------------- bathroom
        I("bath", "Bath", "Bathroom", 1700, 750, (c, f, p) =>
        {
            Box(c, p, R(f), 90);
            Box(c, p, new SKRect(90, 80, 1610, 670), 250);                           // basin
            Ellipse(c, p, new SKRect(1500, 335, 1560, 415));                         // drain
        }),
        I("shower", "Shower", "Bathroom", 900, 900, (c, f, p) =>
        {
            Box(c, p, R(f), 20);
            c.DrawLine(0, 0, 900, 900, p.Thin); c.DrawLine(900, 0, 0, 900, p.Thin);
            Ellipse(c, p, new SKRect(400, 400, 500, 500));
        }),
        I("showerCorner", "Corner shower", "Bathroom", 900, 900, (c, f, p) =>
        {
            using var path = new SKPath(); path.MoveTo(0, 0); path.LineTo(900, 0); path.ArcTo(new SKRect(-900, -900, 900, 900), 0, 90, false); path.Close();
            c.DrawPath(path, p.Fill); c.DrawPath(path, p.Line);
            Ellipse(c, p, new SKRect(100, 100, 200, 200));
        }),
        I("toilet", "Toilet", "Bathroom", 400, 700, (c, f, p) =>
        {
            Box(c, p, new SKRect(40, 0, 360, 220), 30);                              // cistern
            using var bowl = new SKPath(); bowl.AddOval(new SKRect(20, 180, 380, 700));
            c.DrawPath(bowl, p.Fill); c.DrawPath(bowl, p.Line);
            Ellipse(c, p, new SKRect(90, 260, 310, 620));
        }),
        I("sink", "Sink", "Bathroom", 600, 450, (c, f, p) =>
        {
            Box(c, p, R(f), 80); Box(c, p, R(f, 70), 140);
            Ellipse(c, p, new SKRect(280, 190, 320, 230));
        }),
        I("sink2", "Double sink", "Bathroom", 1300, 500, (c, f, p) =>
        {
            Box(c, p, R(f), 60);
            Box(c, p, new SKRect(80, 70, 600, 430), 140); Box(c, p, new SKRect(700, 70, 1220, 430), 140);
        }),
        I("bidet", "Bidet", "Bathroom", 400, 600, (c, f, p) => { using var o = new SKPath(); o.AddOval(R(f)); c.DrawPath(o, p.Fill); c.DrawPath(o, p.Line); Ellipse(c, p, R(f, 80)); }),
        I("washer", "Washing machine", "Bathroom", 600, 650, (c, f, p) =>
        {
            Box(c, p, R(f), 30); Ellipse(c, p, new SKRect(110, 160, 490, 540)); Ellipse(c, p, new SKRect(180, 230, 420, 470));
        }),
        I("dryer", "Dryer", "Bathroom", 600, 650, (c, f, p) =>
        {
            Box(c, p, R(f), 30); Ellipse(c, p, new SKRect(110, 160, 490, 540));
            c.DrawLine(190, 280, 410, 280, p.Thin); c.DrawLine(190, 350, 410, 350, p.Thin);
        }),
        I("radiator", "Radiator", "Bathroom", 1000, 120, (c, f, p) =>
        {
            Box(c, p, R(f), 20); for (var x = 100f; x < 1000; x += 100) c.DrawLine(x, 10, x, 110, p.Thin);
        }),

        // ---------------------------------------------------------------- kitchen
        I("counter", "Counter", "Kitchen", 2400, 600, (c, f, p) => { Box(c, p, R(f)); for (var x = 600f; x < 2400; x += 600) c.DrawLine(x, 0, x, 600, p.Thin); }),
        I("hob", "Cooker", "Kitchen", 600, 600, (c, f, p) =>
        {
            Box(c, p, R(f), 20);
            foreach (var (x, y) in new[] { (170f, 170f), (430f, 170f), (170f, 430f), (430f, 430f) })
            { Ellipse(c, p, new SKRect(x - 85, y - 85, x + 85, y + 85)); Ellipse(c, p, new SKRect(x - 35, y - 35, x + 35, y + 35)); }
        }),
        I("sinkunit", "Kitchen sink", "Kitchen", 1200, 600, (c, f, p) =>
        {
            Box(c, p, R(f), 20);
            Box(c, p, new SKRect(70, 70, 560, 530), 50); Box(c, p, new SKRect(640, 70, 1130, 530), 50);
        }),
        I("fridge", "Fridge", "Kitchen", 600, 650, (c, f, p) =>
        {
            Box(c, p, R(f), 20); c.DrawLine(0, 420, 600, 420, p.Thin);
            c.DrawLine(540, 60, 540, 330, p.Line); c.DrawLine(540, 480, 540, 590, p.Line);
        }),
        I("dishwasher", "Dishwasher", "Kitchen", 600, 600, (c, f, p) =>
        {
            Box(c, p, R(f), 20); c.DrawLine(60, 90, 540, 90, p.Thin); Ellipse(c, p, new SKRect(220, 250, 380, 410));
        }),
        I("island", "Kitchen island", "Kitchen", 1800, 900, (c, f, p) => { Box(c, p, R(f), 30); Box(c, p, R(f, 70), 15); }),

        // ---------------------------------------------------------------- other
        I("stairs", "Stairs", "Other", 1000, 2800, (c, f, p) =>
        {
            Box(c, p, R(f));
            for (var y = 280f; y < 2800; y += 280) c.DrawLine(0, y, 1000, y, p.Thin);
            c.DrawLine(500, 2650, 500, 250, p.Line);                                 // direction of travel
            c.DrawLine(500, 250, 400, 400, p.Line); c.DrawLine(500, 250, 600, 400, p.Line);
        }),
        I("stairsTurn", "Stairs (turn)", "Other", 1800, 1800, (c, f, p) =>
        {
            Box(c, p, R(f));
            for (var y = 300f; y < 1800; y += 300) c.DrawLine(0, y, 900, y, p.Thin);
            for (var x = 900f; x < 1800; x += 300) c.DrawLine(x, 0, x, 900, p.Thin);
            c.DrawLine(900, 0, 900, 1800, p.Thin);
        }),
        I("fireplace", "Fireplace", "Other", 1200, 450, (c, f, p) => { Box(c, p, R(f)); Box(c, p, new SKRect(250, 120, 950, 450)); }),
        I("plant", "Plant", "Other", 500, 500, (c, f, p) =>
        {
            Ellipse(c, p, R(f));
            for (var a = 0; a < 360; a += 60) { var r = a * Math.PI / 180; c.DrawLine(250, 250, 250 + (float)Math.Cos(r) * 200, 250 + (float)Math.Sin(r) * 200, p.Thin); }
        }),
        I("rug", "Rug", "Other", 2000, 1400, (c, f, p) => { Box(c, p, R(f), 30); Box(c, p, R(f, 80), 15); }),
    ];

    /// <summary>Renders the item to a transparent PNG at <paramref name="pxPerMm"/> pixels per millimetre.</summary>
    public static byte[] RenderPng(FurnitureItem item, double pxPerMm = 0.4)
    {
        var w = Math.Max(8, (int)Math.Ceiling(item.WidthMm * pxPerMm)); var h = Math.Max(8, (int)Math.Ceiling(item.HeightMm * pxPerMm));
        using var bmp = new SKBitmap(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        DrawFitted(canvas, item, w, h);
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>A small preview (for the palette), fitted into <paramref name="width"/> x <paramref name="height"/> pixels.</summary>
    public static byte[] Thumbnail(FurnitureItem item, int width, int height)
    {
        using var bmp = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(bmp);
        canvas.Clear(SKColors.Transparent);
        var k = Math.Min((width - 6) / item.WidthMm, (height - 6) / item.HeightMm);
        canvas.Translate((float)((width - item.WidthMm * k) / 2), (float)((height - item.HeightMm * k) / 2));
        canvas.Scale((float)k);
        DrawShape(canvas, item, strokeMm: (float)(1.2 / k));
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    private static void DrawFitted(SKCanvas c, FurnitureItem item, int w, int h)
    {
        c.Scale((float)(w / item.WidthMm), (float)(h / item.HeightMm));
        DrawShape(c, item, strokeMm: 20);
    }

    private static void DrawShape(SKCanvas c, FurnitureItem item, float strokeMm)
    {
        var grey = new SKColor(0x8A, 0x8A, 0x8A);
        using var line = new SKPaint { Color = grey, Style = SKPaintStyle.Stroke, StrokeWidth = strokeMm, IsAntialias = true, StrokeJoin = SKStrokeJoin.Round, StrokeCap = SKStrokeCap.Round };
        using var thin = new SKPaint { Color = grey, Style = SKPaintStyle.Stroke, StrokeWidth = strokeMm * 0.6f, IsAntialias = true };
        using var fill = new SKPaint { Color = new SKColor(0xFA, 0xFA, 0xFA), Style = SKPaintStyle.Fill, IsAntialias = true };
        using var soft = new SKPaint { Color = new SKColor(0xE4, 0xE4, 0xE4), Style = SKPaintStyle.Fill, IsAntialias = true };
        // keep the outer stroke inside the picture
        c.Save();
        c.Translate(strokeMm / 2, strokeMm / 2);
        c.Scale((float)((item.WidthMm - strokeMm) / item.WidthMm), (float)((item.HeightMm - strokeMm) / item.HeightMm));
        item.Draw(c, item, new FurniturePaints(line, thin, fill, soft));
        c.Restore();
    }

    /// <summary>A contact sheet of the whole library (for documentation and checking).</summary>
    public static byte[] RenderSheetPng()
    {
        const int cols = 6, cell = 150, label = 18;
        var rows = (All.Count + cols - 1) / cols;
        using var bmp = new SKBitmap(cols * cell, rows * (cell + label), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.White);
        using var font = Fonts.Create(Fonts.Regular, 11);
        using var ink = new SKPaint { Color = new SKColor(0x55, 0x55, 0x60), IsAntialias = true };
        for (var i = 0; i < All.Count; i++)
        {
            using var thumb = SKBitmap.Decode(Thumbnail(All[i], cell - 10, cell - 10));
            int x = i % cols * cell, y = i / cols * (cell + label);
            c.DrawBitmap(thumb, x + 5, y + 2);
            c.DrawText(All[i].Name, x + 8, y + cell + 10, font, ink);
        }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }
}
