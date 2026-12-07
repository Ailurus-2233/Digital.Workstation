using Avalonia;
using Avalonia.Threading;

namespace DigitalWorkstation.Core.UIPackage;

internal sealed class PaletteFileWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    private int _attempts;
    private bool _disposed;

    public PaletteFileWatcher(string path, ApplicationPalette catalog, Application app)
    {
        _timer.Tick += (_, _) =>
        {
            if (catalog.TryReload(path, app) || --_attempts <= 0) _timer.Stop();
        };
        _watcher = new FileSystemWatcher(Path.GetDirectoryName(path)!, Path.GetFileName(path))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size
        };
        _watcher.Changed += OnChange;
        _watcher.Created += OnChange;
        _watcher.Renamed += OnChange;
        _watcher.Error += (_, _) => Schedule();
        try { _watcher.EnableRaisingEvents = true; }
        catch { _watcher.Dispose(); throw; }
        Schedule(); // 补上从首次读取到开始监听之间的编辑。
    }

    private void OnChange(object sender, FileSystemEventArgs e) => Schedule();

    private void Schedule() => Dispatcher.UIThread.Post(() =>
    {
        if (_disposed) return;
        _attempts = 3;
        _timer.Stop();
        _timer.Start();
    });

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _watcher.Dispose();
        _timer.Stop();
    }
}
