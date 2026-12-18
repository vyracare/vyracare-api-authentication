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
            using var oriented = Orient(resized, codec.EncodedOrigin);
            using var image = SKImage.FromBitmap(oriented);
            using var output = image.Encode(SKEncodedImageFormat.Png, 100);
            return "data:image/png;base64," + Convert.ToBase64String(output.ToArray());
        }
        catch (Exception ex) when (ex is FormatException or NotSupportedException or ArgumentException) { return null; }
    }

    // EXIF orientation is applied after resizing, before metadata is discarded.
    public static SKBitmap Orient(SKBitmap source, SKEncodedOrigin origin)
    {
        var width = source.Width;
        var height = source.Height;
        var swapsDimensions = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(swapsDimensions ? height : width, swapsDimensions ? width : height);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var (targetX, targetY) = origin switch
            {
                SKEncodedOrigin.TopRight => (width - 1 - x, y),
                SKEncodedOrigin.BottomRight => (width - 1 - x, height - 1 - y),
                SKEncodedOrigin.BottomLeft => (x, height - 1 - y),
                SKEncodedOrigin.LeftTop => (y, x),
                SKEncodedOrigin.RightTop => (height - 1 - y, x),
                SKEncodedOrigin.RightBottom => (height - 1 - y, width - 1 - x),
                SKEncodedOrigin.LeftBottom => (y, width - 1 - x),
                _ => (x, y)
            };
            result.SetPixel(targetX, targetY, source.GetPixel(x, y));
        }
        return result;
    }
}
