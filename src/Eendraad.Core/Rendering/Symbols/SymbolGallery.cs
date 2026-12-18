using Eendraad.Core.Rendering.Page;
using SkiaSharp;

namespace Eendraad.Core.Rendering.Symbols;

/// <summary>One ready-made symbol: a node kind with the attributes that give this variant.</summary>
public sealed record SymbolVariant(string Title, string Kind, IReadOnlyDictionary<string, string> Attributes);

/// <summary>The catalogue of symbol variants, as a contact sheet and as thumbnails, rendered by the real drawing code.</summary>
public static class SymbolGallery
{
    static SymbolVariant E(string title, string kind, params (string, string)[] attrs) => new(title, kind, attrs.ToDictionary(a => a.Item1, a => a.Item2));

    /// <summary>Every variant the palette offers.</summary>
    public static IReadOnlyList<SymbolVariant> All => Entries;

    static readonly SymbolVariant[] Entries =
    [
        E("Socket", "Contactdoos"), E("Socket x2", "Contactdoos", ("Aantal", "Twee")), E("Socket x3", "Contactdoos", ("Aantal", "Drie")),
        E("Socket x6", "Contactdoos", ("Aantal", "Zes")), E("Splash-proof socket", "Contactdoos", ("HalfWaterdicht", "Ja")),
        E("Socket + switch", "Contactdoos", ("IngebouwdeSchakelaar", "Dubbelpolig")), E("Shaver socket", "Contactdoos", ("IngebouwdeTransformator", "Ja")),
        E("Switch", "Schakelaar"), E("Two-way", "Schakelaar", ("Type", "Wissel")), E("Cross (4-way)", "Schakelaar", ("Type", "Kruis")),
        E("Double switch", "Schakelaar", ("Type", "DubbeleAansteking")), E("Double two-way", "Schakelaar", ("Type", "DubbeleWissel")),
        E("Dimmer", "Schakelaar", ("Dimmer", "Ja")), E("Pull switch", "Schakelaar", ("Trekschakelaar", "Ja")),
        E("Switch + indicator", "Schakelaar", ("Verklikkerlamp", "Ja")),
        E("Delayed switch", "Schakelaar", ("VertraagdeOpening", "Ja")), E("Switch + signal lamp", "Schakelaar", ("Signalisatielamp", "Ja")), E("Double-pole switch", "Schakelaar", ("AantalPolen", "Dubbelpolig")),
        E("Light point", "Lichtpunt"), E("Wall light", "Lichtpunt", ("Wandverlichting", "Ja")), E("Spot", "Lichtpunt", ("Type", "Spot")),
        E("LED", "Lichtpunt", ("Type", "LED")), E("Fluorescent (TL)", "Lichtpunt", ("Type", "TL")), E("Lights x3", "Lichtpunt", ("Aantal", "3")),
        E("Light + switch", "Lichtpunt", ("IngebouwdeSchakelaar", "Ja")), E("Emergency light", "Lichtpunt", ("NoodverlivhtingType", "Centraal")),
        E("Emergency (stand-alone)", "Lichtpunt", ("NoodverlivhtingType", "Decentraal")),
        E("Motor", "Motor"), E("Cooker", "Toestel", ("Type", "Kookfornuis")), E("Oven", "Toestel", ("Type", "ElektrischeOven")),
        E("Microwave", "Toestel", ("Type", "Microgolfoven")), E("Fridge", "Toestel", ("Type", "Koelkast")),
        E("Dishwasher", "Toestel", ("Type", "Vaatwasmachine")), E("Dryer", "Toestel", ("Type", "Droogkast")), E("Freezer", "Toestel", ("Type", "Diepvriezer")), E("Washing machine", "Toestel", ("Type", "Wasmachine")),
        E("EV charger", "Toestel", ("Type", "LaadpuntAuto")), E("Other appliance", "Toestel", ("Type", "Ventilator")),
        E("Push button", "Drukknop"), E("Button + lamp", "Drukknop", ("Verklikkerlamp", "Ja")), E("Guarded button", "Drukknop", ("Afgeschermd", "Ja")),
        E("Bell", "Geluidsbron", ("Type", "Bel")), E("Buzzer", "Geluidsbron", ("Type", "Zoemer")), E("Horn", "Geluidsbron", ("Type", "Hoorn")),
        E("Siren", "Geluidsbron", ("Type", "Sirene")),
        E("Junction box", "Aftakkast"), E("Connection box", "Aansluitklem"),
        E("Heater", "Verwarmingstoestel"), E("Storage heater", "Verwarmingstoestel", ("Accumulatie", "Ja")),
        E("Storage heater + fan", "Verwarmingstoestel", ("Accumulatie", "Ja"), ("Ventilator", "Ja")),
        E("Boiler", "Boiler"), E("Storage boiler", "Boiler", ("Accumulatie", "Ja")),
        E("Motion sensor", "Bewegingsdetector"), E("Key switch", "Slot"), E("Time lock", "Slot", ("Type", "Tijdslot")),
        E("Ballast", "Voorschakelapparaat"), E("Fuse", "Smeltveiligheid", ("Type", "gG"), ("NominaleStroomsterkte", "16")), E("Transformer", "Transformator"),
        E("Solar panel", "Zonnepaneel"), E("Domotics module", "DomoticaModule"), E("Meter", "Teller"),
    ];

    public static int Count => Entries.Length;

    /// <summary>Renders the sheet as PNG bytes.</summary>
    public static byte[] RenderPng(float pixelsPerPoint = 2.5f)
    {
        const int cols = 5, cellW = 150, cellH = 78, margin = 12;
        var rows = (Entries.Length + cols - 1) / cols;
        var w = cols * cellW + margin * 2; var h = rows * cellH + margin * 2;
        var regular = Fonts.Regular;
        var bold = Fonts.Bold;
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
            var node = new DiagramNode { Kind = e.Kind, Id = "g" + i, Attributes = e.Attributes.ToDictionary(a => a.Key, a => a.Value) };
            c.Save();
            c.ClipRect(new SKRect(ox + 3, oy + 3, ox + cellW - 3, oy + cellH - 3));
            ItemSymbols.DrawItem(c, cx, node, ox + 22, oy + 30);
            c.Restore();
            c.DrawText(e.Title, ox + 8, oy + cellH - 10, caption, ink);
        }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>A small preview PNG of one variant, <paramref name="width"/> x <paramref name="height"/> pixels at the given scale.</summary>
    public static byte[] Thumbnail(SymbolVariant v, int width = 76, int height = 40, float scale = 2f)
    {
        var cx = new Ctx(Fonts.Regular, Fonts.Bold);
        using var bmp = new SKBitmap((int)(width * scale), (int)(height * scale), SKColorType.Rgba8888, SKAlphaType.Premul);
        using var c = new SKCanvas(bmp);
        c.Clear(SKColors.Transparent);
        c.Scale(scale);
        var node = new DiagramNode { Kind = v.Kind, Id = "t", Attributes = v.Attributes.ToDictionary(a => a.Key, a => a.Value) };
        // measure first so the symbol can be centred and, when wide, shrunk to fit
        var end = ItemSymbols.DrawItem(new SKCanvas(new SKBitmap(1, 1)), cx, node, 0, 0);
        var k = Math.Min(1f, (width - 6) / Math.Max(end, 1f));
        c.Translate((width - end * k) / 2, height / 2f);
        c.Scale(k);
        ItemSymbols.DrawItem(c, cx, node, 0, 0);
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }
}
