using DigitalWorkstation.Core.Abstractions.Services;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Services.Contributions;

namespace DigitalWorkstation.Core.Services.Lifecycle;

/// <summary>
/// 保存模块服务的归属、启动顺序及停止责任。只有 Framework 可以启动或撤销一个批次。
/// </summary>
public sealed class ModuleServiceCatalog(IContainerProvider provider) : IDisposable
{
    private readonly Lock _gate = new();
    private readonly List<Registration> _registrations = [];
    private readonly HashSet<Type> _registeredTypes = [];
    private readonly List<StartedService> _started = [];
    private readonly HashSet<ContributionBatch> _startedBatches = [];
    private bool _disposed;

    internal void Register<TService>(IContainerRegistry registry, ContributionBatch batch)
        where TService : class, IExtensionService
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var type = typeof(TService);
            if (!_registeredTypes.Add(type))
                throw new InvalidOperationException($"Module service {type.FullName} is already registered.");

            try
            {
                registry.RegisterSingleton<TService>();
                _registrations.Add(new Registration(type, batch));
            }
            catch
            {
                _registeredTypes.Remove(type);
                throw;
            }
        }
    }

    internal async Task StartAsync(ContributionBatch batch, string ownerKey, bool isPlugin, CancellationToken token)
    {
        batch.CloseRegistration();
        Registration[] entries;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_startedBatches.Add(batch)) throw new InvalidOperationException(batch.Name);
            entries = _registrations.Where(item => item.Batch == batch).ToArray();
        }
        foreach (var entry in entries)
        {
            token.ThrowIfCancellationRequested();
            var service = (IExtensionService)provider.Resolve(entry.Type);
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                _started.Add(new(entry, service, ownerKey, isPlugin));
            }
            await service.StartAsync(token);
            Logger.Information($"Started {ownerKey}", nameof(ModuleServiceCatalog));
        }
    }

    internal async Task StopAsync(ContributionBatch? batch = null)
    {
        StartedService[] targets;
        lock (_gate)
        {
            if (batch == null) _disposed = true;
            targets = _started.Where(x => batch == null || x.Registration.Batch == batch).Reverse().ToArray();
            foreach (var target in targets) _started.Remove(target);
        }
        var timer = System.Diagnostics.Stopwatch.StartNew();
        foreach (var item in targets)
        {
            var remaining = 15000 - (int)timer.ElapsedMilliseconds;
            var stop = new CancellationTokenSource();
            try
            {
                if (remaining <= 0) stop.Cancel();
                var token = stop.Token;
                var task = Task.Run(() => item.Service.StopAsync(token));
                _ = task.ContinueWith(t => _ = t.Exception, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
                await task.WaitAsync(TimeSpan.FromMilliseconds(Math.Clamp(remaining, 0, 5000)));
            }
            catch (Exception error)
            {
                Logger.Error(error, $"Stop failed for {item.OwnerKey} after {timer.ElapsedMilliseconds} ms", nameof(ModuleServiceCatalog));
                _ = CancelAndDisposeAsync(stop, item.OwnerKey);
                continue;
            }
            stop.Dispose();
        }
    }

    private static async Task CancelAndDisposeAsync(CancellationTokenSource source, string owner)
    {
        try { await source.CancelAsync(); }
        catch (Exception error)
        {
            Logger.Error(error, $"Cancellation failed for {owner}", nameof(ModuleServiceCatalog));
        }
        finally
        {
            source.Dispose();
        }
    }

    public void Dispose() => _ = StopAsync();

    private sealed record Registration(Type Type, ContributionBatch Batch);
    private sealed record StartedService(Registration Registration, IExtensionService Service, string OwnerKey, bool IsPlugin);
}
