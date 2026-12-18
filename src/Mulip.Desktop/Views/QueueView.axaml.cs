using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Kuyruk listesinin çift tıklama ve sıralama hareketlerini ViewModel'e iletir.</summary>
public sealed partial class QueueView : UserControl
{
    private Guid? _draggedId;
    private int _dropIndex = -1;

    public QueueView()
    {
        InitializeComponent();

        // Liste ok tuşlarını kendisi kullanır; kısayollar ondan önce yakalanır.
        QueueList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        QueueList.AddHandler(PointerReleasedEvent, OnDragReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private PlayerViewModel? ViewModel => DataContext as PlayerViewModel;

    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Control)?.DataContext is QueueRow row)
        {
            ViewModel?.PlayQueueItemCommand.Execute(row);
        }
    }

    private void OnHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        _draggedId = ((sender as Control)?.DataContext as QueueRow)?.Id;
        _dropIndex = -1;

        // Satır taşınınca denetimi yeniden oluşabilir; fareyi bu yüzden listenin kendisi izler.
        e.Pointer.Capture(QueueList);
        e.Handled = true;
    }

    /// <summary>
    /// Sürüklerken satır taşınmaz; diğer satırlar yer açar (<see cref="RowShift"/>). Taşıma fare bırakılınca yapılır.
    /// Hedef, satırların asıl (kaymamış) yerine göre bulunur; yoksa kayan satır hedefi sürekli değiştirirdi.
    /// </summary>
    private void OnDragMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedId is null || ViewModel is not { } viewModel)
        {
            return;
        }

        var from = IndexOf(viewModel, _draggedId);
        var target = QueueList.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault(item =>
            item.GetVisualParent() is { } panel && e.GetPosition(panel) is var position
            && position.Y >= item.Bounds.Top && position.Y < item.Bounds.Bottom);
        var drop = target is null ? from : QueueList.IndexFromContainer(target);
        if (drop >= 0 && drop != _dropIndex)
        {
            _dropIndex = drop;
            RowShift.Show(QueueList, from, drop);
        }
    }

    private void OnDragReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_draggedId is not { } id || ViewModel is not { } viewModel)
        {
            return;
        }

        // Taşıma aynı anda yapıldığı için satırlar önce yerine döner, arada ekran çizilmez.
        var drop = _dropIndex;
        EndDrag();
        if (drop >= 0)
        {
            Move(viewModel, IndexOf(viewModel, id), drop);
        }

        e.Handled = true;
    }

    private void OnDragEnded(object? sender, PointerCaptureLostEventArgs e) => EndDrag();

    private void EndDrag()
    {
        _draggedId = null;
        _dropIndex = -1;
        RowShift.Clear(QueueList);
    }

    /// <summary>Enter çalar, Delete çıkarır, Alt + Yukarı/Aşağı sıralar.</summary>
    private void OnListKeyDown(object? sender, KeyEventArgs e)
    {
        if (QueueList.SelectedItem is not QueueRow row || ViewModel is not { } viewModel || e.Source is Button)
        {
            return;
        }

        if (e.Key == Key.Enter)
        {
            viewModel.PlayQueueItemCommand.Execute(row);
        }
        else if (e.Key == Key.Delete)
        {
            viewModel.RemoveQueueItemCommand.Execute(row);
        }
        else if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down)
        {
            var index = QueueList.SelectedIndex;
            var target = Math.Clamp(index + (e.Key == Key.Up ? -1 : 1), 0, viewModel.Queue.Count - 1);
            Move(viewModel, index, target);
            QueueList.SelectedIndex = target;
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private static void Move(PlayerViewModel viewModel, int index, int target)
    {
        if (index >= 0 && target >= 0 && index != target)
        {
            viewModel.MoveQueueItem(index, target);
        }
    }

    private static int IndexOf(PlayerViewModel viewModel, Guid? id) => viewModel.Queue.ToList().FindIndex(row => row.Id == id);
}
