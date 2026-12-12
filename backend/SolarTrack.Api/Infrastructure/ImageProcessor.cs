using System.Security.Cryptography;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Processing;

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

    public async Task<ProcessedImage> ProcessAsync(byte[] raw, bool asPng, int maxBytes)
    {
        if (raw.Length == 0)
            throw new ApiException(400, "EMPTY_FILE", "The uploaded file is empty.");
        if (raw.Length > maxBytes)
            throw new ApiException(413, "PAYLOAD_TOO_LARGE", "Photos and signatures must be 10 MB or smaller.");
        if (!LooksLikeJpeg(raw) && !LooksLikePng(raw))
            throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "Only JPEG or PNG images are accepted.");

        try
        {
            var info = Image.Identify(raw);
            if ((long)info.Width * info.Height > MaxPixels)
                throw new ApiException(413, "PAYLOAD_TOO_LARGE", "The image has too many pixels.");

            using var image = Image.Load(raw);
            image.Mutate(x => x.AutoOrient());
            if (image.Width > MaxSide || image.Height > MaxSide)
            {
                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new Size(MaxSide, MaxSide)
                }));
            }

            image.Metadata.ExifProfile = null;
            image.Metadata.IccProfile = null;
            image.Metadata.XmpProfile = null;
            image.Metadata.IptcProfile = null;

            using var output = new MemoryStream();
            if (asPng)
            {
                await image.SaveAsync(output, new PngEncoder());
            }
            else
            {
                await image.SaveAsync(output, new JpegEncoder { Quality = 85 });
            }

            var bytes = output.ToArray();
            var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            return asPng
                ? new ProcessedImage(bytes, "image/png", ".png", hash)
                : new ProcessedImage(bytes, "image/jpeg", ".jpg", hash);
        }
        catch (ApiException)
        {
            throw;
        }
        catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException or NotSupportedException)
        {
            throw new ApiException(415, "UNSUPPORTED_MEDIA_TYPE", "The file is not a valid JPEG or PNG image.");
        }
    }

    private static bool LooksLikeJpeg(byte[] b) => b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;

    private static bool LooksLikePng(byte[] b) =>
        b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47 &&
        b[4] == 0x0D && b[5] == 0x0A && b[6] == 0x1A && b[7] == 0x0A;
}
