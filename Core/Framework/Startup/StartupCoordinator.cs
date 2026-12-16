using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Abstractions.Notifications;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Common.Events;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.Core.Services.Plugins;

namespace DigitalWorkstation.Core.Framework.Startup;

internal sealed class StartupCoordinator(IContainerProvider Container, IApplicationLifetimeService lifetime,
    BuiltInModuleLoader moduleLoader, PluginLoader pluginLoader, ExtensionLoadCatalog history)
{
    public int Total { get; private set; }

    public async Task<bool> StartAsync(IModuleCatalog catalog, BuiltInCatalog builtIns,
        Func<IEventAggregator, Task<bool>> waitForDecision, CancellationToken token)
    {
        var eventAggregator = Container.Resolve<IEventAggregator>();
        var progressEvent = eventAggregator.GetEvent<StartupProgressEvent>();
        var modules = catalog.Modules.ToArray();
        var pluginStartup = Container.Resolve<PluginStartupService>();
        var plugins = await pluginLoader.DiscoverAsync(pluginStartup, builtIns);
        var contributions = Container.Resolve<ShellContributionCatalog>();
        var moduleServices = Container.Resolve<ModuleServiceCatalog>();

        var total = Total = modules.Length + plugins.Count(plugin => pluginStartup.IsEnabledAtStartup(plugin.Key));
        var current = 0;

        // 两种入口共用进度、贡献批次和失败决策，始终先完成全部内置模块。
        async Task<bool> PrepareItemAsync(string name, Func<Task> initialize,
            Action<Exception>? onFailure = null, string? serviceOwnerKey = null, Action? onSuccess = null)
        {
            if (token.IsCancellationRequested) return false;
            progressEvent.Publish(new StartupProgress(StartupPhase.LoadingModules, name, ++current, total));
            using var batch = ShellContributionCatalog.BeginBatch(name);
            try
            {
                await initialize();
                if (token.IsCancellationRequested) return false;
                await moduleServices.StartAsync(batch, serviceOwnerKey ?? name, serviceOwnerKey is not null, token);
                contributions.Prepare(batch, serviceOwnerKey != null);
                onSuccess?.Invoke();
                return true;
            }
            catch (Exception ex)
            {
                batch.Reject();
                await moduleServices.StopAsync(batch);
                if (token.IsCancellationRequested) return false;
                onFailure?.Invoke(ex);
                Logger.Error(ex, $"Failed to prepare module or plugin {name}");
                Container.Resolve<INotifyService>().Notify(NotifyLevel.Error, $"{name}: {ex.Message}");
                var failureAction = waitForDecision(eventAggregator);
                eventAggregator.GetEvent<ModuleLoadFailedEvent>().Publish(
                    new ModuleLoadFailure(name, current, total, ex.Message));
                if (await failureAction) return true;
                await lifetime.RequestExitAsync();
                return false;
            }
        }

        foreach (var module in modules)
        {
            var id = module.ModuleName;
            var path = history.Results.Single(result => !result.IsPlugin && result.Id == id).Path;
            history.Record(id, path, false, ExtensionLoadState.Loading);
            if (!await PrepareItemAsync(id, () => moduleLoader.LoadAsync(module), error =>
                {
                    module.State = ModuleState.NotStarted;
                    history.Record(id, path, false, ExtensionLoadState.Failed, error);
                }, onSuccess: () => history.Record(id, path, false, ExtensionLoadState.Loaded))) return false;
        }

        foreach (var plugin in plugins)
        {
            void Record(ExtensionLoadState state, Exception? error = null) =>
                history.Record(plugin.Key, plugin.AssemblyPath, true, state, error);
            var state = plugin.State != ExtensionLoadState.Pending ? plugin.State :
                plugin.Error != null ? ExtensionLoadState.Failed : ExtensionLoadState.Pending;
            if (!pluginStartup.IsEnabledAtStartup(plugin.Key))
            {
                Record(state == ExtensionLoadState.Conflict ? state : ExtensionLoadState.Disabled, plugin.Error);
                continue;
            }
            Record(ExtensionLoadState.Loading);
            if (!await PrepareItemAsync(plugin.Key, () => pluginLoader.LoadAsync(plugin), error =>
                {
                    Record(state == ExtensionLoadState.Pending ? ExtensionLoadState.Failed : state, error);
                    pluginStartup.Record(plugin with { Error = error });
                }, plugin.Key, () =>
                {
                    Record(ExtensionLoadState.Loaded);
                    pluginStartup.Record(plugin, loaded: true);
                })) return false;
        }
        return !token.IsCancellationRequested;
    }
}

internal sealed class BuiltInModuleLoader(IModuleManager manager)
{
    public async Task LoadAsync(IModuleInfo module)
    {
        await Task.Yield();
        IoC.Registry.RegisterExtensionContributions(Type.GetType(module.ModuleType, throwOnError: true)!.Assembly);
        manager.LoadModule(module.ModuleName);
        if (module.State != ModuleState.Initialized)
            throw new InvalidOperationException($"Module {module.ModuleName} did not finish initialization.");
    }
}

internal sealed class PluginLoader(IContainerProvider provider)
{
    public async Task<List<PluginDescriptor>> DiscoverAsync(PluginStartupService startup, BuiltInCatalog builtIns)
    {
        var reserved = builtIns.Entries.Select(entry => entry.Id).Concat(LayoutCatalog.CandidateIds)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidates = await Task.Run(() => PluginDiscovery.Discover(startup, reserved, builtIns.Contract));
        List<PluginDescriptor> discovered = [];
        foreach (var plugin in candidates)
        {
            startup.Record(plugin);
            discovered.Add(plugin);
        }
        return discovered;
    }

    public async Task LoadAsync(PluginDescriptor plugin)
    {
        await Task.Yield();
        if (plugin.Error != null) throw plugin.Error;
        var type = plugin.ModuleType ?? throw new InvalidOperationException("Missing plugin entry type.");
        IoC.Registry.RegisterSingleton(type, type);
        var instance = (IModule)provider.Resolve(type);
        IoC.Registry.RegisterExtensionContributions(type.Assembly);
        instance.RegisterTypes(IoC.Registry);
        instance.OnInitialized(provider);
    }
}
