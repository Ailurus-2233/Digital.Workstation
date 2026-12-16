using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.Core.Abstractions.Layout;
using System.Reflection;
using System.Runtime.Loader;
using Avalonia.Controls;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Framework;
using DigitalWorkstation.Core.Framework.Layout;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Services.Settings;
using DigitalWorkstation.Host.Views.Windows;

namespace DigitalWorkstation.Host;

public sealed class WorkstationApplication : FrameworkApplication
{
    private ILayout? _layout;
    protected override ILayout CurrentLayout => _layout ?? throw new InvalidOperationException("Layout unavailable");
    protected override Window CreateSplashWindow() => Container.Resolve<StartupWindow>();

    protected override async Task<bool> PrepareWorkspaceAsync(IModuleCatalog catalog)
    {
        BuiltIns.ValidateProduct(AppContext.BaseDirectory);
        var history = Container.Resolve<ExtensionLoadCatalog>();
        var requested = LayoutSetting.ReadForStartup(SettingsService.FilePath);
        var builtIns = BuiltIns;
        var layouts = await Task.Run(() => LayoutCatalog.Discover(builtIns: builtIns));
        if (Container.Resolve<DigitalWorkstation.Core.Abstractions.Services.IApplicationLifetimeService>().State !=
            DigitalWorkstation.Core.Abstractions.Services.ApplicationState.Starting) return false;
        var selected = layouts.Select(requested) ?? throw new InvalidOperationException("没有可用的布局。");
        _layout = LayoutLoader.Load(selected);
        _layout.RegisterServices(IoC.Registry);
        var errors = new List<string>();
        var conflicts = BuiltIns.Entries.GroupBy(entry => entry.Id, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var entryInfo in BuiltIns.Entries.Where(e => !e.IsLayout))
        {
            var path = Path.Combine(AppContext.BaseDirectory, "modules", entryInfo.AssemblyName + ".dll");
            try
            {
                if (conflicts.Contains(entryInfo.Id)) throw new InvalidOperationException("重复的内置扩展标识");
                if (!File.Exists(path)) throw new FileNotFoundException(path);
                if (!BuiltIns.Accepts(entryInfo.Id, path, false)) throw new InvalidDataException("模块标识或版本不匹配");
                var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
                var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>();
                if (assembly.GetName().Name != entryInfo.AssemblyName ||
                    !metadata.Any(a => a.Key == "ExtensionId" && a.Value == entryInfo.Id))
                    throw new InvalidDataException("模块标识不匹配");
                var entry = assembly.ExportedTypes.Single(t => !t.IsAbstract && typeof(IModule).IsAssignableFrom(t));
                history.Record(entryInfo.Id, path, false, ExtensionLoadState.Pending);
                catalog.AddModule(new ModuleInfo
                {
                    ModuleName = entryInfo.Id,
                    ModuleType = entry.AssemblyQualifiedName!,
                    InitializationMode = InitializationMode.OnDemand
                });
            }
            catch (Exception ex)
            {
                var state = conflicts.Contains(entryInfo.Id) ? ExtensionLoadState.Conflict :
                    !File.Exists(path) ? ExtensionLoadState.Missing :
                    ex is InvalidDataException ? ExtensionLoadState.Incompatible : ExtensionLoadState.Failed;
                history.Record(entryInfo.Id, path, false, state, ex);
                errors.Add($"{entryInfo.Name} — {ex.Message}");
            }
        }
        return errors.Count == 0 || await ConfirmStartupFailureAsync("Module", string.Join(Environment.NewLine, errors));
    }
}
