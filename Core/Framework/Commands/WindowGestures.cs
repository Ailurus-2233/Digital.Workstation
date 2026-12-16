using Avalonia.Controls;
using Avalonia.Input;
using DigitalWorkstation.Core.Abstractions.Commands;
using DigitalWorkstation.Core.Common;

namespace DigitalWorkstation.Core.Framework.Commands;

internal interface IBoundGesture
{
    string? Gesture { get; set; }
}

public static class WindowGestures
{
    public static void Bind(Window window, IEnumerable<ICommandContribution> commands,
        Func<(string? Feature, string? View)> context, string layoutId)
    {
        var bindings = new List<(KeyGesture Key, ShortcutContribution Shortcut, ICommandContribution Command)>();
        foreach (var command in commands)
        {
            var shortcuts = command.Shortcuts.ToArray();
            if (command is IBoundGesture reflected) reflected.Gesture = null;
            foreach (var shortcut in shortcuts)
            {
                try
                {
                    if (shortcut.CommandId != command.Id || string.IsNullOrWhiteSpace(shortcut.Gesture) ||
                        !Enum.IsDefined(shortcut.Scope) ||
                        (shortcut.Scope >= ShortcutScope.Feature && string.IsNullOrWhiteSpace(shortcut.Target)))
                        throw new FormatException("Missing shortcut scope or target.");
                    var text = string.Join("+", shortcut.Gesture.Split('+').Select(part =>
                        part.Trim().Equals("Primary", StringComparison.OrdinalIgnoreCase)
                            ? OperatingSystem.IsMacOS() ? "Meta" : "Ctrl" : part.Trim()));
                    var key = KeyGesture.Parse(text);
                    if (key.Key == Key.None) throw new FormatException("Missing key.");
                    bindings.Add((key, shortcut, command));
                }
                catch (Exception error) when (error is FormatException or ArgumentException or OverflowException)
                {
                    Logger.Warning($"Invalid shortcut for {command.Id}: {error.Message}", nameof(WindowGestures));
                }
            }
        }

        foreach (var group in bindings.GroupBy(b => (b.Key.Key, b.Key.KeyModifiers)))
        {
            if (window.KeyBindings.Any(b => b.Gesture?.Key == group.Key.Key &&
                b.Gesture.KeyModifiers == group.Key.KeyModifiers))
            {
                Logger.Warning($"Reserved gesture {group.Key}", nameof(WindowGestures));
                continue;
            }

            var accepted = group.GroupBy(b => (b.Shortcut.Scope, b.Shortcut.Target))
                .Where(items =>
                {
                    var ids = items.Select(item => item.Command.Id).Distinct().ToArray();
                    if (items.Count() > 1)
                        Logger.Warning($"Duplicate gesture {group.Key}: {string.Join(", ", ids)}", nameof(WindowGestures));
                    return ids.Length == 1;
                })
                .Select(items => items.First()).OrderByDescending(item => item.Shortcut.Scope).ToArray();
            if (accepted.Length == 0) continue;
            foreach (var binding in accepted)
                if (binding.Command is IBoundGesture command)
                    command.Gesture ??= binding.Key.ToString();

            window.KeyBindings.Add(new KeyBinding
            {
                Gesture = accepted[0].Key,
                Command = new DelegateCommand(() =>
                {
                    var active = context();
                    var match = accepted.FirstOrDefault(item => item.Shortcut.Scope switch
                    {
                        ShortcutScope.View => item.Shortcut.Target == active.View,
                        ShortcutScope.Feature => item.Shortcut.Target == active.Feature,
                        ShortcutScope.Layout => item.Shortcut.Target == null || item.Shortcut.Target == layoutId,
                        _ => true
                    });
                    if (match.Command?.Command.CanExecute(null) == true) _ = match.Command.ExecuteAsync();
                })
            });
        }
    }
}
