using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.MailReader.Attachments;
using DigitalWorkstation.MailReader.Inbox;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DigitalWorkstation.MailReader.Reading;

public sealed partial class MailReadingViewModel : ObservableObject, INavigationAware<MailMessage>
{
    internal event Action? DocumentOpened;

    public Task OnNavigatedToAsync(NavigationContext<MailMessage> context, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        SetDocument(context.Data);
        DocumentOpened?.Invoke();
        return Task.CompletedTask;
    }

    private MailMessage? document;
    private MailService? Source { get; }

    public MailReadingViewModel(MailService source) => Source = source;
    internal MailReadingViewModel() { }

    [ObservableProperty] private MailMessage? message;
    [ObservableProperty] private bool online;

    internal MailAttachmentsViewModel CreateAttachments(MailAttachment[] images, IEnumerable<MailAttachment> files,
        Func<string, string, bool, Task<string?>> pick) => new(images, files, Message, Source, pick);

    internal Task<MailAttachment[]> LoadPreviewAsync(MailMessage message, MailAttachment[] images, CancellationToken token) =>
        Source?.FetchAttachmentsAsync(message, images, token) ?? Task.FromResult(Array.Empty<MailAttachment>());

    internal void ReportLinkFailure() => Source?.ReportLinkFailure();

    internal void SetDocument(MailMessage? value)
    {
        document = value;
        Refresh();
    }

    internal void Activate()
    {
        if (Source != null)
        {
            Source.PropertyChanged -= MailboxChanged;
            Source.PropertyChanged += MailboxChanged;
        }
        Refresh();
    }

    internal void Deactivate()
    {
        if (Source != null) Source.PropertyChanged -= MailboxChanged;
    }

    private void MailboxChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MailService.MailboxOnline) or nameof(MailService.Messages)) Refresh();
    }

    private void Refresh()
    {
        Message = document == null ? null : Source?.Messages.FirstOrDefault(m => m.Id == document.Id) ?? document;
        Online = Message != null && Source?.CanFetchAttachments(Message) == true;
    }
}
