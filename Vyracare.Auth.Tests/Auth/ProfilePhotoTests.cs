using SkiaSharp;
using Vyracare.Auth.Features.Auth.Self;

namespace Vyracare.Auth.Tests.Auth;

public sealed class ProfilePhotoTests
{
    [Theory]
    [InlineData(SKEncodedOrigin.TopLeft, 0, 0, 2, 3)]
    [InlineData(SKEncodedOrigin.TopRight, 1, 0, 2, 3)]
    [InlineData(SKEncodedOrigin.BottomRight, 1, 2, 2, 3)]
    [InlineData(SKEncodedOrigin.BottomLeft, 0, 2, 2, 3)]
    [InlineData(SKEncodedOrigin.LeftTop, 0, 0, 3, 2)]
    [InlineData(SKEncodedOrigin.RightTop, 2, 0, 3, 2)]
    [InlineData(SKEncodedOrigin.RightBottom, 2, 1, 3, 2)]
    [InlineData(SKEncodedOrigin.LeftBottom, 0, 1, 3, 2)]
    public void AppliesEveryExifOrientation(SKEncodedOrigin origin, int x, int y, int width, int height)
    {
        using var bitmap = new SKBitmap(2, 3);
        bitmap.Erase(SKColors.White);
        bitmap.SetPixel(0, 0, SKColors.Red);
        using var result = ProfilePhoto.Orient(bitmap, origin);
        Assert.Equal(width, result.Width);
        Assert.Equal(height, result.Height);
        Assert.Equal(SKColors.Red, result.GetPixel(x, y));
    }

    [Fact]
    public void NormalizationHonorsJpegExifOrientation()
    {
        using var bitmap = new SKBitmap(2, 3);
        bitmap.Erase(SKColors.Red);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Jpeg, 95);
        var jpeg = encoded.ToArray();
        var exif = Convert.FromHexString("FFE1002245786966000049492A0008000000010012010300010000000600000000000000");
        var tagged = jpeg[..2].Concat(exif).Concat(jpeg[2..]).ToArray();
        using var codec = SKCodec.Create(SKData.CreateCopy(tagged));
        Assert.Equal(SKEncodedOrigin.RightTop, codec.EncodedOrigin);
        var normalized = ProfilePhoto.Normalize(new("image/jpeg", Convert.ToBase64String(tagged)));
        Assert.NotNull(normalized);
        using var output = SKBitmap.Decode(Convert.FromBase64String(normalized.Split(',')[1]));
        Assert.Equal(3, output.Width);
        Assert.Equal(2, output.Height);
    }

    [Fact]
    public void NormalizesRealPngAndRejectsInvalidOrMismatchedData()
    {
        using var bitmap = new SKBitmap(2, 2);
        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
        var data = Convert.ToBase64String(encoded.ToArray());
        Assert.StartsWith("data:image/png;base64,", ProfilePhoto.Normalize(new("image/png", data)));
        Assert.Null(ProfilePhoto.Normalize(new("image/jpeg", data)));
        Assert.Null(ProfilePhoto.Normalize(new("image/png", Convert.ToBase64String([1, 2, 3]))));
        Assert.Null(ProfilePhoto.Normalize(new("image/png", new string('a', 800000))));
    }
}
