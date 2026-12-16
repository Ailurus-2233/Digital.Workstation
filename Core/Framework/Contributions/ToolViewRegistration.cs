using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Framework.Menus;
using DigitalWorkstation.Core.Services.Contributions;
using System.Reflection;
using Avalonia.Controls;
using DigitalWorkstation.Core.Abstractions.Contributions;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Contributions;

/// <summary>
///     attribute 工具视图注册：扫描程序集中标注 <see cref="ToolViewAttribute" /> 的 View 类，
///     为每个合法类生成一个 <see cref="ToolViewContribution" /> 元数据注册进容器，并注册 View 类型本身。
///     扫描只在模块注册时发生一次；不做全局程序集扫描
/// </summary>
public static class ToolViewRegistration
{
    /// <summary>
    ///     扫描 <paramref name="assembly" /> 中的工具视图、菜单和命令，由启动协调器调用，
    ///     传入本模块程序集
    /// </summary>
    internal static void RegisterExtensionContributions(this IContainerRegistry registry, Assembly assembly)
    {
        registry.RegisterCommands(assembly);
        registry.RegisterMenus(assembly);
        var seenIds = new HashSet<string>();
        foreach (var type in assembly.DefinedTypes)
        {
            var attribute = type.GetCustomAttribute<ToolViewAttribute>();
            if (attribute is null)
            {
                continue;
            }

            if (type.IsAbstract || !typeof(Control).IsAssignableFrom(type))
            {
                throw new InvalidDataException($"Invalid tool view {type.FullName}");
            }

            if (!seenIds.Add(attribute.Id))
            {
                throw new InvalidDataException($"Duplicate tool view ID {attribute.Id}");
            }

            var viewType = type.AsType();
            registry.Register(viewType);
            var metadata = new ToolViewContribution
            {
                Id = attribute.Id,
                Description = attribute.Description,
                Keywords = attribute.Keywords,
                Title = ResourceText.Get(attribute.ResourceType, attribute.TitleKey),
                IconPath = attribute.Icon,
                Order = attribute.Order,
                ViewType = viewType
            };
            registry.RegisterShellContribution<ToolViewContribution>( _ => metadata);
        }
    }
}
