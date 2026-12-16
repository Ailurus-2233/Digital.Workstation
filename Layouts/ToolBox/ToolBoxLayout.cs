using DigitalWorkstation.Core.Abstractions.Layout;
using DigitalWorkstation.Core.Framework.Layout;
using Avalonia.Controls;
using DigitalWorkstation.Core.Framework;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Services.Contributions;

namespace DigitalWorkstation.ToolBox;

[Layout("ToolBox")]
public sealed class ToolBoxLayout : ILayout, ILayoutBinder
{
    public void RegisterServices(IContainerRegistry registry)
    {
        registry.RegisterApplicationMenus();
        registry.RegisterMenus(typeof(ToolBoxLayout).Assembly);
    }

    public Window CreateMainWindow(IContainerProvider provider) => provider.Resolve<ToolBoxWindow>();
    public void Unbind(Window window) => ((ToolBoxWindow)window).Library.Disconnect();
    public void Bind(Window MainWindow, IContainerProvider Container)
    {
        var window = (ToolBoxWindow)MainWindow!;
        var collector = Container.Resolve<ShellContributionCollector>();
        window.Library.Connect(collector, Container, Container.Resolve<IEventAggregator>());
        DigitalWorkstation.Core.Framework.Commands.WindowGestures.Bind(window, collector.GetCommands(window.Library.Open),
            window.Library.GetActiveContext, "ToolBox");
        window.SetApplicationMenu(collector.GetMenuBarItems());
        foreach (var bubble in Container.Resolve<ShellContributionCatalog>().Get<Control>())
            window.Layers.Children.Add(bubble);
    }
}
