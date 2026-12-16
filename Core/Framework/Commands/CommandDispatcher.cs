using System.Collections.Concurrent;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Framework.Commands;

internal sealed class CommandDispatcher : ICommandDispatcher
{
    private readonly ConcurrentDictionary<string, byte> _running = new(StringComparer.OrdinalIgnoreCase);

    public async Task<bool> ExecuteAsync(string id, Func<Task<bool>> invoke)
    {
        if (!_running.TryAdd(id, 0)) return false;
        try { return await invoke(); }
        catch (Exception error)
        {
            Logger.Error(error.GetBaseException(), id, nameof(CommandDispatcher));
            return false;
        }
        finally { _running.TryRemove(id, out _); }
    }
}
