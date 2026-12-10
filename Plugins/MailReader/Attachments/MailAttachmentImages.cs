using DigitalWorkstation.MailReader.Reading;
namespace DigitalWorkstation.MailReader.Attachments;

internal static class MailAttachmentImages
{
    // Some mail clients send photos as generic binary files. Only bounded raster decoding is used.
    public static string ImageType(MailAttachment file) =>
        file.MediaType.Equals("application/octet-stream", StringComparison.OrdinalIgnoreCase)
            ? Path.GetExtension(file.Name).ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" => "image/jpeg", ".png" => "image/png", ".gif" => "image/gif",
                ".bmp" => "image/bmp", ".webp" => "image/webp", ".svg" => "image/svg+xml",
                ".tif" or ".tiff" => "image/tiff", ".heic" => "image/heic", ".avif" => "image/avif",
                _ => file.MediaType
            }
            : file.MediaType;

    public static bool IsImage(MailAttachment file) => ImageType(file).StartsWith("image/", StringComparison.OrdinalIgnoreCase);
}
