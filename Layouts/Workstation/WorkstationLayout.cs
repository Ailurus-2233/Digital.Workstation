using DigitalWorkstation.Core.Abstractions.Layout;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Services.Contributions;
using Avalonia.Controls;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Framework;
using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Workstation.Contributions;
using DigitalWorkstation.Workstation.Views;

namespace DigitalWorkstation.Workstation;

[Layout("Workstation")]
public sealed class WorkstationLayout : ILayout, ILayoutBinder
{
    public void RegisterServices(IContainerRegistry containerRegistry)
    {
        // 工具视图（attribute 扫描）：当前本程序集无 [ToolView] 标注类（原四个演示占位视图已删除），
        // 扫描注册为空，保留该行以覆盖将来新增；标注 [ToolView] 的 View 会同时注册进容器
        containerRegistry.RegisterSingleton<DigitalWorkstation.Core.Services.Layout.LayoutPersistence>();
        containerRegistry.RegisterToolViews(typeof(WorkstationLayout).Assembly);
        // shell 内置空状态页：MainContent 尚无活动视图时显示，不依赖任何模块
        containerRegistry.Register<EmptyStateView>();
        // shell 预置菜单：文件>退出、帮助>关于；视图>三面板显隐切换 + 四档面板对齐（attribute 扫描注册）
        containerRegistry.RegisterApplicationMenus();
        containerRegistry.RegisterMenus(typeof(WorkstationLayout).Assembly);
        // shell 预置命令：三面板显隐切换 + 重置布局（attribute 扫描注册）
        containerRegistry.RegisterCommands(typeof(WorkstationLayout).Assembly);
        // shell 预置状态栏项"就绪"
        containerRegistry.RegisterShellContribution<IStatusBarItemContribution, ReadyStatusBarItem>();
    }

    /// <summary>
    ///     Ready 前收集已准备好的贡献并连接菜单与命令手势。
    /// </summary>
    public Window CreateMainWindow(IContainerProvider provider) => provider.Resolve<MainWindow>();
    public void Unbind(Window window) => (window.DataContext as MainWindowViewModel)?.Disconnect();
    public void Bind(Window MainWindow, IContainerProvider Container)
    {
        if (MainWindow is not MainWindow window) return;
        window.PrepareContributions();
        foreach (var bubble in Container.Resolve<ShellContributionCatalog>().Get<Control>())
            window.AddOverlay(bubble);
    }
}
