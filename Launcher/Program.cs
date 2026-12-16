// See https://aka.ms/new-console-template for more information

using Avalonia;

namespace DigitalWorkstation.Launcher;

public static class Program
{
    /// <summary>
    ///     程序入口，通过启动器引导核心框架
    /// </summary>
    /// <param name="args"></param>
    [STAThread]
    private static void Main(string[] args)
    {
        const string key = "WORKSTATION_RESTART_PARENT";
        if (Environment.GetEnvironmentVariable(key)?.Split(':') is [var id, var ticks])
        {
            Environment.SetEnvironmentVariable(key, null);
            if (!int.TryParse(id, out var pid) || !long.TryParse(ticks, out var start)) return;
            try
            {
                using var parent = System.Diagnostics.Process.GetProcessById(pid);
                if (parent.StartTime.ToUniversalTime().Ticks == start && !parent.WaitForExit(30000))
                {
                    Console.Error.WriteLine("Previous process has not exited. Restart cancelled.");
                    return;
                }
            }
            catch (ArgumentException) { /* 已退出 */ }
            catch (InvalidOperationException) { /* 查询期间退出 */ }
        }
        Launcher.Initialize();
        Launcher.Run(args);
    }

    /// <summary>
    ///     Avalonia 设计器/预览器入口：
    ///     独立预览请使用 Designer 项目。
    /// </summary>
    public static AppBuilder BuildAvaloniaApp() => Launcher.BuildAvaloniaApp();
}
