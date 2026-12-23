using SkiaSharp;

namespace Eendraad.Core.Rendering.Plan;

/// <summary>Turns a picture in any common format into the PNG the file stores, at a size that keeps the document reasonable.</summary>
public static class PlanImages
{
    /// <summary>The longer side, in pixels, that an imported picture is reduced to.</summary>
    public const int MaxSide = 2400;

    /// <returns>The PNG bytes and the size in pixels, the right way up.</returns>
    /// <exception cref="InvalidDataException">The bytes are not a picture this program can read.</exception>
    public static (byte[] Png, int Width, int Height) Prepare(byte[] image, int maxSide = MaxSide)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);             // null when the bytes are not a picture
        using var source = (codec == null ? null : SKBitmap.Decode(codec)) ?? throw new InvalidDataException("This is not an image file that can be read (use PNG or JPG).");
        var bitmap = source;
        SKBitmap? scaled = null;
        try
        {
            var longest = Math.Max(source.Width, source.Height);
            if (longest > maxSide)
            {
                var k = (double)maxSide / longest;
                scaled = source.Resize(new SKImageInfo(Math.Max(1, (int)(source.Width * k)), Math.Max(1, (int)(source.Height * k))), SKSamplingOptions.Default);
                if (scaled != null) bitmap = scaled;
            }
            // a phone stores a photo as the sensor saw it and notes (EXIF) how to turn it; the PNG has no such note
            using var turned = codec!.EncodedOrigin == SKEncodedOrigin.TopLeft ? null : Upright(bitmap, codec.EncodedOrigin);
            var result = turned ?? bitmap;
            using var img = SKImage.FromBitmap(result);
            return (img.Encode(SKEncodedImageFormat.Png, 100).ToArray(), result.Width, result.Height);
        }
        finally { scaled?.Dispose(); }
    }

    /// <summary>A copy of the picture with its EXIF orientation applied to the pixels.</summary>
    static SKBitmap Upright(SKBitmap stored, SKEncodedOrigin origin)
    {
        // the last four orientations lie on their side, so width and height change places
        var (w, h) = origin >= SKEncodedOrigin.LeftTop ? (stored.Height, stored.Width) : (stored.Width, stored.Height);
        var matrix = origin switch                  // (scaleX, skewX, transX, skewY, scaleY, transY, 0, 0, 1)
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, w, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, w, -1, 0, h, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, h, 0, 0, 1),
            _ => SKMatrix.Identity,
        };
        var upright = new SKBitmap(new SKImageInfo(w, h, SKImageInfo.PlatformColorType, stored.AlphaType, stored.ColorSpace));
        using var canvas = new SKCanvas(upright);
        using var img = SKImage.FromBitmap(stored);
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(matrix);
        canvas.DrawImage(img, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));     // whole pixels move to whole pixels
        return upright;
    }
}
