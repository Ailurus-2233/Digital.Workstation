using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Settings.Views;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Framework.Settings;

namespace DigitalWorkstation.Settings;

/// <summary>
///     Settings 模块：向 MainContent 贡献设置页主视图——
///     普通主视图贡献，走既有「收集 → IWorkspaceNavigation.OpenAsync → MainContent 切换」管线，无特权机制；
///     模块自身不注册演示设置项
/// </summary>
public class SettingsModule : IModule
{
    public void RegisterTypes(IContainerRegistry containerRegistry)
    {
        containerRegistry.RegisterMenus(typeof(SettingsModule).Assembly);
        containerRegistry.RegisterCommands(typeof(SettingsModule).Assembly);
        containerRegistry.RegisterSettings(typeof(SettingsModule).Assembly);
        containerRegistry.RegisterShellContribution<IMainViewContribution, SettingsMainView>();
        containerRegistry.Register<SettingsPageView>();
        containerRegistry.Register<PluginsPageView>();
    }

    public void OnInitialized(IContainerProvider containerProvider)
    {
    }
}
