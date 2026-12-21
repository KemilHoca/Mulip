using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Liste ve ızgaralarda sürükleyerek sıralama. Satır, bırakıldığı satırın yerine geçer. Tek satır sürüklenirken diğer satırlar
/// yumuşakça yer açar (<see cref="RowShift"/>); birden çok satır sürüklenirken hedef vurgulanır. Sürüklenenin adı veya seçili
/// öğe sayısı imleci izler, bırakılamayan yerde imleç bunu gösterir.
/// Klavyede karşılığı Alt + ok tuşlarıdır.
/// </summary>
public sealed class DragReorder
{
    private const double Threshold = 6;
    private const string TargetClass = "drop-target";

    private static readonly AttachedProperty<DragReorder?> OwnerProperty = AvaloniaProperty.RegisterAttached<DragReorder, ListBox, DragReorder?>("Owner");

    private readonly ListBox _list;
    private readonly Func<bool> _isEnabled;
    private readonly Func<IReadOnlyList<object>, object, Task> _move;
    private readonly Func<IReadOnlyList<object>, string> _describe;
    private readonly TextBlock _previewText = new();
    private readonly Border _preview;
    private IReadOnlyList<object>? _dragged;
    private Point _start;
    private bool _isDragging;
    private ListBoxItem? _target;
    private bool _isShifted;

    private DragReorder(
        ListBox list, Func<bool> isEnabled, Func<IReadOnlyList<object>, object, Task> move, Func<IReadOnlyList<object>, string> describe)
    {
        _preview = new Border { Classes = { "drag-preview" }, Child = _previewText, IsHitTestVisible = false };
        _describe = describe;
        _list = list;
        _isEnabled = isEnabled;
        _move = move;
        list.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel);
        list.AddHandler(InputElement.PointerCaptureLostEvent, (_, _) => Stop(), RoutingStrategies.Bubble, handledEventsToo: true);
        list.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
    }

    /// <param name="move">Sürüklenenler ve hedef öğeyle çağrılır. Seçili satırlardan biri sürüklenirse seçimin hepsi taşınır.</param>
    /// <param name="describe">İmleci izleyen yazı.</param>
    public static void Attach(
        ListBox list, Func<bool> isEnabled, Func<IReadOnlyList<object>, object, Task> move, Func<IReadOnlyList<object>, string> describe) =>
        list.SetValue(OwnerProperty, new DragReorder(list, isEnabled, move, describe));

    /// <summary>Alt + ok, <paramref name="source"/> denetiminin bulunduğu listede seçili öğeyi taşır mı?</summary>
    public static bool TakesArrows(Visual? source) =>
        source?.FindAncestorOfType<ListBox>(includeSelf: true) is { SelectedItem: not null } list && list.GetValue(OwnerProperty)?._isEnabled() == true;

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        Stop();

        // Satırın içindeki düğmeler kendi işini yapar.
        if (_isEnabled() && e.GetCurrentPoint(_list).Properties.IsLeftButtonPressed && e.KeyModifiers == KeyModifiers.None
            && e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is null
            && source.FindAncestorOfType<ListBoxItem>(includeSelf: true) is { DataContext: { } content })
        {
            // Liste, basılan satırı birazdan tek başına seçer; seçim ondan önce alınır.
            var selected = _list.SelectedItems?.OfType<object>().ToList() ?? [];
            _dragged = selected.Count > 1 && selected.Contains(content) ? selected : [content];
            _start = e.GetPosition(_list);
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
            _previewText.Text = _describe(_dragged);
            OverlayLayer.GetOverlayLayer(_list)?.Children.Add(_preview);
        }

        // Kayan satırlar çizildikleri yeri değiştirir; hedef, satırların asıl (kaymamış) yerine göre bulunur.
        SetTarget(_list.GetVisualDescendants().OfType<ListBoxItem>()
            .FirstOrDefault(item => item.IsVisible && item.GetVisualParent() is { } panel && item.Bounds.Contains(e.GetPosition(panel))
                && item.DataContext is { } content && content.GetType() == _dragged[0].GetType() && !_dragged.Contains(content)));
        _list.Cursor = new Cursor(_target is null ? StandardCursorType.No : StandardCursorType.SizeAll);
        if (_preview.Parent is OverlayLayer layer)
        {
            var at = e.GetPosition(layer);
            Canvas.SetLeft(_preview, at.X + 16);
            Canvas.SetTop(_preview, at.Y + 16);
        }

        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var (dragged, target, isDragging) = (_dragged, _target?.DataContext, _isDragging);
        Stop(keepsShift: target is not null);
        if (!isDragging)
        {
            return;
        }

        e.Pointer.Capture(null);
        e.Handled = true;
        if (dragged is not null && target is not null)
        {
            _ = MoveAsync(dragged, target);
        }
    }

    /// <summary>Satırlar taşınana dek kaymış görünür; yoksa bir an eski yerlerine dönerlerdi.</summary>
    private async Task MoveAsync(IReadOnlyList<object> dragged, object target)
    {
        try
        {
            await _move(dragged, target);
        }
        finally
        {
            if (!_isDragging)
            {
                RowShift.Clear(_list);
            }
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
                _ = _move([item], other);
            }
        }
    }

    private void SetTarget(ListBoxItem? target)
    {
        if (_dragged is [var single] && _isDragging)
        {
            // Her fare hareketinde yeniden başlatılırsa kayma hiç bitmez.
            if (_isShifted && target == _target)
            {
                return;
            }

            _isShifted = true;
            var from = _list.Items.IndexOf(single);
            RowShift.Show(_list, from, target is null ? from : _list.IndexFromContainer(target));
            _target = target;
            return;
        }

        _target?.Classes.Remove(TargetClass);
        _target = target;
        _target?.Classes.Add(TargetClass);
    }

    private void Stop(bool keepsShift = false)
    {
        _target?.Classes.Remove(TargetClass);
        _target = null;
        if (_isDragging)
        {
            _list.Cursor = null;
            (_preview.Parent as OverlayLayer)?.Children.Remove(_preview);
            if (!keepsShift)
            {
                RowShift.Clear(_list);
            }
        }

        (_dragged, _isDragging, _isShifted) = (null, false, false);
    }
}
