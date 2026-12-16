using System.Diagnostics;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Services;

public static class ApplicationRestarter
{
    public static void Restart() => _ = IoC.Provider.Resolve<IApplicationLifetimeService>().RequestExitAsync(true);

    public static bool StartWaitingProcess()
    {
        if (Environment.ProcessPath is not { } path) return false;
        var info = new ProcessStartInfo(path, Environment.GetCommandLineArgs().Skip(1)) { UseShellExecute = false };
        using var current = Process.GetCurrentProcess();
        info.Environment["WORKSTATION_RESTART_PARENT"] = $"{current.Id}:{current.StartTime.ToUniversalTime().Ticks}";
        using var child = Process.Start(info);
        return child != null;
    }
}
