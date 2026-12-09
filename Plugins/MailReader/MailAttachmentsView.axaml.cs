using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader;

public partial class MailAttachmentsView : UserControl
{
    public MailAttachmentsView() : this([], []) { }

    internal MailAttachmentsView(MailAttachment[] images, IEnumerable<MailAttachment> files, MailMessage? message=null, MailService? source=null)
    {
        InitializeComponent();
        _images = images;
        _message = message;
        _source = source;
        var rows = new List<Item>();
        bool online = message != null && source?.CanFetchAttachments(message) == true;
        if (images.Length > 0) rows.Add(new Item(images,online));
        rows.AddRange(files.Select(file => new Item(file,online)));
        Items = rows.ToArray();
        DataContext = this;
    }

    private readonly MailAttachment[] _images;
    private readonly MailMessage? _message;
    private readonly MailService? _source;
    public Item[] Items { get; }

    public sealed class Item
    {
        internal Item(MailAttachment[] images,bool online=false)
        {
            Name = MailResources.AllMailImages;
            Detail = string.Format(MailResources.ImageBundleDetail, images.Length);
            Available = images.All(image => image.Data is not null || online && image.Section != null);
        }

        internal Item(MailAttachment file,bool online=false)
        {
            File = file;
            Name = file.Name;
            Detail = file.Size is long size ? FormatSize(size) : file.TransferSize is long bytes
                ? string.Format(MailResources.TransferSize, FormatSize(bytes)) : "";
            Available = file.Data is not null || online && file.Section != null;
        }

        internal MailAttachment? File { get; }
        public string Name { get; }
        public string Detail { get; }
        public bool Available { get; }
        public string? SaveHint => Available ? (File is null ? MailResources.SaveImagesZip : MailResources.SaveAttachment) : null;
        public string Hint => SaveHint ?? MailResources.AttachmentOffline;
        private static string FormatSize(long bytes) => bytes switch
        {
            < 1024 => $"{bytes} B", < 1048576 => $"{bytes / 1024d:0.#} KiB",
            < 1073741824 => $"{bytes / 1048576d:0.#} MiB", _ => $"{bytes / 1073741824d:0.#} GiB"
        };
    }
    private async Task<string?> Pick(string title, string name, bool zip = false)
    {
        var top = TopLevel.GetTopLevel(this);
        if (top?.StorageProvider.CanSave != true) throw new NotSupportedException();
        using var file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title, SuggestedFileName = name, DefaultExtension = zip ? "zip" : null, ShowOverwritePrompt = true
        });
        return file is null ? null : file.TryGetLocalPath() ?? throw new NotSupportedException();
    }

    private async void SaveItem(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: Item item } button || !item.Available || _source == null || _message == null) return;
        button.SetCurrentValue(IsEnabledProperty, false);
        try
        {
            await _source.SaveAttachmentsAsync(_message, item.File is {} file ? [file] : _images, item.File == null,
                () => Pick(item.Hint,item.File?.Name ?? MailResources.ImagesZipName,item.File == null));
        }
        finally { button.SetCurrentValue(IsEnabledProperty, item.Available); }
    }
}
