using DigitalWorkstation.MailReader.Accounts;
using DigitalWorkstation.MailReader.Inbox;
using DigitalWorkstation.MailReader.Reading;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Abstractions.Plugins;
using DigitalWorkstation.Core.Abstractions.Network;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.MailReader.Resources;
using DigitalWorkstation.MailReader.Prototype;

namespace DigitalWorkstation.MailReader;

[Plugin(MailPlugin.Id, typeof(MailResources), nameof(MailResources.PluginName))]
public sealed class MailPlugin : IModule
{
    public const string Id = "mail-reader";

    public void RegisterTypes(IContainerRegistry registry)
    {
        registry.RegisterSingleton<ICredentialStore, PlatformCredentialStore>();
        registry.RegisterShellContribution<ProxyModule>(_ => new ProxyModule(Id, MailResources.PluginName));
        registry.RegisterModuleService<MailService>();
        registry.RegisterSettings(typeof(MailPlugin).Assembly);
        registry.RegisterToolViews(typeof(MailPlugin).Assembly);
        registry.RegisterShellContribution<IMainViewContribution, MailMainView>();
        registry.Register<MailAccountViewModel>();
        registry.Register(typeof(MailAccountView), provider => new MailAccountView(provider.Resolve<MailAccountViewModel>()));
        registry.Register<MailReadingViewModel>();
        registry.Register(typeof(MailReadingView), provider => new MailReadingView(provider.Resolve<MailReadingViewModel>()));
    }
    public void OnInitialized(IContainerProvider provider)
    {
        if (ReadingPreview.ShowSampleAtStartup) ReadingPreview.OpenWhenReady(provider.Resolve<IEventAggregator>(), provider.Resolve<DigitalWorkstation.Core.Abstractions.Services.IWorkspaceNavigation>());
    }
}

public sealed class MailMainView : IMainViewContribution
{
    public const string ViewId = "mail-reader.message";
    public Type DocumentType => typeof(MailMessage);
    public string FeatureId => "mail-reader.inbox";
    public string Id => ViewId;
    public Type ViewType => typeof(MailReadingView);
    public string Title => MailResources.PluginName;
}
