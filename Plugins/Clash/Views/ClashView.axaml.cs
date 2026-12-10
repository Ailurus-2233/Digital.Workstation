using DigitalWorkstation.Clash.Resources;
using DigitalWorkstation.Clash.ViewModels;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DigitalWorkstation.Core.Abstractions.Contributions;

namespace DigitalWorkstation.Clash.Views;

[ToolView("clash.nodes", typeof(ClashResources), "Title",
    Default = ToolViewPlacement.ActivityBar, Order = 20, Icon = "M2 4h7v6H2z M15 14h7v6h-7z M5 10v7h10")]
public sealed partial class ClashView : UserControl
{
    public ClashView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => (DataContext as ClashViewModel)?.Activate();
        DetachedFromVisualTree += (_, _) => (DataContext as ClashViewModel)?.Deactivate();
    }

    private void FocusEditor(object? sender, RoutedEventArgs e) =>
        Dispatcher.UIThread.Post(() => SourceName.Focus(), DispatcherPriority.Input);
}
