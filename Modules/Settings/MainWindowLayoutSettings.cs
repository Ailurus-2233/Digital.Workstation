using DigitalWorkstation.Core.Abstractions.Settings;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Settings.Resources;

namespace DigitalWorkstation.Settings;

public static class MainWindowLayoutSettings
{
    [SettingItem(GeneralSettings.GroupId, typeof(SettingsResources), nameof(SettingsResources.MainWindowLayoutName),
        Id = LayoutSetting.Id, Order = 10, DefaultValue = LayoutSetting.DefaultLayout, RequiresRestart = true)]
    public static string Layout => LayoutSetting.DefaultLayout;
}
