using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Abstractions.Regions;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Settings.Resources;
using DigitalWorkstation.Core.Abstractions.Commands;

namespace DigitalWorkstation.Settings;

[MenuGroup("shell.file", Group = "Navigation", GroupOrder = 100, Order = 100)]
public class SettingsMenus(IViewNavigationService navigation)
{
    [Command(typeof(SettingsResources), nameof(SettingsResources.SettingsTitle), Order = 600, Icon = Icons.Settings, Gesture = "Ctrl+OemComma")]

    [MenuItem(typeof(SettingsResources), nameof(SettingsResources.SettingsTitle), Order = 100, Icon = Icons.Settings)]
    public void OpenSettings() => _ = navigation.OpenViewAsync(WellKnownViews.Settings);
}
