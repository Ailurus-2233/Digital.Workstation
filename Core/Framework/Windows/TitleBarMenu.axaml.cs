using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;
using DigitalWorkstation.Core.Framework.Menus;

namespace DigitalWorkstation.Core.Framework.Windows;

public partial class TitleBarMenu : UserControl
{
    public TitleBarMenu() => InitializeComponent();

    public static void SetNativeMenu(Window window, IEnumerable<MenuItemViewModel> items)
    {
        if (!OperatingSystem.IsMacOS()) return;

        var menu = new NativeMenu();
        foreach (var item in items) menu.Add(ToNativeMenuItem(item));
        NativeMenu.SetMenu(window, menu);
    }

    private static NativeMenuItem ToNativeMenuItem(MenuItemViewModel item)
    {
        var nativeItem = new NativeMenuItem(item.Title) { Command = item.Command };
        if (item.Children.Count == 0)
        {
            return nativeItem;
        }

        var submenu = new NativeMenu();
        foreach (var child in item.Children)
        {
            submenu.Add(child is MenuItemViewModel childItem
                ? ToNativeMenuItem(childItem)
                : new NativeMenuItemSeparator());
        }
        nativeItem.Menu = submenu;
        return nativeItem;
    }

    /// <summary>
    ///     供标题栏菜单样式使用：锚定矩形不得跨出菜单按钮中心所在屏幕。
    /// </summary>
    public static CustomPopupPlacementCallback MenuPopupPlacement { get; } = placement =>
    {
        placement.Anchor = PopupAnchor.BottomLeft;
        placement.Gravity = PopupGravity.BottomRight;
        if (TopLevel.GetTopLevel(placement.Target) is not { } topLevel ||
            topLevel.Screens?.ScreenFromPoint(topLevel.PointToScreen(placement.AnchorRectangle.Center)) is not { } screen)
        {
            return;
        }

        // 最大化 chrome 的边缘可能落在相邻屏幕；原生定位器按锚定矩形左上角选屏，而非按钮中心。
        var screenBounds = new Rect(
            topLevel.PointToClient(screen.Bounds.Position),
            topLevel.PointToClient(screen.Bounds.BottomRight));
        placement.AnchorRectangle = placement.AnchorRectangle.Intersect(screenBounds);
    };
}
