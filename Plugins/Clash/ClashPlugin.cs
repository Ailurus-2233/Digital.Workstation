using DigitalWorkstation.Clash.Resources;
using DigitalWorkstation.Clash.Services;
using DigitalWorkstation.Clash.Settings;
using DigitalWorkstation.Clash.ViewModels;
using DigitalWorkstation.Clash.Views;
using DigitalWorkstation.Core.Abstractions.Plugins;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Abstractions.Contributions;

namespace DigitalWorkstation.Clash;

[Plugin("clash", typeof(ClashResources), "Title")]
public sealed class ClashPlugin : IModule
{
    public void RegisterTypes(IContainerRegistry registry)
    {
        registry.RegisterModuleService<ClashService>();
        registry.RegisterSettings(typeof(ClashPlugin).Assembly);
        registry.RegisterShellContribution<IMainViewContribution, ClashMainView>();
        registry.Register<NodeListView>();
        Prism.Mvvm.ViewModelLocationProvider.Register<CoreSettingsPanel, CoreSettingsPanelViewModel>();
        registry.Register<CoreSettingsPanel>();
        registry.RegisterToolViews(typeof(ClashPlugin).Assembly);
    }
    public void OnInitialized(IContainerProvider provider) { }
}




public sealed class ClashMainView : IMainViewContribution
{
    public const string ViewId = "clash.node-list";
    public string FeatureId => "clash.nodes";
    public bool IsDefaultDetail => true;
    public string Id => ViewId;
    public string Title => ClashResources.NodeList;
    public Type ViewType => typeof(NodeListView);
}
