using Eendraad.Core.Rendering.Plan;
using SkiaSharp;

namespace Eendraad.Core.Import;

/// <summary>A photo or PDF the user chose to import.</summary>
public sealed record ImportFile(string Name, byte[] Bytes, string MediaType)
{
    public const string Pdf = "application/pdf";
    public bool IsPdf => MediaType == Pdf;

    /// <summary>
    /// Reads a chosen file: a PDF stays as it is; a photo is turned upright (phones store how the camera was held beside the picture)
    /// and reduced, so what the reader gets is what the user sees next to the result.
    /// </summary>
    /// <exception cref="InvalidDataException">The bytes are neither a PDF nor a picture this program can read.</exception>
    public static ImportFile From(string name, byte[] bytes) =>
        PdfImport.IsPdf(bytes) ? new(name, bytes, Pdf) : new(name, Upright(bytes), "image/jpeg");

    internal static byte[] Upright(byte[] photo, int maxSide = PlanImages.MaxSide)
    {
        using var data = SKData.CreateCopy(photo);
        using var codec = SKCodec.Create(data);
        using var picture = codec == null ? null : SKBitmap.Decode(codec);
        if (codec == null || picture == null) throw new InvalidDataException("This is not a photo or PDF that can be read (use JPG, PNG or PDF).");

        var degrees = codec.EncodedOrigin switch
        {
            SKEncodedOrigin.BottomRight => 180, SKEncodedOrigin.RightTop => 90, SKEncodedOrigin.LeftBottom => 270, _ => 0,
        };
        float w = picture.Width, h = picture.Height, k = Math.Min(1f, maxSide / Math.Max(w, h));
        var sideways = degrees is 90 or 270;
        using var turned = new SKBitmap(Math.Max(1, (int)((sideways ? h : w) * k)), Math.Max(1, (int)((sideways ? w : h) * k)));
        using (var canvas = new SKCanvas(turned))
        {
            canvas.Clear(SKColors.White);
            canvas.Scale(k);
            if (degrees == 90) canvas.Translate(h, 0);
            else if (degrees == 180) canvas.Translate(w, h);
            else if (degrees == 270) canvas.Translate(0, w);
            canvas.RotateDegrees(degrees);
            using var source = SKImage.FromBitmap(picture);
            canvas.DrawImage(source, 0, 0, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
        using var result = SKImage.FromBitmap(turned);
        return result.Encode(SKEncodedImageFormat.Jpeg, 88).ToArray();
    }
}
