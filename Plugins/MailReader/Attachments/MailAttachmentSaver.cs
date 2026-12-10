using DigitalWorkstation.MailReader.Reading;
using System.IO.Compression;

namespace DigitalWorkstation.MailReader.Attachments;

internal static class MailAttachmentSaver
{
    // Selection is the only source of a destination. CreateNew rejects races and existing names.
    public static async Task<bool> SaveAsync(MailAttachment attachment, Func<Task<string?>> selectDestination,
        CancellationToken cancellationToken = default)
    {
        if (attachment.Data is null) throw new InvalidOperationException("Attachment content is unavailable.");
        var path = await selectDestination();
        if (path is null) return false;
        await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        await output.WriteAsync(attachment.Data, cancellationToken);
        return true;
    }
    // Publish a complete archive only after all entries have been written.
    public static async Task<bool> SaveImagesAsync(IReadOnlyList<MailAttachment> images, Func<Task<string?>> selectDestination,
        CancellationToken token = default)
    {
        if (images.Count == 0 || images.Any(a => !MailAttachmentImages.IsImage(a) || a.Data is null))
            throw new InvalidOperationException("No complete set of image attachments.");
        var path = await selectDestination();
        if (path is null) return false;
        var temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
        var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
        try
        {
            await using (output)
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
                foreach (var image in images)
                {
                    token.ThrowIfCancellationRequested();
                    var original = MailContentReader.SafeFileName(image.Name);
                    var name = original;
                    for (var n = 2; !names.Add(name); n++)
                        name = $"{Path.GetFileNameWithoutExtension(original)} ({n}){Path.GetExtension(original)}";
                    using var entry = zip.CreateEntry(name, CompressionLevel.NoCompression).Open();
                    await entry.WriteAsync(image.Data!, token);
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: false);
            return true;
        }
        finally { File.Delete(temporary); }
    }
}
