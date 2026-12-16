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

public interface ICommandDispatcher
{
    Task<bool> ExecuteAsync(string id, Func<Task<bool>> invoke);
}
