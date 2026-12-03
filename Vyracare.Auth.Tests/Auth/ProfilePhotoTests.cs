using SkiaSharp;
using Vyracare.Auth.Features.Auth.Self;

namespace Vyracare.Auth.Tests.Auth;

public sealed class ProfilePhotoTests
{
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
