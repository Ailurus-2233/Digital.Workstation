namespace DigitalWorkstation.Core.Abstractions.Services;

/// <summary>启动在 UI 线程进入，持续工作由服务自行跟踪。停止令牌独立于启动令牌。</summary>
public interface IExtensionService
{
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}
