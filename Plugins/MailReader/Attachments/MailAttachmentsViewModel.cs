using DigitalWorkstation.MailReader.Inbox;
using DigitalWorkstation.MailReader.Reading;
using CommunityToolkit.Mvvm.Input;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader.Attachments;

public sealed class MailAttachmentsViewModel
{
    public IReadOnlyList<MailAttachmentItemViewModel> Items { get; }

    internal MailAttachmentsViewModel(MailAttachment[] images, IEnumerable<MailAttachment> files, MailMessage? message,
        MailService? source, Func<string, string, bool, Task<string?>> pick)
    {
        var online = message != null && source?.CanFetchAttachments(message) == true;
        var items = new List<MailAttachmentItemViewModel>();
        Func<MailAttachmentItemViewModel, Task>? save = message != null && source != null ? Save : null;
        if (images.Length > 0) items.Add(new(images, online, save));
        items.AddRange(files.Select(file => new MailAttachmentItemViewModel(file, online, save)));
        Items = items;

        Task Save(MailAttachmentItemViewModel item)
        {
            if (source == null || message == null) return Task.CompletedTask;
            var zip = item.File == null;
            return source.SaveAttachmentsAsync(message, item.File is { } file ? [file] : images, zip,
                () => pick(item.Hint, item.File?.Name ?? MailResources.ImagesZipName, zip));
        }
    }
}

public sealed class MailAttachmentItemViewModel
{
    internal MailAttachment? File { get; }
    public string Name { get; }
    public string Detail { get; }
    public bool Available { get; }
    public string? SaveHint => Available ? (File is null ? MailResources.SaveImagesZip : MailResources.SaveAttachment) : null;
    public string Hint => SaveHint ?? MailResources.AttachmentOffline;
    public IAsyncRelayCommand SaveCommand { get; }

    internal MailAttachmentItemViewModel(MailAttachment[] images, bool online = false, Func<MailAttachmentItemViewModel, Task>? save = null)
    {
        Name = MailResources.AllMailImages;
        Detail = string.Format(MailResources.ImageBundleDetail, images.Length);
        Available = images.All(image => image.Data != null || online && image.Section != null);
        SaveCommand = CreateSaveCommand(save);
    }

    internal MailAttachmentItemViewModel(MailAttachment file, bool online = false, Func<MailAttachmentItemViewModel, Task>? save = null)
    {
        File = file;
        Name = file.Name;
        Detail = file.Size is long size ? FormatSize(size) : file.TransferSize is long bytes
            ? string.Format(MailResources.TransferSize, FormatSize(bytes)) : "";
        Available = file.Data != null || online && file.Section != null;
        SaveCommand = CreateSaveCommand(save);
    }

    private IAsyncRelayCommand CreateSaveCommand(Func<MailAttachmentItemViewModel, Task>? save) =>
        new AsyncRelayCommand(() => save?.Invoke(this) ?? Task.CompletedTask, () => Available && save != null);

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B", < 1048576 => $"{bytes / 1024d:0.#} KiB",
        < 1073741824 => $"{bytes / 1048576d:0.#} MiB", _ => $"{bytes / 1073741824d:0.#} GiB"
    };
}
