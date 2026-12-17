using SkiaSharp;

namespace Eendraad.Core.Rendering;

internal sealed class Ctx(SKTypeface regular, SKTypeface bold)
{
    public readonly SKTypeface Regular = regular, Bold = bold;
    public SKPaint Stroke(float w = 1f) => new() { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = w, IsAntialias = true, StrokeCap = SKStrokeCap.Butt };
    public SKPaint Fill() => new() { Color = SKColors.Black, Style = SKPaintStyle.Fill, IsAntialias = true };
    public SKPaint White() => new() { Color = SKColors.White, Style = SKPaintStyle.Fill };
    public SKFont Font(float size, bool bold = false) => new(bold ? Bold : Regular, size);
}
