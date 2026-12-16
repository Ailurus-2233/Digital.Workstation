using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using DigitalWorkstation.Core.UIPackage;

namespace DigitalWorkstation.Designer;

public static class Program
{
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<DesignerApplication>().UsePlatformDetect().LogToTrace();
}

public sealed class DesignerApplication : Application
{
    public override void Initialize()
    {
        // 预览不解析业务 ViewModel，也不读取用户配置或启动配色文件监视器。
        ViewModelLocationProvider.SetDefaultViewTypeToViewModelTypeResolver(_ => null);
        Styles.AddRange(new WorkstationTheme());
        ApplicationFont.Apply(this, ApplicationFont.SystemDefault);
        ApplicationPalette.Load(Path.Combine(AppContext.BaseDirectory, "palettes.json"))
            .Apply(this, ApplicationPalette.DefaultId);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new Window
            {
                Title = "Digital.Workstation · Designer",
                Width = 480, Height = 160,
                Content = new TextBlock
                {
                    Margin = new Thickness(24),
                    Text = "请在 AXAML 预览器中选择 Designer。\n运行工作站请选择 Launcher。"
                }
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
