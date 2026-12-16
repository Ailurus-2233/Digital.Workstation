using System.Collections.Concurrent;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Framework.Commands;

internal sealed class CommandDispatcher : ICommandDispatcher
{
    private sealed record Entry(Func<CommandContext, CancellationToken, Task<bool>> Invoke,
        Func<CommandContext, bool>? Enabled);
    private readonly Dictionary<string, Entry> commands = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<(string Id, CommandContext Target), byte> running = new();
    private CommandContext current = new(null, null, null);
    public event Action? StateChanged;

    public void SetContext(CommandContext context)
    {
        if (current == context) return;
        current = context;
        Notify();
    }

    private void Notify()
    {
        foreach (var listener in StateChanged?.GetInvocationList() ?? [])
        {
            try { ((Action)listener)(); }
            catch (Exception error) { Logger.Error(error, "Command state", nameof(CommandDispatcher)); }
        }
    }

    public void Register(string id, Func<CommandContext, CancellationToken, Task<bool>> execute,
        Func<CommandContext, bool>? enabled = null)
    {
        if (string.IsNullOrWhiteSpace(id) || !commands.TryAdd(id, new(execute, enabled)))
            throw new InvalidDataException($"Invalid or duplicate command {id}");
    }

    public bool CanExecute(string id)
    {
        var target = current;
        if (!commands.TryGetValue(id, out var entry) || running.ContainsKey((id.ToUpperInvariant(), target))) return false;
        try { return entry.Enabled?.Invoke(target) ?? true; }
        catch (Exception error)
        {
            Logger.Error(error, id, nameof(CommandDispatcher));
            return false;
        }
    }

    public Task<CommandResult> ExecuteAsync(string id, CancellationToken token = default) =>
        commands.TryGetValue(id, out var command) ? DispatchAsync(id, command, token) : Task.FromResult(CommandResult.NotFound);

    internal async Task<bool> ExecuteAsync(string id, Func<Task<bool>> invoke) =>
        await DispatchAsync(id, new((_, _) => invoke(), null), default) == CommandResult.Succeeded;

    private async Task<CommandResult> DispatchAsync(string id, Entry entry, CancellationToken token)
    {
        var target = current;
        var key = (id.ToUpperInvariant(), target);
        if (token.IsCancellationRequested) return CommandResult.Cancelled;
        if (!running.TryAdd(key, 0)) return CommandResult.Busy;
        try
        {
            if (entry.Enabled?.Invoke(target) == false) return CommandResult.Disabled;
            Notify();
            return await entry.Invoke(target, token) ? CommandResult.Succeeded : CommandResult.Failed;
        }
        catch (OperationCanceledException) { return CommandResult.Cancelled; }
        catch (Exception error)
        {
            Logger.Error(error.GetBaseException(), id, nameof(CommandDispatcher));
            return CommandResult.Failed;
        }
        finally
        {
            running.TryRemove(key, out _);
            Notify();
        }
    }
}
