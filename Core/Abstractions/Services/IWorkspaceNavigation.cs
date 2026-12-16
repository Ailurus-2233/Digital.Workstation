namespace DigitalWorkstation.Core.Abstractions.Services;

public enum WorkspaceNavigationResult { Opened, Activated, Closed, Unavailable, NotFound, Cancelled, Failed }

public sealed record DocumentRequest(string ViewId, string DocumentId, string Title, object Model);

public interface IWorkspaceNavigation
{
    Task<WorkspaceNavigationResult> OpenAsync(string viewId);
    Task<WorkspaceNavigationResult> OpenDocumentAsync(DocumentRequest document);
    Task<WorkspaceNavigationResult> CloseDocumentsAsync(string viewId);
}
