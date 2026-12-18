using SkiaSharp;

namespace Eendraad.Core.Rendering;

/// <summary>A contact sheet of every symbol the schema can draw, rendered by the real drawing code.</summary>
public static class SymbolGallery
{
    sealed record Entry(string Title, string Kind, (string, string)[] Attrs);

    static Entry E(string title, string kind, params (string, string)[] attrs) => new(title, kind, attrs);

    static readonly Entry[] Entries =
    [
        E("Socket", "Contactdoos"), E("Socket x2", "Contactdoos", ("Aantal", "Twee")), E("Socket x3", "Contactdoos", ("Aantal", "Drie")),
        E("Socket x6", "Contactdoos", ("Aantal", "Zes")), E("Splash-proof socket", "Contactdoos", ("HalfWaterdicht", "Ja")),
        E("Switch", "Schakelaar"), E("Two-way", "Schakelaar", ("Type", "Wissel")), E("Cross (4-way)", "Schakelaar", ("Type", "Kruis")),
        E("Double switch", "Schakelaar", ("Type", "DubbeleAansteking")), E("Double two-way", "Schakelaar", ("Type", "DubbeleWissel")),
        E("Dimmer", "Schakelaar", ("Dimmer", "Ja")), E("Pull switch", "Schakelaar", ("Trekschakelaar", "Ja")),
        E("Switch + indicator", "Schakelaar", ("Verklikkerlamp", "Ja")), E("Double-pole switch", "Schakelaar", ("AantalPolen", "Dubbelpolig")),
        E("Light point", "Lichtpunt"), E("Wall light", "Lichtpunt", ("Wandverlichting", "Ja")), E("Spot", "Lichtpunt", ("Type", "Spot")),
        E("LED", "Lichtpunt", ("Type", "LED")), E("Fluorescent (TL)", "Lichtpunt", ("Type", "TL")), E("Lights x3", "Lichtpunt", ("Aantal", "3")),
        E("Motor", "Motor"), E("Cooker", "Toestel", ("Type", "Kookfornuis")), E("Oven", "Toestel", ("Type", "ElektrischeOven")),
        E("Microwave", "Toestel", ("Type", "Microgolfoven")), E("Fridge", "Toestel", ("Type", "Koelkast")),
        E("Dishwasher", "Toestel", ("Type", "Vaatwasmachine")), E("Washing machine", "Toestel", ("Type", "Wasmachine")),
        E("EV charger", "Toestel", ("Type", "LaadpuntAuto")), E("Other appliance", "Toestel", ("Type", "Ventilator")),
        E("Solar panel", "Zonnepaneel"), E("Domotics module", "DomoticaModule"), E("Meter", "Teller"),
    ];

    public static int Count => Entries.Length;

    /// <summary>Renders the sheet as PNG bytes.</summary>
    public static byte[] RenderPng(float pixelsPerPoint = 2.5f)
    {
        const int cols = 5, cellW = 150, cellH = 78, margin = 12;
        var rows = (Entries.Length + cols - 1) / cols;
        var w = cols * cellW + margin * 2; var h = rows * cellH + margin * 2;
        var regular = SKTypeface.FromFamilyName("Helvetica") ?? SKTypeface.Default;
        var bold = SKTypeface.FromFamilyName("Helvetica", SKFontStyle.Bold) ?? SKTypeface.Default;
        var cx = new Ctx(regular, bold);
        using var bmp = new SKBitmap((int)(w * pixelsPerPoint), (int)(h * pixelsPerPoint));
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.White);
        c.Scale(pixelsPerPoint);
        using var grid = new SKPaint { Color = new SKColor(0xE2, 0xE2, 0xE8), Style = SKPaintStyle.Stroke, StrokeWidth = 0.6f };
        using var caption = new SKFont(regular, 7f);
        using var ink = new SKPaint { Color = new SKColor(0x55, 0x55, 0x60), IsAntialias = true };
        for (var i = 0; i < Entries.Length; i++)
        {
            var e = Entries[i];
            float ox = margin + i % cols * cellW, oy = margin + i / cols * cellH;
            c.DrawRect(new SKRect(ox + 2, oy + 2, ox + cellW - 2, oy + cellH - 2), grid);
            var node = new DiagramNode { Kind = e.Kind, Id = "g" + i, Attributes = e.Attrs.ToDictionary(a => a.Item1, a => a.Item2) };
            c.Save();
            c.ClipRect(new SKRect(ox + 3, oy + 3, ox + cellW - 3, oy + cellH - 3));
            ItemSymbols.DrawItem(c, cx, node, ox + 22, oy + 30);
            c.Restore();
            c.DrawText(e.Title, ox + 8, oy + cellH - 10, caption, ink);
        }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }
}
