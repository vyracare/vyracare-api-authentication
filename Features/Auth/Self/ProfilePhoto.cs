using SkiaSharp;

namespace Vyracare.Auth.Features.Auth.Self;

public sealed record ProfilePhotoRequest(string ContentType, string Base64);

public static class ProfilePhoto
{
    public const int MaxBytes = 512 * 1024;

    public static string? Normalize(ProfilePhotoRequest request)
    {
        if (request.ContentType is not ("image/jpeg" or "image/png") || string.IsNullOrEmpty(request.Base64) || request.Base64.Length > ((MaxBytes + 2) / 3 * 4)) return null;
        try
        {
            var bytes = Convert.FromBase64String(request.Base64);
            if (bytes.Length == 0 || bytes.Length > MaxBytes) return null;
            using var data = SKData.CreateCopy(bytes);
            using var codec = SKCodec.Create(data);
            if (codec is null || codec.Info.Width < 1 || codec.Info.Height < 1 || codec.Info.Width > 2048 || codec.Info.Height > 2048) return null;
            if ((request.ContentType == "image/jpeg" && codec.EncodedFormat != SKEncodedImageFormat.Jpeg) ||
                (request.ContentType == "image/png" && codec.EncodedFormat != SKEncodedImageFormat.Png)) return null;
            using var bitmap = new SKBitmap(codec.Info);
            if (codec.GetPixels(bitmap.Info, bitmap.GetPixels()) != SKCodecResult.Success) return null;
            var scale = Math.Min(1d, 256d / Math.Max(bitmap.Width, bitmap.Height));
            using var resized = bitmap.Resize(new SKImageInfo(Math.Max(1, (int)(bitmap.Width * scale)), Math.Max(1, (int)(bitmap.Height * scale))), new SKSamplingOptions(SKFilterMode.Linear));
            if (resized is null) return null;
            using var image = SKImage.FromBitmap(resized);
            using var output = image.Encode(SKEncodedImageFormat.Png, 100);
            return "data:image/png;base64," + Convert.ToBase64String(output.ToArray());
        }
        catch (Exception ex) when (ex is FormatException or NotSupportedException or ArgumentException) { return null; }
    }
}
