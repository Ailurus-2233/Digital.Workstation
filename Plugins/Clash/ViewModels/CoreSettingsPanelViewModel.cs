using DigitalWorkstation.Clash.Resources;
using DigitalWorkstation.Clash.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DigitalWorkstation.Clash.ViewModels;

public sealed partial class CoreSettingsPanelViewModel(ClashService service) : ClashPanelViewModel(service)
{
    private DateTime? inspected;
    private int revision;
    [ObservableProperty] private string versionText = "";
    [ObservableProperty] private bool canDownload;
    [ObservableProperty] private bool canManage;
    public bool IsBusy => Service.Operation == ClashOperation.Other;

    public override void Deactivate()
    {
        base.Deactivate();
        inspected = null;
        revision++;
    }

    protected override void Refresh()
    {
        var file = new FileInfo(Service.CorePath);
        CanDownload = !Service.Busy && !file.Exists;
        CanManage = !Service.Busy && file.Exists;
        OnPropertyChanged(nameof(IsBusy));
        if (!file.Exists)
        {
            revision++;
            inspected = null;
            VersionText = ClashResources.Missing;
        }
        else if (inspected != file.LastWriteTimeUtc)
        {
            inspected = file.LastWriteTimeUtc;
            _ = ReadVersionAsync(file.FullName, ++revision);
        }
    }

    private async Task ReadVersionAsync(string path, int current)
    {
        VersionText = ClashResources.ReadingVersion;
        try
        {
            var version = await MihomoVersion.ReadAsync(path);
            if (current == revision) VersionText = version == null ? ClashResources.UnknownVersion : string.Format(ClashResources.Installed, version);
        }
        catch (Exception)
        {
            if (current == revision) VersionText = ClashResources.UnreadableVersion;
        }
    }

    [RelayCommand]
    private Task InstallAsync() => Service.Run(Service.InstallCore);

    [RelayCommand]
    private Task RemoveAsync() => Service.Run(() =>
    {
        Service.DeleteCore();
        return Task.CompletedTask;
    });
}
