using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace DigitalWorkstation.Core.Framework.Layout;

public readonly record struct MainTabMove(int FromIndex, int ToIndex);

public sealed class MainTabStrip : ListBox
{
    private static readonly DataFormat<string> DragFormat =
        DataFormat.CreateStringApplicationFormat("DigitalWorkstation.MainTab");

    public static readonly StyledProperty<ICommand?> MoveCommandProperty =
        AvaloniaProperty.Register<MainTabStrip, ICommand?>(nameof(MoveCommand));

    private object? _pressedTab;
    private Point _pressPosition;
    private object? _draggedTab;
    private (Control Item, bool After)? _preview;

    public MainTabStrip()
    {
        AddHandler(PointerPressedEvent, RememberTab, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, (_, _) => _pressedTab = null, RoutingStrategies.Tunnel);
        AddHandler(PointerMovedEvent, StartDrag, RoutingStrategies.Tunnel);
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragEnterEvent, UpdatePreview);
        AddHandler(DragDrop.DragOverEvent, UpdatePreview);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave);
        AddHandler(DragDrop.DropEvent, OnDrop);
    }

    protected override Type StyleKeyOverride => typeof(ListBox);

    public ICommand? MoveCommand
    {
        get => GetValue(MoveCommandProperty);
        set => SetValue(MoveCommandProperty, value);
    }

    private void RememberTab(object? sender, PointerPressedEventArgs e)
    {
        _pressedTab = null;
        if (Items.Count < 2 || e.Pointer.Type != PointerType.Mouse ||
            e.GetCurrentPoint(this).Properties.PointerUpdateKind != PointerUpdateKind.LeftButtonPressed ||
            e.Source is not Visual source || source.FindAncestorOfType<Button>(includeSelf: true) is not null)
            return;

        if (source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } item)
        {
            _pressedTab = ItemFromContainer(item);
            _pressPosition = e.GetPosition(this);
        }
    }

    private async void StartDrag(object? sender, PointerEventArgs e)
    {
        if (_pressedTab is not { } tab || e.Pointer.Type != PointerType.Mouse) return;
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _pressedTab = null;
            return;
        }
        if (Math.Abs(e.GetPosition(this).X - _pressPosition.X) < 4) return;

        _pressedTab = null;
        _draggedTab = tab;
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DragFormat, "move"));
        try
        {
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        }
        finally
        {
            _draggedTab = null;
            ClearMarker();
        }
    }

    private (Control Item, bool After)? GetDropTarget(double pointerX)
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (ContainerFromIndex(index) is not { } item) continue;
            var center = item.TranslatePoint(new Point(item.Bounds.Width / 2, 0), this);
            if (center is { } point && pointerX < point.X) return (item, false);
            if (index == Items.Count - 1) return (item, true);
        }
        return null;
    }

    private void UpdatePreview(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        e.DragEffects = DragDropEffects.None;
        if (_draggedTab is null || !Items.Contains(_draggedTab) || !e.DataTransfer.Contains(DragFormat))
        {
            ClearMarker();
            return;
        }

        // 事件坐标可能相对于随内容滚动的子控件，先记录指针在标签栏上的位置。
        var pointerX = e.GetPosition(this).X;
        if (Scroll is ScrollViewer viewer && viewer.Extent.Width > viewer.Viewport.Width)
        {
            var x = e.GetPosition(viewer).X;
            var offset = viewer.Offset;
            if (x < 16) viewer.LineLeft();
            else if (x > viewer.Bounds.Width - 16) viewer.LineRight();
            if (viewer.Offset != offset) viewer.UpdateLayout();
        }

        var target = GetDropTarget(pointerX);
        e.DragEffects = target.HasValue ? DragDropEffects.Move : DragDropEffects.None;
        if (_preview == target) return;
        ClearMarker();
        _preview = target;
        if (target is { } slot) slot.Item.Classes.Add(slot.After ? "drop-after" : "drop-before");
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        if (!new Rect(Bounds.Size).Contains(e.GetPosition(this))) ClearMarker();
    }

    private void OnDrop(object? sender, DragEventArgs e)
    {
        var target = _preview;
        ClearMarker();
        e.Handled = true;
        e.DragEffects = DragDropEffects.None;
        if (target is not { } slot || _draggedTab is null || !e.DataTransfer.Contains(DragFormat)
            || !new Rect(Bounds.Size).Contains(e.GetPosition(this))) return;
        var from = Items.IndexOf(_draggedTab);
        var anchor = IndexFromContainer(slot.Item);
        if (from < 0 || anchor < 0) return;
        var insertion = anchor + (slot.After ? 1 : 0);
        var move = new MainTabMove(from, insertion > from ? insertion - 1 : insertion);
        if (MoveCommand?.CanExecute(move) != true) return;
        MoveCommand.Execute(move);
        e.DragEffects = DragDropEffects.Move;
    }

    private void ClearMarker()
    {
        if (_preview is { } slot) slot.Item.Classes.Remove(slot.After ? "drop-after" : "drop-before");
        _preview = null;
    }
}
