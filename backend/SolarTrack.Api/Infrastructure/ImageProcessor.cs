using System.Security.Cryptography;
using SkiaSharp;

namespace SolarTrack.Api.Infrastructure;

public record ProcessedImage(byte[] Bytes, string ContentType, string Extension, string Sha256);

public interface IImageProcessor
{
    /// <summary>
    /// Checks that the bytes really are a JPEG or PNG (by content, not by name), re-encodes the image
    /// (which removes hidden metadata such as GPS in EXIF) and returns the stored bytes with their SHA-256.
    /// </summary>
    Task<ProcessedImage> ProcessAsync(byte[] raw, bool asPng, int maxBytes);
}

public class ImageProcessor : IImageProcessor
{
    private const int MaxSide = 2560;
    private const long MaxPixels = 60_000_000;

    public Task<ProcessedImage> ProcessAsync(byte[] raw, bool asPng, int maxBytes)
    {
        if (raw.Length == 0)
            throw new ApiException(400, "EMPTY_FILE", "The uploaded file is empty.");
        if (raw.Length > maxBytes)
            throw new ApiException(413, "PAYLOAD_TOO_LARGE", "Photos and signatures must be 10 MB or smaller.");
        if (!LooksLikeJpeg(raw) && !LooksLikePng(raw))
            throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "Only JPEG or PNG images are accepted.");

        try
        {
            using var bitmap = SKBitmap.Decode(raw);
            if (bitmap == null)
                throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "The file is not a valid JPEG or PNG image.");
            if ((long)bitmap.Width * bitmap.Height > MaxPixels)
                throw new ApiException(413, "PAYLOAD_TOO_LARGE", "The image has too many pixels.");

            using var resized = ResizeIfNeeded(bitmap);
            using var image = SKImage.FromBitmap(resized);
            using var encoded = image.Encode(
                asPng ? SKEncodedImageFormat.Png : SKEncodedImageFormat.Jpeg,
                asPng ? 100 : 85);
            if (encoded == null)
                throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "The file could not be re-encoded.");

            var bytes = encoded.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            var result = asPng
                ? new ProcessedImage(bytes, "image/png", ".png", hash)
                : new ProcessedImage(bytes, "image/jpeg", ".jpg", hash);
            return Task.FromResult(result);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "The file is not a valid JPEG or PNG image.");
        }
    }

    private static SKBitmap ResizeIfNeeded(SKBitmap bitmap)
    {
        if (bitmap.Width <= MaxSide && bitmap.Height <= MaxSide)
        {
            var copy = new SKBitmap(bitmap.Info);
            if (!bitmap.CopyTo(copy, copy.ColorType))
            {
                copy.Dispose();
                throw new InvalidOperationException("The image could not be decoded.");
            }
            return copy;
        }

        var scale = Math.Min((double)MaxSide / bitmap.Width, (double)MaxSide / bitmap.Height);
        var width = Math.Max(1, (int)Math.Round(bitmap.Width * scale));
        var height = Math.Max(1, (int)Math.Round(bitmap.Height * scale));
        var resized = new SKBitmap(new SKImageInfo(width, height, bitmap.ColorType, bitmap.AlphaType));
        if (!bitmap.ScalePixels(resized, new SKSamplingOptions(SKCubicResampler.Mitchell)))
        {
            resized.Dispose();
            throw new InvalidOperationException("The image could not be resized.");
        }
        return resized;
    }

    private static bool LooksLikeJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

    private static bool LooksLikePng(byte[] b) =>
        b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 &&
        b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A;
}
