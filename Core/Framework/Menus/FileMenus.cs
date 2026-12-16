using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Menus;

/// <summary>
///     shell 预置的文件菜单项。"退出"归入 Application 组（GroupOrder 1000）保持在文件菜单末尾，
///     模块贡献的组排在其前
/// </summary>
[MenuGroup("shell.file", typeof(SharedResources), nameof(SharedResources.MenuFileTitle), Group = "Application", GroupOrder = 1000, Order = 100)]
public class FileMenus(DigitalWorkstation.Core.Abstractions.Services.IApplicationLifetimeService lifetime)
{
    /// <summary>
    ///     关闭整个应用
    /// </summary>
    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(SharedResources), nameof(SharedResources.MenuExitTitle), Id = "application.exit", Order = 100, Icon = Icons.MenuExit)]
    [MenuItem(typeof(SharedResources), nameof(SharedResources.MenuExitTitle), Order = 100, Icon = Icons.MenuExit)]
    public async Task Exit()
    {
        await lifetime.RequestExitAsync();
    }
}
