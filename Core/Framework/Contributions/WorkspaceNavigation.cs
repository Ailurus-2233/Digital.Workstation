using Avalonia.Controls;
using Avalonia.Threading;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;


namespace DigitalWorkstation.Core.Framework.Contributions;

public interface ILayoutNavigator
{
    Task<WorkspaceNavigationResult> PresentAsync(string viewId, DocumentRequest? document, Func<bool> current);
    Task<bool> CloseDocumentsAsync(string viewId);
}

public sealed class WorkspaceNavigation(IApplicationLifetimeService lifetime, IContainerProvider provider, ShellContributionCollector collector)
    : IWorkspaceNavigation, IDisposable
{
    private long _request;
    private ILayoutNavigator? _layout;
    private readonly Dictionary<(string Id, string? Document), Control> _views = [];
    private readonly SemaphoreSlim _gate = new(1);
    public void Bind(ILayoutNavigator layout) => _layout = layout;

    public Task<WorkspaceNavigationResult> OpenAsync(string viewId) => QueueOpen(viewId, null);

    public Task<WorkspaceNavigationResult> OpenDocumentAsync(DocumentRequest document) => QueueOpen(document.ViewId, document);

    private Task<WorkspaceNavigationResult> QueueOpen(string id, DocumentRequest? document)
    {
        var request = Interlocked.Increment(ref _request);
        return RunAsync(layout => PresentAsync(layout, id, document, request));
    }

    private Task<WorkspaceNavigationResult> PresentAsync(ILayoutNavigator layout, string viewId, DocumentRequest? request, long generation)
    {
        bool Current() => generation == Volatile.Read(ref _request) && lifetime.State == ApplicationState.Ready;
        if (!Current()) return Task.FromResult(WorkspaceNavigationResult.Cancelled);
        var metadata = collector.GetMainViews().SingleOrDefault(view => view.Id == viewId);
        if (metadata == null) return Task.FromResult(WorkspaceNavigationResult.NotFound);
        if (request == null ? metadata.DocumentType != null :
            string.IsNullOrWhiteSpace(request.DocumentId) || metadata.DocumentType?.IsInstanceOfType(request.Model) != true)
            return Task.FromResult(WorkspaceNavigationResult.Failed);
        return layout.PresentAsync(viewId, request, Current);
    }

    public Task<WorkspaceNavigationResult> CloseDocumentsAsync(string viewId) =>
        RunAsync(async layout => await layout.CloseDocumentsAsync(viewId)
            ? WorkspaceNavigationResult.Closed : WorkspaceNavigationResult.Cancelled);

    private async Task<WorkspaceNavigationResult> RunAsync(Func<ILayoutNavigator, Task<WorkspaceNavigationResult>> action)
    {
        if (!Dispatcher.UIThread.CheckAccess())
            return await Dispatcher.UIThread.InvokeAsync(() => RunAsync(action));
        if (lifetime.State != ApplicationState.Ready || _layout == null) return WorkspaceNavigationResult.Unavailable;
        await _gate.WaitAsync();
        try
        {
            if (lifetime.State != ApplicationState.Ready || _layout == null) return WorkspaceNavigationResult.Unavailable;
            return await action(_layout);
        }
        catch (Exception error)
        {
            Logger.Error(error, "Workspace navigation failed", nameof(WorkspaceNavigation));
            return WorkspaceNavigationResult.Failed;
        }
        finally { _gate.Release(); }
    }

    public Control Resolve(string id, Type type, DocumentRequest? document = null)
    {
        var key = (id, document?.DocumentId);
        if (_views.TryGetValue(key, out var current)) return current;
        var view = (Control)provider.Resolve(type);
        try
        {
            if (document != null) view.DataContext = document.Model;
            _views.Add(key, view);
            return view;
        }
        catch
        {
            (view as IDisposable)?.Dispose();
            throw;
        }
    }

    public bool Contains(string id, string? document) => _views.ContainsKey((id, document));

    public IEnumerable<Control> Views => _views.Values;

    public void Release(string id, string? documentId = null)
    {
        if (!_views.Remove((id, documentId), out var view)) return;
        try { (view as IDisposable)?.Dispose(); }
        catch (Exception error) { Logger.Error(error, id, nameof(WorkspaceNavigation)); }
    }

    public void Dispose()
    {
        _layout = null;
        foreach (var key in _views.Keys.ToArray()) Release(key.Id, key.Document);
    }
}
