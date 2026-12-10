using CommunityToolkit.Mvvm.ComponentModel;

namespace DigitalWorkstation.MailReader.Inbox;

// Nodes always open an actual inbox message. The local Id remains the document/cache identity.
public sealed partial class MailThread(MailMessage message, string? missingAncestor = null) : ObservableObject
{
    public MailMessage Message { get; } = message;
    public bool IsGroup => missingAncestor != null;
    private string Key => IsGroup ? "thread:" + missingAncestor : Message.Id;
    public string SenderLabel => IsGroup ? Resources.MailResources.Conversation : Message.From;
    public string DateLabel => IsGroup ? Latest.ToLocalTime().ToString("g") : Message.DisplayDate;
    public List<MailThread> Children { get; } = [];
    [ObservableProperty] private bool isExpanded;
    public int Count => (IsGroup ? 0 : 1) + Children.Sum(n => n.Count);
    public string CountLabel => Children.Count == 0 ? "" : $"({Count})";
    private DateTimeOffset Latest => Children.Select(c => c.Latest).Append(Message.Date).Max();

    internal static MailThread[] Build(IReadOnlyList<MailMessage> messages, IEnumerable<MailThread> previous)
    {
        var expanded = previous.SelectMany(Flatten).Where(n => n.IsExpanded)
            .Select(n => n.Key).ToHashSet(StringComparer.Ordinal);
        var nodes = messages.Select(m => new MailThread(m) { IsExpanded = expanded.Contains(m.Id) }).ToArray();
        var known = nodes.Where(n => !string.IsNullOrWhiteSpace(n.Message.MessageId))
            .ToLookup(n => n.Message.MessageId!, StringComparer.Ordinal);
        var ids = known.Where(g => g.Count() == 1)
            .ToDictionary(g => g.Key, g => g.Single(), StringComparer.Ordinal);
        var parents = new Dictionary<MailThread, MailThread>();
        foreach (var node in nodes)
        {
            var candidates = (node.Message.ReferenceChain ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Reverse().Prepend(node.Message.InReplyTo);
            foreach (var id in candidates)
            {
                if (id is null || !ids.TryGetValue(id, out var parent) || parent == node) continue;
                var ancestor = parent;
                while (ancestor != node && parents.TryGetValue(ancestor, out var next)) ancestor = next;
                if (ancestor == node) continue;
                parents.Add(node, parent);
                parent.Children.Add(node);
                break;
            }
        }
        foreach (var n in nodes) n.Children.Sort((a, b) => a.Message.Date.CompareTo(b.Message.Date));
        var roots = nodes.Where(n => !parents.ContainsKey(n)).ToList();
        // Sibling replies can arrive without the original in the fetched window. Use a
        // disclosure-only group for the shared missing ancestor; it has no document to open.
        var orphans = roots.GroupBy(n => (n.Message.ReferenceChain ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault() ?? n.Message.InReplyTo).Where(g => !string.IsNullOrWhiteSpace(g.Key)
                && !known.Contains(g.Key!) && g.Count() > 1).ToArray();
        foreach (var g in orphans)
        {
            var children = g.OrderBy(n => n.Message.Date).ToList();
            var group = new MailThread(children[0].Message, g.Key);
            group.IsExpanded = expanded.Contains(group.Key);
            group.Children.AddRange(children);
            foreach (var child in children) roots.Remove(child);
            roots.Add(group);
        }
        return roots.OrderByDescending(n => n.Latest).ToArray();
    }

    internal static IEnumerable<MailThread> Flatten(MailThread root) =>
        root.Children.SelectMany(Flatten).Prepend(root);
}
