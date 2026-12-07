using Avalonia;
using Avalonia.Controls;
using DigitalWorkstation.Settings.ViewModels;

namespace DigitalWorkstation.Settings.Views;

/// <summary>
///     设置页：左侧设置分组树、右侧选中分组的设置项编辑器
/// </summary>
public partial class SettingsPageView : UserControl
{
    private PaletteSettingItemModel? _palette;
    private bool _attached;

    public SettingsPageView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => { _attached = true; UpdatePreview(); };
        DetachedFromVisualTree += (_, _) => { _attached = false; UpdatePreview(); };
        DataContextChanged += (_, _) => UpdatePreview();
    }

    private void UpdatePreview()
    {
        var next = _attached && DataContext is SettingsPageViewModel vm
            ? vm.Groups.SelectMany(g => g.Items).OfType<PaletteSettingItemModel>().SingleOrDefault()
            : null;
        if (ReferenceEquals(next, _palette)) return;
        _palette?.EndPreview();
        _palette = next;
        if (Application.Current is { } app) _palette?.BeginPreview(app);
    }

    private void RefreshLayoutChoices(object? sender, EventArgs e)
    {
        if (sender is ComboBox { DataContext: LayoutSettingItemModel layout }) layout.Refresh();
    }
}
