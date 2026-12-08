using System.Reflection;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using DigitalWorkstation.Core.UIPackage;
using DigitalWorkstation.Core.Framework.Settings;
using DigitalWorkstation.Core.Services.Settings;

namespace DigitalWorkstation.Core.Framework.Layout;

public static class LayoutApplicationLoader
{
    public static AppBuilder Configure(string requestedId)
    {
        var layout = LayoutCatalog.Discover().Select(requestedId)
            ?? throw new InvalidOperationException("没有发现可启动的主窗口布局，请检查布局 DLL 是否已安装。");
        var entry = Assembly.LoadFrom(layout.FilePath).GetType(layout.EntryType, throwOnError: true)!;

        // 保留 Avalonia 的具体 ApplicationType；实例仍由 AppBuilder 在平台初始化后创建。
        var method = typeof(Application).IsAssignableFrom(entry) ? nameof(ConfigureApplication) : nameof(ConfigureWindow);
        var factory = typeof(LayoutApplicationLoader).GetMethod(method,
            BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(entry);
        return factory.CreateDelegate<Func<AppBuilder>>()();
    }

    private static AppBuilder ConfigureApplication<T>() where T : Application, IMainWindowLayout, new() =>
        AppBuilder.Configure<T>();

    private static AppBuilder ConfigureWindow<T>() where T : IMainWindowLayout, new() =>
        AppBuilder.Configure<WindowLayoutApplication<T>>();

    private sealed class WindowLayoutApplication<T> : Application where T : IMainWindowLayout, new()
    {
        public override void Initialize()
        {
            Styles.AddRange(new WorkstationTheme());
            ApplicationFont.Apply(this, LayoutSetting.ReadString(SettingsService.FilePath, GeneralSettings.FontSettingId));
            var catalog = ApplicationPalette.Current;
            catalog.Start(this, GeneralSettings.ReadStartupPalette(SettingsService.FilePath, catalog));
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.MainWindow = new T().CreateMainWindow();
            base.OnFrameworkInitializationCompleted();
        }
    }
}
