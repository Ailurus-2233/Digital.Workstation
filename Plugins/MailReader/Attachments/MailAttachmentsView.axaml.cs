using DigitalWorkstation.MailReader.Reading;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace DigitalWorkstation.MailReader.Attachments;

public partial class MailAttachmentsView : UserControl
{
    public MailAttachmentsView() : this([], []) { }

    internal MailAttachmentsView(MailAttachment[] images, IEnumerable<MailAttachment> files, MailReadingViewModel? reader = null)
    {
        InitializeComponent();
        DataContext = (reader ?? new MailReadingViewModel()).CreateAttachments(images, files, Pick);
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

}
