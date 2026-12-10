using DigitalWorkstation.Clash.ViewModels;
using Avalonia.Controls;

namespace DigitalWorkstation.Clash.Settings;

public sealed partial class CoreSettingsPanel : UserControl
{
    public CoreSettingsPanel()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => (DataContext as CoreSettingsPanelViewModel)?.Activate();
        DetachedFromVisualTree += (_, _) => (DataContext as CoreSettingsPanelViewModel)?.Deactivate();
    }
}
