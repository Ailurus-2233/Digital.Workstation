using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Clash.Resources;
using DigitalWorkstation.Clash.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DigitalWorkstation.Core.Common.Events;

namespace DigitalWorkstation.Clash.ViewModels;

public sealed partial class ClashViewModel(ClashService service, IViewNavigationService navigation) : ClashPanelViewModel(service)
{
    private Subscription? editing;
    [ObservableProperty] private bool isEditing;
    [ObservableProperty] private string editorTitle = "";
    [ObservableProperty] private string sourceName = "";
    [ObservableProperty] private string sourceUrl = "";

    public Subscription[] Sources => Service.Settings.Sources;
    public bool IsIdle => !Service.Busy;
    public bool Listening => Service.Listening;
    public bool Updating => Service.Operation == ClashOperation.UpdatingSubscriptions;
    public string PowerHint => Listening ? string.Format(ClashResources.Stop, Service.Settings.Port) : ClashResources.Start;

    protected override void Refresh()
    {
        OnPropertyChanged(nameof(Sources));
        OnPropertyChanged(nameof(IsIdle));
        OnPropertyChanged(nameof(Listening));
        OnPropertyChanged(nameof(Updating));
        OnPropertyChanged(nameof(PowerHint));
        ToggleCommand.NotifyCanExecuteChanged();
        RefreshAllCommand.NotifyCanExecuteChanged();
    }

    private bool CanToggle() => IsIdle && (Listening || Service.Settings.Selected != null);
    [RelayCommand(CanExecute = nameof(CanToggle))]
    private Task ToggleAsync() => Service.Run(Service.Toggle);

    [RelayCommand]
    private void OpenNodes() => _ = navigation.OpenViewAsync(ClashMainView.ViewId);

    [RelayCommand]
    private void Edit(Subscription? source)
    {
        editing = source;
        EditorTitle = source == null ? ClashResources.Add : ClashResources.Edit;
        SourceName = source?.Name ?? "";
        SourceUrl = source?.Url ?? "";
        IsEditing = true;
    }

    [RelayCommand]
    private void Cancel() => IsEditing = false;

    [RelayCommand]
    private Task SaveAsync() => Service.Run(async () =>
    {
        await Service.Import(SourceName, SourceUrl, editing);
        IsEditing = false;
    }, ClashOperation.UpdatingSubscriptions);

    private bool CanRefreshAll() => IsIdle && Sources.Length > 0;
    [RelayCommand(CanExecute = nameof(CanRefreshAll))]
    private Task RefreshAllAsync() => Service.Run(Service.RefreshAll, ClashOperation.UpdatingSubscriptions);

    [RelayCommand]
    private Task RefreshSourceAsync(Subscription source) =>
        Service.Run(() => Service.Import(source.Name, source.Url, source), ClashOperation.UpdatingSubscriptions);

    [RelayCommand]
    private Task RemoveAsync(Subscription source) => Service.Run(async () =>
    {
        await Service.Remove(source);
        if (editing?.Id == source.Id) IsEditing = false;
    });
}
