using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Services.Persistence;

namespace DigitalWorkstation.Core.Framework.Windows;

internal sealed class WorkspaceBounds : IDisposable
{
    private sealed record Snapshot(int Version, int X, int Y, double Width, double Height, bool Maximized);
    private readonly DebouncedJsonFile<Snapshot>? _file;
    private Snapshot? _normal;
    private readonly Window owner;

    internal WorkspaceBounds(Window window, string id, ConfigurationPersistence persistence)
    {
        owner = window;
        if (string.IsNullOrWhiteSpace(id) || id.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-' or '.'))
            || id.EndsWith('.')) return;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Digital.Workstation", "layouts", id, "window.json");
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        try
        {
            if (File.Exists(path))
            {
                var value = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), options);
                if (value?.Version > 1) return;
                if (value is { Version: 1, Width: > 0, Height: > 0 }) Restore(window, value);
            }
        }
        catch (Exception error)
        {
            Logger.Error(error, "Window position unavailable", nameof(WorkspaceBounds));
        }
        _file = persistence.CreateFile<Snapshot>(path, options);
        window.Opened += Opened;
    }

    private void Opened(object? sender, EventArgs args)
    {
        Capture(owner);
        owner.PositionChanged += Changed;
        owner.Resized += Changed;
        owner.PropertyChanged += PropertyChanged;
    }

    private void Changed(object? sender, EventArgs args) => Capture(owner);
    private void PropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (args.Property == Window.WindowStateProperty) Capture(owner);
    }

    public void Dispose()
    {
        owner.Opened -= Opened;
        owner.PositionChanged -= Changed;
        owner.Resized -= Changed;
        owner.PropertyChanged -= PropertyChanged;
        Capture(owner);
    }

    private void Restore(Window window, Snapshot value)
    {
        var screen = window.Screens.All.FirstOrDefault(s => s.WorkingArea.Contains(new PixelPoint(value.X, value.Y)))
            ?? window.Screens.Primary;
        if (screen == null) return;
        var area = screen.WorkingArea;
        var scale = screen.Scaling;
        window.Width = Math.Min(Math.Max(value.Width, window.MinWidth), area.Width / scale);
        window.Height = Math.Min(Math.Max(value.Height, window.MinHeight), area.Height / scale);
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint(
            Math.Clamp(value.X, area.X, Math.Max(area.X, area.Right - (int)(window.Width * scale))),
            Math.Clamp(value.Y, area.Y, Math.Max(area.Y, area.Bottom - (int)(window.Height * scale))));
        _normal = value with { X = window.Position.X, Y = window.Position.Y, Width = window.Width, Height = window.Height };
        if (value.Maximized) window.WindowState = WindowState.Maximized;
    }

    private void Capture(Window window)
    {
        if (!window.IsVisible || window.WindowState == WindowState.Minimized) return;
        if (window.WindowState == WindowState.Normal && window.ClientSize is { Width: > 0, Height: > 0 } size)
            _normal = new(1, window.Position.X, window.Position.Y, size.Width, size.Height, false);
        if (_normal != null) _file?.ScheduleSave(_normal with { Maximized = window.WindowState == WindowState.Maximized });
    }
}
