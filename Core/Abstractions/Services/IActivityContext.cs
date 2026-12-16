namespace DigitalWorkstation.Core.Abstractions.Services;

/// <summary>当前业务目标。临时菜单、命令面板和浮层不改变它。</summary>
public sealed record ViewActivity(string? FeatureId, string? ViewId, string? DocumentId);

public interface IActivityContext
{
    ViewActivity Current { get; }
    event Action<ViewActivity>? Changed;
}
