using DigitalWorkstation.Core.Services.Contributions;
using System.Reflection;
using System.Runtime.CompilerServices;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Common;
using DigitalWorkstation.Core.Resource;

namespace DigitalWorkstation.Core.Framework.Commands;

/// <summary>只扫描当前扩展。注册期间不创建命令宿主，首次执行时创建并缓存委托。</summary>
public static class CommandRegistration
{
    public static void RegisterCommands(this IContainerRegistry registry, Assembly assembly)
    {
        foreach (var type in assembly.DefinedTypes)
        {
            var handler = type.GetCustomAttribute<CommandAttribute>();
            if (handler != null && !type.IsAbstract && typeof(ICommandHandler).IsAssignableFrom(type))
            {
                registry.Register(type.AsType());
                registry.RegisterShellContribution<ICommandContribution>(provider =>
                    new ReflectedCommandContribution(handler, [], provider.Resolve<ICommandDispatcher>(),
                        async (context, token) =>
                        {
                            var instance = (ICommandHandler)provider.Resolve(type.AsType());
                            await instance.ExecuteAsync(context, token);
                            return true;
                        }));
            }

            var registered = false;
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var attribute = method.GetCustomAttribute<CommandAttribute>();
                if (attribute == null) continue;
                var args = method.GetParameters();
                if (method.ContainsGenericParameters || method.ReturnType == typeof(void) &&
                    (args.Length != 0 || method.IsDefined(typeof(AsyncStateMachineAttribute))) ||
                    method.ReturnType != typeof(void) && (method.ReturnType != typeof(Task) ||
                        args.Length > 1 || args.Length == 1 && args[0].ParameterType != typeof(CancellationToken)))
                {
                    Logger.Warning($"Invalid command method {type.FullName}.{method.Name}", nameof(CommandRegistration));
                    continue;
                }
                if (!registered) registry.RegisterSingleton(type.AsType());
                registered = true;
                registry.RegisterShellContribution<ICommandContribution>(provider =>
                {
                    var invoke = new Lazy<Func<CancellationToken, Task>>(() => Bind(provider.Resolve(type.AsType()), method));
                    return new ReflectedCommandContribution(attribute, method.GetCustomAttributes<ShortcutAttribute>(),
                        provider.Resolve<ICommandDispatcher>(), async (_, token) =>
                        {
                            await invoke.Value(token);
                            return true;
                        });
                });
            }
        }
    }

    private static Func<CancellationToken, Task> Bind(object host, MethodInfo method)
    {
        if (method.GetParameters().Length == 1) return method.CreateDelegate<Func<CancellationToken, Task>>(host);
        if (method.ReturnType == typeof(Task))
        {
            var action = method.CreateDelegate<Func<Task>>(host);
            return _ => action();
        }
        var run = method.CreateDelegate<Action>(host);
        return _ => { run(); return Task.CompletedTask; };
    }
}

internal sealed class ReflectedCommandContribution : ICommandContribution, IBoundGesture
{
    private readonly ICommandDispatcher dispatcher;
    internal Func<CommandContext, CancellationToken, Task<bool>> Invoke { get; }

    public ReflectedCommandContribution(CommandAttribute attribute, IEnumerable<ShortcutAttribute> gestures,
        ICommandDispatcher dispatcher, Func<CommandContext, CancellationToken, Task<bool>> invoke)
    {
        this.dispatcher = dispatcher;
        Invoke = invoke;
        Id = attribute.Id ?? throw new InvalidDataException("Missing command Id");
        Title = ResourceText.Get(attribute.ResourceType, attribute.Title);
        var shortcuts = gestures.Select(item => new ShortcutContribution(Id, item.Gesture, item.Scope, item.Target)).ToList();
        if (!string.IsNullOrWhiteSpace(attribute.Gesture)) shortcuts.Insert(0, new(Id, attribute.Gesture, ShortcutScope.Application));
        Shortcuts = shortcuts;
        Keywords = attribute.Keywords;
        ShowInPalette = attribute.ShowInPalette;
        Order = attribute.Order;
        IconPath = attribute.Icon;
        Command = BindCommand(dispatcher, Id);
    }

    internal static DelegateCommand BindCommand(ICommandDispatcher dispatcher, string id)
    {
        var command = new DelegateCommand(() => _ = dispatcher.ExecuteAsync(id), () => dispatcher.CanExecute(id));
        dispatcher.StateChanged += command.RaiseCanExecuteChanged;
        return command;
    }

    public string Keywords { get; }
    public bool ShowInPalette { get; }
    public string Id { get; }
    public string Title { get; }
    public string? Gesture { get; set; }
    public IReadOnlyList<ShortcutContribution> Shortcuts { get; }
    public int Order { get; }
    public string? IconPath { get; }
    public System.Windows.Input.ICommand Command { get; }
    public async Task<bool> ExecuteAsync() => await dispatcher.ExecuteAsync(Id) == CommandResult.Succeeded;
}
