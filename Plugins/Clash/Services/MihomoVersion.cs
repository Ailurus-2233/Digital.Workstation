using System.Diagnostics;
using System.Text.RegularExpressions;

namespace DigitalWorkstation.Clash.Services;

internal static class MihomoVersion
{
    internal static async Task<string?> ReadAsync(string path)
    {
        using var process = Process.Start(new ProcessStartInfo(path, "-v")
        {
            CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true
        }) ?? throw new IOException();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            var match = Regex.Match(output, @"\bv\d+\.\d+\.\d+[\w.\-]*");
            return match.Success ? match.Value : null;
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill();
            throw;
        }
    }
}
