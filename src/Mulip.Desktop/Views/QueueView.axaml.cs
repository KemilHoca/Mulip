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

    public QueueView()
    {
        InitializeComponent();

        // Liste ok tuşlarını kendisi kullanır; kısayollar ondan önce yakalanır.
        QueueList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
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

        // Satır taşınınca denetimi yeniden oluşabilir; fareyi bu yüzden listenin kendisi izler.
        e.Pointer.Capture(QueueList);
        e.Handled = true;
    }

    private void OnDragMoved(object? sender, PointerEventArgs e)
    {
        if (_draggedId is null || ViewModel is not { } viewModel)
        {
            return;
        }

        var target = QueueList.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault(item =>
            e.GetPosition(item) is { Y: >= 0 } position && position.Y < item.Bounds.Height);
        if (target?.DataContext is QueueRow row && row.Id != _draggedId)
        {
            Move(viewModel, IndexOf(viewModel, _draggedId), IndexOf(viewModel, row.Id));
        }
    }

    private void OnDragEnded(object? sender, PointerCaptureLostEventArgs e) => _draggedId = null;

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
