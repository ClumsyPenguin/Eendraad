using Eendraad.Core.Import;
using SkiaSharp;

namespace Eendraad.Tests.Import;

public class ImportFileTests
{
    /// <summary>A picture that is red on the left and blue on the right.</summary>
    static byte[] Jpeg(int w, int h)
    {
        using var bmp = new SKBitmap(w, h);
        using (var c = new SKCanvas(bmp))
        {
            c.Clear(SKColors.Blue);
            using var red = new SKPaint { Color = SKColors.Red };
            c.DrawRect(0, 0, w / 2f, h, red);
        }
        using var img = SKImage.FromBitmap(bmp);
        return img.Encode(SKEncodedImageFormat.Jpeg, 95).ToArray();
    }

    /// <summary>Adds the note a phone leaves about how it was held (an EXIF block with only the orientation).</summary>
    static byte[] Held(byte[] jpeg, byte orientation)
    {
        byte[] exif = [0xFF, 0xE1, 0, 34, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0, (byte)'M', (byte)'M', 0, 42, 0, 0, 0, 8,
            0, 1, 0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0, 0, 0, 0, 0];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }

    [Theory]
    [InlineData(1, 200, 100, 20, 50)]
    [InlineData(3, 200, 100, 180, 50)]     // upside down: the red side ends on the right
    [InlineData(6, 100, 200, 50, 20)]      // turned a quarter clockwise: the left side ends on top
    [InlineData(8, 100, 200, 50, 180)]     // turned a quarter the other way: it ends at the bottom
    public void APhonePhotoIsTurnedUpright(int orientation, int width, int height, int redX, int redY)
    {
        var file = ImportFile.From("p.jpg", Held(Jpeg(200, 100), (byte)orientation));
        using var result = SKBitmap.Decode(file.Bytes);
        Assert.Equal((width, height), (result.Width, result.Height));
        var red = result.GetPixel(redX, redY);
        var other = result.GetPixel(width - 1 - redX, height - 1 - redY);
        Assert.True(red.Red > 200 && red.Blue < 60, $"expected red, got {red}");
        Assert.True(other.Blue > 200 && other.Red < 60, $"expected blue, got {other}");
    }

    [Fact]
    public void ABigPhotoIsReducedAPdfIsLeftAloneAndAnythingElseIsRefused()
    {
        using var big = SKBitmap.Decode(ImportFile.From("p.jpg", Jpeg(4000, 3000)).Bytes);
        Assert.Equal((2400, 1800), (big.Width, big.Height));
        var pdf = "%PDF-1.4 x"u8.ToArray();
        Assert.Equal(pdf, ImportFile.From("p.pdf", pdf).Bytes);
        Assert.True(ImportFile.From("p.pdf", pdf).IsPdf);
        Assert.Throws<InvalidDataException>(() => ImportFile.From("p.txt", "hello"u8.ToArray()));
    }
}
