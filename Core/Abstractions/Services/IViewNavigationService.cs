namespace DigitalWorkstation.Core.Abstractions.Services;

public enum NavigationResult { Opened, Activated, Closed, Unavailable, NotFound, Cancelled, Failed }

public sealed record DocumentRequest(string ViewId, string DocumentId, string Title, object Data);

public sealed record NavigationContext<T>(string ViewId, string? DocumentId, T Data, bool IsNewInstance);

public interface INavigationAware
{
    Task NavigateAsync(NavigationContext<object> context, CancellationToken token);
}

public interface INavigationAware<T> : INavigationAware
{
    Task OnNavigatedToAsync(NavigationContext<T> context, CancellationToken token);

    Task INavigationAware.NavigateAsync(NavigationContext<object> context, CancellationToken token) =>
        OnNavigatedToAsync(new(context.ViewId, context.DocumentId, (T)context.Data, context.IsNewInstance), token);
}

public interface IViewNavigationService
{
    Task<NavigationResult> OpenFeatureAsync(string featureId);
    Task<NavigationResult> OpenViewAsync(string viewId, object? data = null);
    Task<NavigationResult> OpenDocumentAsync(DocumentRequest document);
    Task<NavigationResult> CloseViewAsync(string viewId);
    Task<NavigationResult> CloseDocumentAsync(string viewId, string documentId);
    Task<NavigationResult> CloseDocumentsAsync(string viewId);
}
