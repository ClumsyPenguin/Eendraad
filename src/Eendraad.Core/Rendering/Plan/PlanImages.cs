using SkiaSharp;

namespace Eendraad.Core.Rendering.Plan;

/// <summary>Turns a picture in any common format into the PNG the file stores, at a size that keeps the document reasonable.</summary>
public static class PlanImages
{
    /// <summary>The longer side, in pixels, that an imported picture is reduced to.</summary>
    public const int MaxSide = 2400;

    /// <returns>The PNG bytes and the size in pixels.</returns>
    /// <exception cref="InvalidDataException">The bytes are not a picture this program can read.</exception>
    public static (byte[] Png, int Width, int Height) Prepare(byte[] image, int maxSide = MaxSide)
    {
        // depending on the Skia version, bytes that are not a picture give null or an exception
        SKBitmap? decoded;
        try { decoded = SKBitmap.Decode(image); }
        catch (ArgumentException) { decoded = null; }
        using var source = decoded ?? throw new InvalidDataException("This is not an image file that can be read (use PNG or JPG).");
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
            using var img = SKImage.FromBitmap(bitmap);
            return (img.Encode(SKEncodedImageFormat.Png, 100).ToArray(), bitmap.Width, bitmap.Height);
        }
        finally { scaled?.Dispose(); }
    }
}
