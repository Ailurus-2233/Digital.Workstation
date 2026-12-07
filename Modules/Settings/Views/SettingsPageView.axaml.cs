using Avalonia.Controls;
using DigitalWorkstation.Settings.ViewModels;

namespace DigitalWorkstation.Settings.Views;

/// <summary>
///     设置页：左侧设置分组树、右侧选中分组的设置项编辑器
/// </summary>
public partial class SettingsPageView : UserControl
{
    public SettingsPageView()
    {
        InitializeComponent();
    }

    private void RefreshLayoutChoices(object? sender, EventArgs e)
    {
        if (sender is ComboBox { DataContext: LayoutSettingItemModel layout }) layout.Refresh();
    }
}
