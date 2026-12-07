using Avalonia.Controls;
using DigitalWorkstation.Core.Framework;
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

    protected override Window CreateSplashWindow() => Container.Resolve<DashBoardWindow>();

    protected override void PrepareShell()
    {
        var window = (ToolBoxWindow)MainWindow!;
        window.Library.Connect(Container.Resolve<ShellContributionCollector>(), Container, Container.Resolve<IEventAggregator>());
        foreach (var bubble in Container.Resolve<ShellContributionCatalog>().Get<NotificationBubble>())
            window.Layers.Children.Add(bubble);
    }
}
