using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Abstractions.WindowManager;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Core.Framework.Windows;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Menus;

/// <summary>
///     shell 预置的帮助菜单项
/// </summary>
[MenuGroup("shell.help", typeof(SharedResources), nameof(SharedResources.MenuHelpTitle), Order = 300)]
public class HelpMenus(IWindowManager windowManager)
{
    /// <summary>
    ///     弹出关于对话框
    /// </summary>
    [DigitalWorkstation.Core.Abstractions.Commands.Command(typeof(SharedResources), nameof(SharedResources.MenuAboutTitle), Id = "application.about", Order = 100, Icon = Icons.About)]
    [MenuItem(typeof(SharedResources), nameof(SharedResources.MenuAboutTitle), Order = 100, Icon = Icons.About)]
    public void About()
    {
        windowManager.ShowDialog<AboutWindow>();
    }
}
