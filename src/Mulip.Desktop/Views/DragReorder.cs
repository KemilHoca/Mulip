using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Liste ve ızgaralarda sürükleyerek sıralama. Satır, bırakıldığı satırın yerine geçer; hedef sürüklerken vurgulanır.
/// Klavyede karşılığı Alt + ok tuşlarıdır.
/// </summary>
public sealed class DragReorder
{
    private const double Threshold = 6;
    private const string TargetClass = "drop-target";

    private readonly ListBox _list;
    private readonly Func<bool> _isEnabled;
    private readonly Func<object, object, Task> _move;
    private object? _dragged;
    private Point _start;
    private bool _isDragging;
    private ListBoxItem? _target;

    private DragReorder(ListBox list, Func<bool> isEnabled, Func<object, object, Task> move)
    {
        _list = list;
        _isEnabled = isEnabled;
        _move = move;
        list.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => Stop(), RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    /// <param name="move">Sürüklenen ve hedef öğeyle çağrılır.</param>
    public static void Attach(ListBox list, Func<bool> isEnabled, Func<object, object, Task> move) => _ = new DragReorder(list, isEnabled, move);

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        Stop();

        // Satırın içindeki düğmeler kendi işini yapar.
        if (_isEnabled() && e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed && e.KeyModifiers == KeyModifiers.None
            && e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is null
            && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { } item)
        {
            (_dragged, _start) = (item.DataContext, e.GetPosition(_list));
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragged is null)
        {
            return;
        }

        var position = e.GetPosition(_list);
        if (!_isDragging)
        {
            if (Math.Abs(position.X - _start.X) + Math.Abs(position.Y - _start.Y) < Threshold)
            {
                return;
            }

            _isDragging = true;
            e.Pointer.Capture(_list);
            _list.Cursor = new Cursor(StandardCursorType.SizeAll);
        }

        SetTarget(_list.GetVisualDescendants().OfType<ListBoxItem>()
            .FirstOrDefault(item => item.IsVisible && new Rect(item.Bounds.Size).Contains(e.GetPosition(item))));
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var (dragged, target, isDragging) = (_dragged, _target?.DataContext, _isDragging);
        Stop();
        if (!isDragging)
        {
            return;
        }

        e.Pointer.Capture(null);
        e.Handled = true;
        if (dragged is not null && target is not null && !Equals(dragged, target))
        {
            _ = _move(dragged, target);
        }
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Alt || !_isEnabled() || _list.SelectedItem is not { } item)
        {
            return;
        }

        var step = e.Key switch { Key.Up or Key.Left => -1, Key.Down or Key.Right => 1, _ => 0 };
        var target = _list.SelectedIndex + step;
        if (step != 0)
        {
            e.Handled = true;
            if (target >= 0 && target < _list.ItemCount && _list.Items[target] is { } other)
            {
                _ = _move(item, other);
            }
        }
    }

    private void SetTarget(ListBoxItem? target)
    {
        _target?.Classes.Remove(TargetClass);
        _target = target;
        _target?.Classes.Add(TargetClass);
    }

    private void Stop()
    {
        SetTarget(null);
        if (_isDragging)
        {
            _list.Cursor = null;
        }

        (_dragged, _isDragging) = (null, false);
    }
}
