using System.ComponentModel;

namespace DigitalWorkstation.Core.Abstractions.Contributions;

public interface IToolViewBadge : INotifyPropertyChanged
{
    string? BadgeText { get; }
}

/// <summary>功能入口及其主视图，布局决定呈现方式。</summary>
public sealed class ToolViewContribution
{
    /// <summary>
    ///     稳定标识，全局唯一
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    ///     显示标题，已按当前 UI 区域性解析（非资源键）
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    ///     图标的 StreamGeometry path 字符串，由 PathIcon 消费并随主题变色；null = 无图标
    /// </summary>
    public required string? IconPath { get; init; }

    /// <summary>可选的动态图标角标。文本为空时隐藏。</summary>
    public IToolViewBadge? Badge { get; init; }

    /// <summary>
    ///     同一 Bar 内的默认排序权重，小者靠前
    /// </summary>
    public required int Order { get; init; }

    public string Description { get; set; } = "";
    public string Keywords { get; set; } = "";
    public bool IsNotificationCenter { get; init; }


    /// <summary>内容视图类型，经容器解析以支持依赖注入。</summary>
    public required Type ViewType { get; init; }
}
