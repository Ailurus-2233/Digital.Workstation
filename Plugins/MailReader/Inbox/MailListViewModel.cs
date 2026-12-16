using DigitalWorkstation.Core.Abstractions.Services;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DigitalWorkstation.Core.Common.Events;

namespace DigitalWorkstation.MailReader.Inbox;

public sealed partial class MailListViewModel(MailService inbox, IViewNavigationService navigation) : ObservableObject
{
    public MailService Inbox { get; } = inbox;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(SelectedThread))]
    private MailThread[] threads = [];
    public MailThread? SelectedThread => Inbox.SelectedMessage is { } message
        ? Threads.SelectMany(MailThread.Flatten).FirstOrDefault(n => !n.IsGroup && n.Message.Id == message.Id)
        : null;

    internal void Activate()
    {
        Inbox.PropertyChanged -= InboxChanged;
        Inbox.PropertyChanged += InboxChanged;
        Threads = MailThread.Build(Inbox.Messages, Threads);
    }

    internal void Deactivate() => Inbox.PropertyChanged -= InboxChanged;

    private void InboxChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(Inbox.Messages)) Threads = MailThread.Build(Inbox.Messages, Threads);
        if (e.PropertyName == nameof(Inbox.SelectedMessage)) OnPropertyChanged(nameof(SelectedThread));
    }

    [RelayCommand]
    private void ActivateThread(MailThread node)
    {
        if (node.IsGroup)
        {
            node.IsExpanded = !node.IsExpanded;
            return;
        }
        var message = node.Message;
        Inbox.SelectedMessage = message;
        _ = navigation.OpenDocumentAsync(new DocumentRequest(
            MailMainView.ViewId, message.Id, message.Subject, message));
    }
}
