using Avalonia.Controls;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Services.Notifications;

namespace DigitalWorkstation.NotifyPanel;

public partial class NotifyPanelView : UserControl
{
    public NotifyPanelView() : this(Design.IsDesignMode
        ? new NotifyPanelViewModel(new NotifyService())
        : IoC.Provider.Resolve<NotifyPanelViewModel>()) { }

    public NotifyPanelView(NotifyPanelViewModel model)
    {
        InitializeComponent();
        DataContext = model;
    }
}
