using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using DigitalWorkstation.Core.Services.Plugins;
using DigitalWorkstation.Settings.Resources;

namespace DigitalWorkstation.Settings.ViewModels;

public sealed class PluginsPageViewModel : ObservableObject
{
    private readonly PluginStartupService _startup;

    public PluginsPageViewModel(PluginStartupService startup)
    {
        _startup = startup;
        var discovered = startup.Plugins;
        var byKey = discovered.ToLookup(plugin => plugin.Key, StringComparer.Ordinal);
        Plugins = discovered.Select(plugin => new PluginStartupItemModel(plugin, startup, byKey[plugin.Key].Count() > 1)).ToArray();
        foreach (var plugin in Plugins)
            plugin.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(plugin.HasDraft)) OnPropertyChanged(nameof(HasDraft));
            };
    }

    public IReadOnlyList<PluginStartupItemModel> Plugins { get; }
    public bool IsEmpty => Plugins.Count == 0;
    public string ListHeading => string.Format(SettingsResources.PluginsDiscoveredCount, Plugins.Count);
    public bool HasDraft => Plugins.Any(plugin => plugin.HasDraft);

    public bool Save()
    {
        var drafts = Plugins.Where(plugin => plugin.HasDraft).ToArray();
        if (!_startup.TrySaveStartupChoices(drafts.ToDictionary(plugin => plugin.Id, plugin => plugin.IsEnabled)))
            return false;
        foreach (var plugin in drafts) plugin.FinishSave();
        return true;
    }
}
public sealed partial class PluginStartupItemModel : DraftOptionModel
{
    private readonly PluginStartupService _startup;
    private readonly PluginStartupInfo _plugin;
    private bool _savedEnabled;

    private readonly bool _sharedKey;

    public PluginStartupItemModel(PluginStartupInfo plugin, PluginStartupService startup, bool sharedKey = false)
    {
        _startup = startup;
        _plugin = plugin;
        _sharedKey = sharedKey;
        _savedEnabled = _isEnabled = startup.IsEnabled(plugin.Id);
    }

    public string Id => _plugin.Id;
    public string Key => _plugin.Key;
    public string Name => _plugin.Name;
    public string AssemblyPath => _plugin.AssemblyPath;

    public string? Error => _plugin.Error;
    public bool HasError => !string.IsNullOrEmpty(Error);
    public string Status => _plugin.IsLoaded ? SettingsResources.PluginLoadedStatus
        : !_plugin.EnabledAtStartup ? SettingsResources.PluginDisabledStatus
        : SettingsResources.PluginFailedStatus;
    public bool IsPendingRestart => _startup.IsPendingRestart(Id);
    public bool IsRemovalPending => _startup.IsRemovalPending(Id);
    public bool CanModify => !IsRemovalPending;
    public bool CanEditStartup => CanModify && !_sharedKey;
    public string Notice => IsRemovalPending ? SettingsResources.PluginRemovalPending
        : HasError ? Status : IsPendingRestart ? SettingsResources.PluginPendingRestart : "";
    public string NextStartHint => IsRemovalPending ? SettingsResources.PluginRemovalPending
        : _sharedKey ? SettingsResources.PluginKeyConflict
        : HasDraft ? SettingsResources.PluginDraftHint
        : IsEnabled ? SettingsResources.PluginWillLoad : SettingsResources.PluginWillSkip;

    [RelayCommand(CanExecute = nameof(CanModify))]
    private void Delete()
    {
        _startup.Remove(Id);
        IsEnabled = _startup.IsEnabled(Id);
        FinishSave();
        OnPropertyChanged(nameof(IsRemovalPending));
        OnPropertyChanged(nameof(CanModify));
        OnPropertyChanged(nameof(CanEditStartup));
        DeleteCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasDraft), nameof(NextStartHint))]
    private bool _isEnabled;

    public override bool HasDraft => CanEditStartup && IsEnabled != _savedEnabled;
    protected override void AcceptDraft()
    {
        _savedEnabled = IsEnabled;
        OnPropertyChanged(nameof(IsPendingRestart));
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(NextStartHint));
    }
}
