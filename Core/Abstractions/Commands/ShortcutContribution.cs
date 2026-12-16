namespace DigitalWorkstation.Core.Abstractions.Commands;

public enum ShortcutScope { Application, Layout, Feature, View }

public sealed record ShortcutContribution(string CommandId, string Gesture, ShortcutScope Scope, string? Target = null);

[AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
public sealed class ShortcutAttribute(string gesture, ShortcutScope scope, string? target = null) : Attribute
{
    public string Gesture { get; } = gesture;
    public ShortcutScope Scope { get; } = scope;
    public string? Target { get; } = target;
}

public enum CommandResult { Succeeded, Disabled, NotFound, Cancelled, Busy, Failed }
public sealed record CommandContext(string? FeatureId, string? ViewId, string? DocumentId);

public interface ICommandHandler
{
    Task ExecuteAsync(CommandContext context, CancellationToken token);
}

public interface ICommandDispatcher
{
    bool CanExecute(string id);
    Task<CommandResult> ExecuteAsync(string id, CancellationToken token = default);
    void Register(string id, Func<CommandContext, CancellationToken, Task<bool>> execute,
        Func<CommandContext, bool>? enabled = null);
    void SetContext(CommandContext context);
    event Action? StateChanged;
}
