using Avalonia;
using Avalonia.Controls;
using DigitalWorkstation.Core.Abstractions.Contributions;

namespace DigitalWorkstation.Core.Framework.Layout;

/// <summary>在页面根控件上绑定或设置处理草稿的对象。</summary>
public sealed class TabEditing : AvaloniaObject
{
    public static readonly AttachedProperty<IEditableView?> EditorProperty =
        AvaloniaProperty.RegisterAttached<TabEditing, Control, IEditableView?>("Editor");

    public static IEditableView? GetEditor(Control page) => page.GetValue(EditorProperty) ?? page.DataContext as IEditableView;
    public static void SetEditor(Control page, IEditableView? value) => page.SetValue(EditorProperty, value);
}
