namespace DigitalWorkstation.Core.Services.Lifecycle;

public enum ExtensionLoadState { Pending, Loading, Loaded, Disabled, Missing, Conflict, Incompatible, Failed }

public sealed record ExtensionLoadResult(string Id, string Path, bool IsPlugin, ExtensionLoadState State,
    string? Reason = null);

public sealed class ExtensionLoadCatalog
{
    private readonly Dictionary<(string Id, string Path), ExtensionLoadResult> _records = [];
    public IReadOnlyList<ExtensionLoadResult> Results => _records.Values.ToArray();

    public void Record(string id, string path, bool plugin, ExtensionLoadState state, Exception? error = null)
    {
        _records[(id, path)] = new(id, path, plugin, state, error?.Message);
    }
}
