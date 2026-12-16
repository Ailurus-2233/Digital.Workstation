using System.Runtime.CompilerServices;
using Avalonia;
using DigitalWorkstation.Core.Common;
namespace DigitalWorkstation.Launcher;

/// <summary>
///     程序的启动器工具：
///     1. 指定程序运行需要基础的程序集路径
///     2. 启动 Common 程序集初始化
///     3. 指定待启动的 Avalonia Application
///     4. 启动 Prism 应用框架
///     5. 结束初始化
/// </summary>
public static class Launcher
{
    /// <summary>
    ///     初始化启动器流程
    /// </summary>
    public static void Initialize()
    {
        AssemblyLoader.Initialize();
    }

    /// <summary>
    ///     启动器运行主函数，启动核心程序
    /// </summary>
    /// <param name="args">
    ///     运行参数
    /// </param>
    [STAThread]
    public static void Run(string[] args)
    {
        Logger.Information("Application startup.", nameof(Launcher));
        RunAvalonia(args);
    }

    /// <summary>
    ///     独立方法启动 Avalonia：
    ///     保证 Avalonia 类型的 JIT 延迟到 AssemblyLoader.Initialize() 之后，
    ///     此时已注册运行时解析器。
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RunAvalonia(string[] args)
    {
        var builder = BuildAvaloniaApp();
        builder.StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<DigitalWorkstation.Host.WorkstationApplication>()
            .UsePlatformDetect()
            .LogToTrace();
#if DEBUG
        if (System.Diagnostics.Debugger.IsAttached) builder.WithDeveloperTools();
#endif
        return builder;
    }
}
