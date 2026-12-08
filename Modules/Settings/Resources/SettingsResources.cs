using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Settings.Resources;

/// <summary>
///     所属模块的界面文案；中性资源为中文，en-US 为英文。
/// </summary>
public static class SettingsResources
{
    public static string MainWindowLayoutName => ResourceText.Get(typeof(SettingsResources), nameof(MainWindowLayoutName));
    public static string UnsavedSettingsPrompt => ResourceText.Get(typeof(SettingsResources), nameof(UnsavedSettingsPrompt));
    public static string SettingsTitle => ResourceText.Get(typeof(SettingsResources), nameof(SettingsTitle));
    public static string ProxyTestTarget => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestTarget));
    public static string ProxyTestButton => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestButton));
    public static string ProxyTesting => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTesting));
    public static string ProxyTestSuccess => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestSuccess));
    public static string ProxyTestHttpError => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestHttpError));
    public static string ProxyTestAuthFailed => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestAuthFailed));
    public static string ProxyTestInvalidTarget => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestInvalidTarget));
    public static string ProxyTestTimeout => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestTimeout));
    public static string ProxyTestFailed => ResourceText.Get(typeof(SettingsResources), nameof(ProxyTestFailed));
    public static string ProxyEnabled => ResourceText.Get(typeof(SettingsResources), nameof(ProxyEnabled));
    public static string ProxyAddress => ResourceText.Get(typeof(SettingsResources), nameof(ProxyAddress));
    public static string ProxyUsername => ResourceText.Get(typeof(SettingsResources), nameof(ProxyUsername));
    public static string ProxyPassword => ResourceText.Get(typeof(SettingsResources), nameof(ProxyPassword));
    public static string ProxyPasswordHint => ResourceText.Get(typeof(SettingsResources), nameof(ProxyPasswordHint));
    public static string ProxyModules => ResourceText.Get(typeof(SettingsResources), nameof(ProxyModules));
    public static string ProxyModuleName => ResourceText.Get(typeof(SettingsResources), nameof(ProxyModuleName));
    public static string ProxyModuleEnabled => ResourceText.Get(typeof(SettingsResources), nameof(ProxyModuleEnabled));
    public static string ProxyModulesEmpty => ResourceText.Get(typeof(SettingsResources), nameof(ProxyModulesEmpty));
    public static string SettingsSave => ResourceText.Get(typeof(SettingsResources), nameof(SettingsSave));
    public static string SettingsSaved => ResourceText.Get(typeof(SettingsResources), nameof(SettingsSaved));
    public static string SettingsSaveFailed => ResourceText.Get(typeof(SettingsResources), nameof(SettingsSaveFailed));
    public static string ProxySaved => ResourceText.Get(typeof(SettingsResources), nameof(ProxySaved));
    public static string ProxyInvalidAddress => ResourceText.Get(typeof(SettingsResources), nameof(ProxyInvalidAddress));
    public static string ProxyUsernameRequired => ResourceText.Get(typeof(SettingsResources), nameof(ProxyUsernameRequired));
    public static string ProxyPasswordRequired => ResourceText.Get(typeof(SettingsResources), nameof(ProxyPasswordRequired));
    public static string ProxyStorageUnavailable => ResourceText.Get(typeof(SettingsResources), nameof(ProxyStorageUnavailable));
    /// <summary>
    ///     设置页需重启设置项被修改后的项级标记文本
    /// </summary>
    public static string SettingsRestartPendingMark => ResourceText.Get(typeof(SettingsResources), nameof(SettingsRestartPendingMark));

    /// <summary>
    ///     设置页顶部「存在未生效的需重启修改」横幅文本
    /// </summary>
    public static string SettingsRestartBannerText => ResourceText.Get(typeof(SettingsResources), nameof(SettingsRestartBannerText));

    /// <summary>
    ///     设置页重启横幅上「立即重启」按钮的标题
    /// </summary>
    public static string SettingsRestartNowButtonTitle => ResourceText.Get(typeof(SettingsResources), nameof(SettingsRestartNowButtonTitle));
    public static string GeneralSettingsTabTitle => ResourceText.Get(typeof(SettingsResources), nameof(GeneralSettingsTabTitle));
    public static string PluginsDiscoveredCount => ResourceText.Get(typeof(SettingsResources), nameof(PluginsDiscoveredCount));
    public static string SettingGroupsCount => ResourceText.Get(typeof(SettingsResources), nameof(SettingGroupsCount));
    public static string PluginNextStart => ResourceText.Get(typeof(SettingsResources), nameof(PluginNextStart));
    public static string PluginMaintenance => ResourceText.Get(typeof(SettingsResources), nameof(PluginMaintenance));
    public static string PluginKey => ResourceText.Get(typeof(SettingsResources), nameof(PluginKey));
    public static string PluginAssemblyPath => ResourceText.Get(typeof(SettingsResources), nameof(PluginAssemblyPath));
    public static string PluginDeleteOnRestart => ResourceText.Get(typeof(SettingsResources), nameof(PluginDeleteOnRestart));
    public static string PluginWillLoad => ResourceText.Get(typeof(SettingsResources), nameof(PluginWillLoad));
    public static string PluginWillSkip => ResourceText.Get(typeof(SettingsResources), nameof(PluginWillSkip));
    public static string PluginDraftHint => ResourceText.Get(typeof(SettingsResources), nameof(PluginDraftHint));
    public static string PluginKeyConflict => ResourceText.Get(typeof(SettingsResources), nameof(PluginKeyConflict));
    public static string PluginsTitle => ResourceText.Get(typeof(SettingsResources), nameof(PluginsTitle));
    public static string PluginsDescription => ResourceText.Get(typeof(SettingsResources), nameof(PluginsDescription));
    public static string PluginsRestartMessage => ResourceText.Get(typeof(SettingsResources), nameof(PluginsRestartMessage));
    public static string PluginsRestartNow => ResourceText.Get(typeof(SettingsResources), nameof(PluginsRestartNow));
    public static string PluginsEmpty => ResourceText.Get(typeof(SettingsResources), nameof(PluginsEmpty));
    public static string PluginLoadedStatus => ResourceText.Get(typeof(SettingsResources), nameof(PluginLoadedStatus));
    public static string PluginDisabledStatus => ResourceText.Get(typeof(SettingsResources), nameof(PluginDisabledStatus));
    public static string PluginFailedStatus => ResourceText.Get(typeof(SettingsResources), nameof(PluginFailedStatus));
    public static string PluginPendingRestart => ResourceText.Get(typeof(SettingsResources), nameof(PluginPendingRestart));
    public static string PluginLoadAtStartup => ResourceText.Get(typeof(SettingsResources), nameof(PluginLoadAtStartup));
    public static string PluginEnabled => ResourceText.Get(typeof(SettingsResources), nameof(PluginEnabled));
    public static string PluginDelete => ResourceText.Get(typeof(SettingsResources), nameof(PluginDelete));
    public static string PluginRemovalPending => ResourceText.Get(typeof(SettingsResources), nameof(PluginRemovalPending));
}
