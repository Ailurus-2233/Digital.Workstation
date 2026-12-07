using Avalonia.Controls;

namespace DigitalWorkstation.Core.Framework.Layout;

/// <summary>布局程序集公开唯一一个实现此契约的入口。FrameworkApplication 布局在 Prism 容器就绪后创建窗口。</summary>
public interface IMainWindowLayout
{
    Window CreateMainWindow();
}
