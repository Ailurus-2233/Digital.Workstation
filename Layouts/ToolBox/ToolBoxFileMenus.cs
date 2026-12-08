using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Abstractions.Regions;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Settings.Resources;

namespace DigitalWorkstation.ToolBox;

[MenuGroup("shell.file", Group = "Navigation", GroupOrder = 100, Order = 100)]
public class ToolBoxFileMenus(IEventAggregator events)
{
    [MenuItem(typeof(SettingsResources), nameof(SettingsResources.SettingsTitle), Order = 100, Icon = Icons.Settings)]
    public void OpenSettings() => events.GetEvent<OpenMainViewEvent>().Publish(WellKnownViews.Settings);
}
