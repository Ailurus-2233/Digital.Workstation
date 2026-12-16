using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Framework.Windows;
using Ursa.Controls;

namespace DigitalWorkstation.ToolBox;

public partial class ToolBoxWindow : UrsaWindow, DigitalWorkstation.Core.Abstractions.Services.IWorkspaceCloseGuard
{
    private readonly TranslateTransform _captionOffset = new();

    protected override Type StyleKeyOverride => typeof(UrsaWindow);

    public ToolBoxWindow()
    {
        InitializeComponent();
        Caption.RenderTransform = _captionOffset;
        Caption.LayoutUpdated += CenterCaption;
        if (OperatingSystem.IsMacOS())
        {
            // 把同一个菜单按钮放在产品名前，给左侧系统窗口按钮留出空间。
            var button = ApplicationMenuButton;
            LeftContent = null;
            Caption.Children.Insert(0, button);
        }
        KeyBindings.Add(new KeyBinding
        {
            Gesture = new KeyGesture(Key.K, KeyModifiers.Control),
            Command = new DelegateCommand(Library.FindTool)
        });
    }

    public Task<bool> ConfirmExitAsync() => Library.ConfirmExitAsync(this);

    private void CenterCaption(object? sender, EventArgs e)
    {
        // Ursa 的标题槽只占左右按钮之间的空间；按文字本身定位，兼容 macOS 标题旁的菜单按钮。
        var center = CaptionTitle.TranslatePoint(new Point(CaptionTitle.Bounds.Width / 2, 0), this);
        if (center is not { } point) return;
        var delta = Bounds.Width / 2 - point.X;
        if (Math.Abs(delta) > 0.01) _captionOffset.X += delta;
    }

    public void SetApplicationMenu(IReadOnlyList<MenuItemViewModel> items)
    {
        var flyout = (MenuFlyout)ApplicationMenuButton.Flyout!;
        flyout.ItemsSource = items.Select(CreateMenuItem).ToArray();
        TitleBarMenu.SetNativeMenu(this, items);
    }

    private static MenuItem CreateMenuItem(MenuItemViewModel model)
    {
        var item = new MenuItem { Classes = { "application-menu-item" }, Header = model.Title, Command = model.Command };
        if (model.Icon is { } icon)
            item.Icon = new PathIcon { Data = icon, Width = 14, Height = 14 };
        foreach (var child in model.Children)
            item.Items.Add(child is MenuItemViewModel nested ? (Control)CreateMenuItem(nested) : new Separator());
        return item;
    }
}
