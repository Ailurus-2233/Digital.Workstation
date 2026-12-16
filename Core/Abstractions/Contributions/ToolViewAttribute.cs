namespace DigitalWorkstation.Core.Abstractions.Contributions;

/// <summary>声明功能入口和主视图。具体呈现位置由当前布局决定。</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ToolViewAttribute(string id, Type resourceType, string titleKey) : Attribute
{
    /// <summary>
    ///     稳定标识，全局唯一，约定模块名前缀（如 "shell.outline"）
    /// </summary>
    public string Id { get; } = id;

    /// <summary>
    ///     标题资源所属类型，其全名与程序集定位资源
    /// </summary>
    public Type ResourceType { get; } = resourceType;

    /// <summary>
    ///     显示标题的资源键，注册时从 ResourceType 解析，缺键回退键名本身
    /// </summary>
    public string TitleKey { get; } = titleKey;

    /// <summary>
    ///     图标的 StreamGeometry path 字符串（取 Icons 常量）；null = 无图标
    /// </summary>
    public string? Icon { get; set; }

    public string Description { get; set; } = "";
    public string Keywords { get; set; } = "";
    public int Order { get; set; }
}
