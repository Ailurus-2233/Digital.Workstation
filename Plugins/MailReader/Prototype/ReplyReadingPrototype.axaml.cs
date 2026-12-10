using DigitalWorkstation.MailReader.Reading;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace DigitalWorkstation.MailReader.Prototype;

public partial class ReplyReadingPrototype : UserControl
{
    private readonly List<(StackPanel Body, ContentControl Slot)> _parts = [];
    private readonly ReplyReadingViewModel reader = new();

    public ReplyReadingPrototype()
    {
        InitializeComponent();
        DataContext = reader;
        reader.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(reader.Mode)) SwitchMode();
            if (e.PropertyName == nameof(reader.SelectedIndex)) SelectPart();
        };
    }

    internal void SetSections(List<ReplySections.Section> sections, Action<StackPanel, IEnumerable<MailBlock>> render)
    {
        var ancestors = new Stack<(int Depth, StackPanel Panel)>();
        foreach (var part in sections)
        {
            var body = new StackPanel { Spacing = 8 };
            if (part.Envelope is { } envelope)
            {
                body.Children.Add(new QuotedEnvelopeView { DataContext = envelope });
                render(body, part.Blocks.Where(b => !QuotedEnvelope.IsField(b) && b.Kind != "quoted-marker")
                    .Select(b => b.Kind == "quote" ? b with { Kind = "paragraph" } : b));
            }
            else render(body, part.Blocks);
            while (ancestors.TryPeek(out var top) && (top.Depth > part.Depth || top.Depth == part.Depth && !part.Continuation))
                ancestors.Pop();
            var target = ancestors.TryPeek(out var parent) ? parent.Panel : Parts;
            if (part.Quoted && !(part.Continuation && parent.Depth == part.Depth))
            {
                var inner = new StackPanel { Spacing = 8 };
                target.Children.Add(new Expander { Header = new TextBlock { Text = part.Title, TextWrapping = TextWrapping.Wrap },
                    IsExpanded = part.Forward && ancestors.Count == 0, Content = inner,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch, HorizontalAlignment = HorizontalAlignment.Stretch });
                ancestors.Push((part.Depth, inner));
                target = inner;
            }
            var slot = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, Content = body };
            _parts.Add((body, slot));
            target.Children.Add(slot);
        }
        reader.SetSections(sections);
    }

    private void SwitchMode()
    {
        bool indexed = reader.IsIndexed;
        SelectedPart.Content = null;
        foreach (var (body, slot) in _parts) slot.Content = indexed ? null : body;
        SelectPart();
    }

    private void SelectPart()
    {
        var i = reader.SelectedIndex;
        if (reader.IsIndexed && i >= 0 && i < _parts.Count)
            SelectedPart.Content = _parts[i].Body;
    }
}
