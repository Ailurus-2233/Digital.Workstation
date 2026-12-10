using DigitalWorkstation.Clash.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace DigitalWorkstation.Clash.ViewModels;

public abstract class ClashPanelViewModel(ClashService service) : ObservableObject
{
    protected ClashService Service { get; } = service;

    public void Activate()
    {
        Service.Changed -= Refresh;
        Service.Changed += Refresh;
        Refresh();
    }

    public virtual void Deactivate() => Service.Changed -= Refresh;
    protected abstract void Refresh();
}
