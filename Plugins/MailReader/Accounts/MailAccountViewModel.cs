using DigitalWorkstation.MailReader.Inbox;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.MailReader.Resources;

namespace DigitalWorkstation.MailReader.Accounts;

public sealed partial class MailAccountViewModel(MailService service) : ObservableObject
{
    private ISettingGroupDraft? draft;
    private MailAccount? account;
    [ObservableProperty] private string? loginCode;
    [ObservableProperty] private bool rememberCode;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(AuthenticateLabel))]
    private bool authenticating;
    public string AuthenticateLabel => Authenticating ? MailResources.Authenticating : MailResources.Authenticate;

    internal void SetDraft(ISettingGroupDraft? next)
    {
        if (ReferenceEquals(draft, next)) return;
        if (draft is INotifyPropertyChanged old) old.PropertyChanged -= DraftChanged;
        draft = next;
        if (draft is INotifyPropertyChanged current) current.PropertyChanged += DraftChanged;
        ResetInput();
    }

    private void DraftChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (draft != null && account != MailSettings.Read(draft)) ResetInput();
    }

    private void ResetInput()
    {
        AuthenticateCommand.Cancel();
        account = draft == null ? null : MailSettings.Read(draft);
        LoginCode = "";
        RememberCode = false;
        AuthenticateCommand.NotifyCanExecuteChanged();
    }

    partial void OnLoginCodeChanged(string? value) => AuthenticateCommand.Cancel();

    private bool HasDraft() => draft != null;
    [RelayCommand(CanExecute = nameof(HasDraft))]
    private async Task AuthenticateAsync(CancellationToken token)
    {
        if (draft == null || account == null) return;
        Authenticating = true;
        try { await service.AuthenticateAsync(draft, account, LoginCode ?? "", RememberCode, token); }
        finally { Authenticating = false; }
    }
}
