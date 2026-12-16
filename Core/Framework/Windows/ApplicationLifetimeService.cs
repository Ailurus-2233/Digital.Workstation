using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Services;
using DigitalWorkstation.Core.Services.Lifecycle;
using DigitalWorkstation.Core.Services.Persistence;

namespace DigitalWorkstation.Core.Framework.Windows;

public sealed class ApplicationLifetimeService(
    ModuleServiceCatalog services, ConfigurationPersistence persistence)
    : IApplicationLifetimeService
{
    public ApplicationState State { get; private set; } = ApplicationState.Created;
    private Task<bool>? _exit;
    private Window? _workspace;
    private IClassicDesktopStyleApplicationLifetime? _desktop;
    private Func<Task>? _unbind;
    internal CancellationTokenSource Startup { get; } = new();

    internal void Begin(IClassicDesktopStyleApplicationLifetime desktop)
    {
        State = ApplicationState.Starting;
        _desktop = desktop;
        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        desktop.ShutdownRequested += (_, e) =>
        {
            if (State >= ApplicationState.Stopping) return;
            e.Cancel = true;
            _ = RequestExitAsync();
        };
    }

    internal void AttachSplash(Window splash)
    {
        splash.Closing += (_, e) =>
        {
            if ((_workspace != null && _desktop?.MainWindow == _workspace) || State >= ApplicationState.Stopping) return;
            e.Cancel = true;
            _ = RequestExitAsync();
        };
    }

    internal void Bind(Window window, Func<Task> unbind)
    {
        _workspace = window;
        _unbind = unbind;
        window.Closing += (_, e) =>
        {
            if (State >= ApplicationState.Stopping) return;
            e.Cancel = true;
            _ = RequestExitAsync();
        };
    }

    internal void Ready() => State = ApplicationState.Ready;

    public Task<bool> RequestExitAsync(bool restart = false)
    {
        if (!Dispatcher.UIThread.CheckAccess())
            return Dispatcher.UIThread.InvokeAsync(() => RequestExitAsync(restart));
        if (_exit is { IsCompleted: false }) return _exit;
        if (State >= ApplicationState.Stopping) return Task.FromResult(true);
        return _exit = ExitAsync(restart);
    }

    private async Task<bool> ExitAsync(bool restart)
    {
        var prior = State;
        State = ApplicationState.ExitRequested;
        await Task.Yield();
        try
        {
            var guard = _workspace as IWorkspaceCloseGuard ?? _workspace?.DataContext as IWorkspaceCloseGuard;
            if (guard != null && !await guard.ConfirmExitAsync())
                return false;
            if (restart && (!persistence.FlushPending() || !ApplicationRestarter.StartWaitingProcess()))
                return false;
        }
        catch (Exception error)
        {
            Logger.Error(error, "Exit preparation failed", nameof(ApplicationLifetimeService));
            return false;
        }
        finally
        {
            if (State == ApplicationState.ExitRequested) State = prior;
        }
        State = ApplicationState.Stopping;
        try { await Startup.CancelAsync(); }
        catch (Exception e) { Logger.Error(e, "Startup cancellation failed", nameof(ApplicationLifetimeService)); }
        try { if (_unbind != null) await _unbind(); }
        catch (Exception e) { Logger.Error(e, "Layout cleanup failed", nameof(ApplicationLifetimeService)); }
        await services.StopAsync();
        persistence.FlushPending();
        State = ApplicationState.Stopped;
        _desktop?.Shutdown();
        return true;
    }
}
