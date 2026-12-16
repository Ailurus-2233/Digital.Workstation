using DigitalWorkstation.Core.Framework.Commands;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Framework.Windows;
using System.Reflection;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Menus;

/// <summary>
///     仅收集菜单展示信息和命令标识，执行统一交给调度器。
/// </summary>
public static class MenuRegistration
{
    /// <summary>注册布局共享的退出和关于菜单。</summary>
    public static void RegisterApplicationMenus(this IContainerRegistry registry)
    {
        registry.Register<AboutWindow>();
        registry.RegisterCommands(typeof(MenuRegistration).Assembly);
        registry.RegisterMenus(typeof(MenuRegistration).Assembly);
    }

    /// <summary>
    ///     扫描 <paramref name="assembly" /> 中的菜单类并注册。模块在自身 RegisterTypes 中调用，
    ///     传入本模块程序集；不做全局程序集扫描
    /// </summary>
    public static void RegisterMenus(this IContainerRegistry registry, Assembly assembly)
    {
        foreach (var type in assembly.DefinedTypes)
        {
            var group = type.GetCustomAttribute<MenuGroupAttribute>();
            if (group is null)
            {
                continue;
            }

            if (group.Path.Split('/', StringSplitOptions.TrimEntries).Any(segment => segment.Length == 0))
            {
                Logger.Warning($"Menu class {type.FullName} has an empty segment in path \"{group.Path}\"; skipping the class",
                    nameof(MenuRegistration));
                continue;
            }

            var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Select(method => (Method: method, Item: method.GetCustomAttribute<MenuItemAttribute>()))
                .Where(entry => entry.Item is not null)
                .ToArray();
            var valid = new List<(MethodInfo Method, MenuItemAttribute Item)>();
            foreach (var (method, item) in methods)
            {
                if (string.IsNullOrWhiteSpace(item?.CommandId ?? method.GetCustomAttribute<CommandAttribute>()?.Id))
                {
                    Logger.Warning(
                        $"Menu method {type.FullName}.{method.Name} has no command id. Skipping",
                        nameof(MenuRegistration));
                    continue;
                }
                valid.Add((method, item!));
            }

            if (valid.Count == 0)
            {
                continue;
            }

            foreach (var (method, item) in valid)
            {
                registry.RegisterShellContribution<IMenuItemContribution>(
                    provider => new ReflectedMenuItemContribution(method, item, group, provider.Resolve<ICommandDispatcher>()));
            }
        }
    }
}

/// <summary>
///     由 <see cref="MenuRegistration" /> 生成的菜单项贡献：包装菜单类实例与方法信息，
///     菜单和快捷键使用同一命令标识及执行状态
/// </summary>
internal sealed class ReflectedMenuItemContribution : IMenuItemContribution
{

    public ReflectedMenuItemContribution(MethodInfo method, MenuItemAttribute item,
        MenuGroupAttribute group, ICommandDispatcher dispatcher)
    {
        Title = ResourceText.Get(item.ResourceType, item.Title);
        IconPath = item.Icon;
        Path = group.Path;
        PathTitle = group is { ResourceType: { } resourceType, TitleKey: { } titleKey }
            ? ResourceText.Get(resourceType, titleKey)
            : null;
        Group = group.Group;
        GroupOrder = group.GroupOrder;
        NodeOrder = group.Order;
        Order = item.Order;
        var id = item.CommandId ?? method.GetCustomAttribute<CommandAttribute>()?.Id
            ?? throw new InvalidDataException($"Missing menu command {method.Name}");
        CommandId = id;
        Command = ReflectedCommandContribution.BindCommand(dispatcher, id);
    }

    public string CommandId { get; }
    public string Title { get; }

    public string? IconPath { get; }

    public string Path { get; }

    public string? PathTitle { get; }

    public string? Group { get; }

    public int GroupOrder { get; }

    public int NodeOrder { get; }

    public int Order { get; }

    public System.Windows.Input.ICommand Command { get; }

}
