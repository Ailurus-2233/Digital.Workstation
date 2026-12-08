using DigitalWorkstation.Core.Services.Contributions;
using DigitalWorkstation.Core.Framework.Windows;
using System.Reflection;
using DigitalWorkstation.Core.Framework.Contributions;
using DigitalWorkstation.Core.Abstractions.Menus;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Menus;

/// <summary>
///     attribute 菜单注册：扫描程序集中标注 <see cref="MenuGroupAttribute" /> 的类，
///     把菜单类注册为 singleton，并为每个合法的 <see cref="MenuItemAttribute" /> 方法
///     生成一个 <see cref="IMenuItemContribution" /> 实现注册进容器。
///     扫描只在模块注册时发生一次；菜单类实例在启动准备时经容器解析一次，之后复用
/// </summary>
public static class MenuRegistration
{
    /// <summary>注册布局共享的退出和关于菜单。</summary>
    public static void RegisterApplicationMenus(this IContainerRegistry registry)
    {
        registry.Register<AboutWindow>();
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
                if (method.GetParameters().Length > 0 ||
                    (method.ReturnType != typeof(void) && method.ReturnType != typeof(Task)))
                {
                    Logger.Warning(
                        $"Menu method {type.FullName}.{method.Name} has an invalid signature; only parameterless void or Task methods are supported. Skipping",
                        nameof(MenuRegistration));
                    continue;
                }
                valid.Add((method, item!));
            }

            if (valid.Count == 0)
            {
                continue;
            }

            var menuType = type.AsType();
            registry.RegisterSingleton(menuType);
            foreach (var (method, item) in valid)
            {
                registry.RegisterShellContribution<IMenuItemContribution>(
                    provider => new ReflectedMenuItemContribution(provider.Resolve(menuType), method, item, group));
            }
        }
    }
}

/// <summary>
///     由 <see cref="MenuRegistration" /> 生成的菜单项贡献：包装菜单类实例与方法信息，
///     点击时反射调用；<c>Task</c> 方法异步等待，异常记日志不抛出
/// </summary>
internal sealed class ReflectedMenuItemContribution : IMenuItemContribution
{
    private readonly object _instance;
    private readonly MethodInfo _method;

    public ReflectedMenuItemContribution(object instance, MethodInfo method, MenuItemAttribute item,
        MenuGroupAttribute group)
    {
        _instance = instance;
        _method = method;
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
        Command = new DelegateCommand(Execute);
    }

    public string Title { get; }

    public string? IconPath { get; }

    public string Path { get; }

    public string? PathTitle { get; }

    public string? Group { get; }

    public int GroupOrder { get; }

    public int NodeOrder { get; }

    public int Order { get; }

    public System.Windows.Input.ICommand Command { get; }

    private void Execute()
    {
        _ = ExecuteAsync();
    }

    private async Task ExecuteAsync()
    {
        try
        {
            if (_method.Invoke(_instance, null) is Task task)
            {
                await task;
            }
        }
        catch (Exception exception)
        {
            var actual = exception is TargetInvocationException { InnerException: not null } invocation
                ? invocation.InnerException
                : exception;
            Logger.Error(actual, $"Menu command {_method.DeclaringType?.FullName}.{_method.Name} failed",
                nameof(ReflectedMenuItemContribution));
        }
    }
}
