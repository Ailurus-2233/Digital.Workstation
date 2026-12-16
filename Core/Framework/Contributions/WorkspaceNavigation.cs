using INavigationAware = DigitalWorkstation.Core.Abstractions.Services.INavigationAware;
using NavigationResult = DigitalWorkstation.Core.Abstractions.Services.NavigationResult;
using DigitalWorkstation.Core.Framework.Layout;
using Avalonia.Controls;
using Avalonia.Threading;
using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;


namespace DigitalWorkstation.Core.Framework.Contributions;

public interface ILayoutNavigator
{
    string PresentationSlot(string viewId, string? documentId);
    Task<NavigationResult> ShowFeatureAsync(string id);
    Task<NavigationResult> PresentAsync(string viewId, DocumentRequest? document, Func<bool> current);
    Task<bool> CloseAsync(string viewId, string? documentId, bool all);
}

public sealed class WorkspaceNavigation(IApplicationLifetimeService lifetime, IContainerProvider provider, ShellContributionCollector collector)
    : IViewNavigationService, IActivityContext, IAsyncDisposable
{
    private readonly Dictionary<string, Pending> _pending = [];
    private sealed record Pending(string Id, string? DocumentId, object? Data, CancellationTokenSource Source,
        TaskCompletionSource<NavigationResult> Completion);
    private ILayoutNavigator? _layout;
    private readonly Dictionary<(string Id, string? Document), Control> _views = [];
    public ViewActivity Current { get; private set; } = new(null, null, null);
    public event Action<ViewActivity>? Changed;

    // 仅接受已绑定布局及现存实例的报告，归属由贡献元数据决定。
    public void ReportActive(ILayoutNavigator sender, string? id, string? documentId = null)
    {
        if (!ReferenceEquals(_layout, sender)) return;
        if (id != null && !Contains(id, documentId)) return;
        var feature = id == null ? null :
            collector.GetMainViews().FirstOrDefault(view => view.Id == id)?.FeatureId ?? id;
        SetActivity(new(feature, id, documentId));
    }

    private void SetActivity(ViewActivity activity)
    {
        if (activity == Current) return;
        Current = activity;
        foreach (var handler in Changed?.GetInvocationList() ?? [])
        {
            try { ((Action<ViewActivity>)handler)(activity); }
            catch (Exception error) { Logger.Error(error, "Activity listener failed", nameof(WorkspaceNavigation)); }
        }
    }

    private void ActivatePage(object? sender, Avalonia.Input.PointerPressedEventArgs args)
    {
        if (_layout == null) return;
        foreach (var (key, view) in _views)
            if (ReferenceEquals(view, sender))
            {
                ReportActive(_layout, key.Id, key.Document);
                return;
            }
    }

    public ViewCloseCoordinator Closing { get; } = new();
    public void Bind(ILayoutNavigator layout) => _layout = layout;

    public Task<NavigationResult> OpenFeatureAsync(string featureId) => RunAsync(async layout =>
    {
        var feature = collector.GetFeatureViews().Features.SingleOrDefault(item => item.Id == featureId);
        if (feature == null)
            return NavigationResult.NotFound;
        if (collector.GetMainViews().Any(page => page.Id == featureId)) return await OpenViewAsync(featureId);
        var existing = Contains(featureId, null);
        var result = await layout.ShowFeatureAsync(featureId);
        if (result is not (NavigationResult.Opened or NavigationResult.Activated)) return result;
        return existing ? NavigationResult.Activated : NavigationResult.Opened;
    });

    public Task<NavigationResult> OpenViewAsync(string viewId, object? data = null) =>
        RunAsync(layout => OpenAsync(layout, viewId, null, data));

    public Task<NavigationResult> OpenDocumentAsync(DocumentRequest document) =>
        RunAsync(layout => OpenAsync(layout, document.ViewId, document, document.Data));

    private async Task<NavigationResult> OpenAsync(ILayoutNavigator layout, string id, DocumentRequest? document, object? data)
    {
        var metadata = collector.GetMainViews().SingleOrDefault(view => view.Id == id);
        if (metadata == null) return NavigationResult.NotFound;
        if (document == null ? metadata.DocumentType != null :
            string.IsNullOrWhiteSpace(document.DocumentId) || metadata.DocumentType?.IsInstanceOfType(data) != true)
            return NavigationResult.Failed;

        var slot = layout.PresentationSlot(id, document?.DocumentId);
        _pending.TryGetValue(slot, out var prior);
        if (prior != null && !prior.Source.IsCancellationRequested && prior.Id == id && prior.DocumentId == document?.DocumentId && ReferenceEquals(prior.Data, data))
            return await prior.Completion.Task;

        using var source = new CancellationTokenSource();
        var pending = new Pending(id, document?.DocumentId, data, source, new(TaskCreationOptions.RunContinuationsAsynchronously));
        _pending[slot] = pending;
        var key = (id, document?.DocumentId);
        Control? page = null;
        // 同一标识可能在一次等待期间被关闭并重新创建，旧请求不能提交到新实例。
        bool Current() => !source.IsCancellationRequested && lifetime.State == ApplicationState.Ready &&
            _layout == layout && (page == null || ReferenceEquals(_views.GetValueOrDefault(key), page));
        var result = NavigationResult.Failed;
        var created = false;
        try
        {
            if (prior != null)
            {
                try { prior.Source.Cancel(); }
                catch (Exception error) { Logger.Error(error, prior.Id, nameof(WorkspaceNavigation)); }
                await prior.Completion.Task;
            }
            if (!Current()) return result = NavigationResult.Cancelled;
            created = !Contains(id, document?.DocumentId);
            page = Resolve(id, metadata.ViewType, document);
            var editor = TabEditing.GetEditor(page);
            if (data != null && editor is not { HasUnsavedChanges: true } && editor?.PendingSave is not { IsCompleted: false })
            {
                var receiver = page.DataContext as INavigationAware ?? page as INavigationAware;
                if (receiver == null) return result = NavigationResult.Failed;
                await receiver.NavigateAsync(new(id, document?.DocumentId, data, created), source.Token);
            }
            if (!Current()) return result = NavigationResult.Cancelled;
            result = await layout.PresentAsync(id, document, Current);
            if (result is NavigationResult.Activated or NavigationResult.Opened)
                result = created ? NavigationResult.Opened : NavigationResult.Activated;
            return result;
        }
        catch (OperationCanceledException) when (source.IsCancellationRequested)
        {
            return result = NavigationResult.Cancelled;
        }
        finally
        {
            if (created && page != null && ReferenceEquals(_views.GetValueOrDefault(key), page) &&
                result is not (NavigationResult.Opened or NavigationResult.Activated))
                await ReleaseCoreAsync(id, document?.DocumentId, cancelRefresh: false);
            if (ReferenceEquals(_pending.GetValueOrDefault(slot), pending)) _pending.Remove(slot);
            pending.Completion.TrySetResult(result);
        }
    }

    public Task<NavigationResult> CloseViewAsync(string viewId) => CloseAsync(viewId, null, false);

    public Task<NavigationResult> CloseDocumentAsync(string viewId, string documentId) =>
        string.IsNullOrWhiteSpace(documentId) ? Task.FromResult(NavigationResult.Failed) : CloseAsync(viewId, documentId, false);

    public Task<NavigationResult> CloseDocumentsAsync(string viewId) => CloseAsync(viewId, null, true);

    private Task<NavigationResult> CloseAsync(string id, string? document, bool all) =>
        RunAsync(async layout =>
        {
            if (!_views.Keys.Any(key => key.Id == id && (all ? key.Document != null : key.Document == document)))
                return NavigationResult.NotFound;
            return await layout.CloseAsync(id, document, all) ? NavigationResult.Closed : NavigationResult.Cancelled;
        });

    private async Task<NavigationResult> RunAsync(Func<ILayoutNavigator, Task<NavigationResult>> action)
    {
        if (!Dispatcher.UIThread.CheckAccess())
            return await Dispatcher.UIThread.InvokeAsync(() => RunAsync(action));
        try
        {
            if (lifetime.State != ApplicationState.Ready || _layout == null) return NavigationResult.Unavailable;
            return await action(_layout);
        }
        catch (Exception error)
        {
            Logger.Error(error, "Workspace navigation failed", nameof(WorkspaceNavigation));
            return NavigationResult.Failed;
        }
    }

    public Control Resolve(string id, Type type, DocumentRequest? document = null)
    {
        var key = (id, document?.DocumentId);
        if (_views.TryGetValue(key, out var current)) return current;
        var view = (Control)provider.Resolve(type);
        try
        {
            view.AddHandler(Avalonia.Input.InputElement.PointerPressedEvent, ActivatePage,
                Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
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

    public ValueTask ReleaseAsync(string id, string? documentId = null) =>
        ReleaseCoreAsync(id, documentId, cancelRefresh: true);

    private async ValueTask ReleaseCoreAsync(string id, string? documentId, bool cancelRefresh)
    {
        if (!_views.Remove((id, documentId), out var view)) return;
        view.RemoveHandler(Avalonia.Input.InputElement.PointerPressedEvent, ActivatePage);
        if (cancelRefresh && _pending.Count != 0)
        {
            var match = _pending.FirstOrDefault(pair => pair.Value.Id == id && pair.Value.DocumentId == documentId);
            if (match.Value is { } pending)
            {
                _pending.Remove(match.Key);
                try { pending.Source.Cancel(); }
                catch (Exception error) { Logger.Error(error, id, nameof(WorkspaceNavigation)); }
            }
        }
        if (Current.ViewId == id && Current.DocumentId == documentId) SetActivity(new(null, null, null));
        try
        {
            if (view is IAsyncDisposable asyncView) await asyncView.DisposeAsync();
            else (view as IDisposable)?.Dispose();
        }
        catch (Exception error) { Logger.Error(error, id, nameof(WorkspaceNavigation)); }
    }

    public async ValueTask DisposeAsync()
    {
        var pending = _pending.Values.ToArray();
        foreach (var request in pending)
        {
            try { request.Source.Cancel(); }
            catch (Exception error) { Logger.Error(error, request.Id, nameof(WorkspaceNavigation)); }
        }
        try { await Task.WhenAll(pending.Select(item => item.Completion.Task)).WaitAsync(TimeSpan.FromSeconds(2)); }
        catch (TimeoutException error) { Logger.Error(error, "Navigation cancellation timed out", nameof(WorkspaceNavigation)); }
        foreach (var key in _views.Keys.ToArray()) await ReleaseAsync(key.Id, key.Document);
        _layout = null;
        Changed = null;
    }
}
