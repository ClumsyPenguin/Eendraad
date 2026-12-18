using SkiaSharp;

namespace Eendraad.Core.Rendering.Page;

internal sealed class Ctx(SKTypeface regular, SKTypeface bold)
{
    private readonly SKTypeface _regular = regular;
    public readonly SKTypeface Bold = bold;
    public static SKPaint Stroke(float w = 1f) => new() { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = w, IsAntialias = true, StrokeCap = SKStrokeCap.Butt };
    public static SKPaint Fill() => new() { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true };
    public static SKPaint White() => new() { Color = SKColors.White, Style = SKPaintStyle.Fill };
    public SKFont Font(float size, bool bold = false) => Fonts.Create(bold ? Bold : _regular, size);
}
