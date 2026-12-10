using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Media;

namespace DigitalWorkstation.MailReader.Reading;

// Use the same text layout for selection, wrapping and identifying the clicked glyph.
internal sealed class MailLinkText(Action<Uri> open) : SelectableTextBlock
{
    private sealed record Link(int Start, int End, Uri Address);
    private readonly List<Link> _links = [];
    private int _length;
    private Link? _pressed;
    private Point _pressPosition;
    private Link? _hover;
    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    internal void AddRun(Run run, string? address)
    {
        int end = _length + (run.Text?.Length ?? 0);
        if (end > _length && MailHtmlReader.TryWebLink(address, out var uri))
        {
            run.TextDecorations = Avalonia.Media.TextDecorations.Underline;
            run.Bind(TextElement.ForegroundProperty, this.GetResourceObservable("ToolBoxAccent"));
            if (_links.Count > 0 && _links[^1].End == _length && _links[^1].Address == uri)
                _links[^1] = _links[^1] with { End=end };
            else _links.Add(new(_length,end,uri!));
        }
        Inlines!.Add(run);
        _length = end;
    }

    private Link? LinkAt(Point position)
    {
        var hit = TextLayout.HitTestPoint(position);
        var index = hit.CharacterHit.FirstCharacterIndex;
        return hit.IsInside ? _links.FirstOrDefault(link => index >= link.Start && index < link.End) : null;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _pressPosition.X) > 4 || Math.Abs(position.Y - _pressPosition.Y) > 4)
            _pressed = null;
        SetHover(LinkAt(position));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pressed = null;
        SetHover(null);
    }

    private void SetHover(Link? link)
    {
        if (_hover == link) return;
        _hover = link;
        if (link == null) ClearValue(CursorProperty); else Cursor = Hand;
        ToolTip.SetTip(this,link?.Address.AbsoluteUri);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        _pressPosition = e.GetPosition(this);
        _pressed = e.ClickCount == 1 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ? LinkAt(_pressPosition) : null;
        base.OnPointerPressed(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        var pressed = _pressed;
        _pressed = null;
        base.OnPointerReleased(e);
        if (pressed != null && e.InitialPressMouseButton == MouseButton.Left && SelectionStart == SelectionEnd &&
            LinkAt(e.GetPosition(this)) == pressed) open(pressed.Address);
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.NavigationMethod == NavigationMethod.Tab && _links.Count > 0)
            SelectLink(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? _links[^1] : _links[0]);
    }

    private void SelectLink(Link link)
    {
        SelectionStart = link.Start;
        SelectionEnd = link.End;
        ToolTip.SetTip(this,link.Address.AbsoluteUri);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        int index = _links.FindIndex(link => link.Start == SelectionStart && link.End == SelectionEnd);
        int next = index + (e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1);
        if (index >= 0 && e.Key == Key.Enter)
        {
            open(_links[index].Address);
            e.Handled = true;
        }
        else if (index >= 0 && e.Key == Key.Tab && next >= 0 && next < _links.Count)
        {
            SelectLink(_links[next]);
            e.Handled = true;
        }
        else base.OnKeyDown(e);
    }
}
