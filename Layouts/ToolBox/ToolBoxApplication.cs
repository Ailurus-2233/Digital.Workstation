using Avalonia.Controls;
using DigitalWorkstation.Core.Framework;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.DashBoard;
using DigitalWorkstation.DashBoard.Views.Windows;
using DigitalWorkstation.NotifyPanel;
using DigitalWorkstation.Settings;

namespace DigitalWorkstation.ToolBox;

public sealed class ToolBoxApplication : FrameworkApplication<ToolBoxWindow>
{
    protected override void ConfigureModuleCatalog(IModuleCatalog modules)
    {
        modules.AddModule<DashBoardModule>();
        modules.AddModule<SettingsModule>();
        modules.AddModule<NotifyPanelModule>();
    }

    protected override void RegisterCustomService(IContainerRegistry registry)
    {
        registry.RegisterApplicationMenus();
        registry.RegisterMenus(typeof(ToolBoxApplication).Assembly);
    }

    protected override Window CreateSplashWindow() => Container.Resolve<DashBoardWindow>();

    protected override void PrepareShell()
    {
        var window = (ToolBoxWindow)MainWindow!;
        var collector = Container.Resolve<ShellContributionCollector>();
        window.Library.Connect(collector, Container, Container.Resolve<IEventAggregator>());
        window.SetApplicationMenu(collector.GetMenuBarItems());
        foreach (var bubble in Container.Resolve<ShellContributionCatalog>().Get<NotificationBubble>())
            window.Layers.Children.Add(bubble);
    }
}
