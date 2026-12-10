using DigitalWorkstation.Clash.ViewModels;
using Avalonia.Controls;

namespace DigitalWorkstation.Clash.Views;

public sealed partial class NodeListView : UserControl
{
    public NodeListView()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => (DataContext as NodeListViewModel)?.Activate();
        DetachedFromVisualTree += (_, _) => (DataContext as NodeListViewModel)?.Deactivate();
    }
}
