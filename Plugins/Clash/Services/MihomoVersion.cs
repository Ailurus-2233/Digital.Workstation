using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DigitalWorkstation.Clash.Services;

internal static class MihomoVersion
{
    internal static async Task<string?> ReadAsync(string path)
    {
        using var owner = new MihomoProcess(new ProcessStartInfo(path, "-v")
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true
        });
        var process = owner.Child;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        var match = Regex.Match(output, @"\bv\d+\.\d+\.\d+[\w.\-]*");
        return match.Success ? match.Value : null;
    }
}
