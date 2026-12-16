namespace DigitalWorkstation.Core.Abstractions.Services;

public enum ApplicationState { Created, Starting, Ready, ExitRequested, Stopping, Stopped }

public interface IApplicationLifetimeService
{
    ApplicationState State { get; }
    Task<bool> RequestExitAsync(bool restart = false);
}

public interface IWorkspaceCloseGuard
{
    Task<bool> ConfirmExitAsync();
}
