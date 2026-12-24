using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Kuyruk listesinin tıklama ve sıralama hareketlerini ViewModel'e iletir.</summary>
public sealed partial class QueueView : UserControl
{
    private readonly QueueRows _rows;
    private PlayerViewModel? _watched;
    private ObservableCollection<QueueRow>? _watchedQueue;
    private Guid? _draggedId;
    private int _dropIndex = -1;
    private int _clickCount;

    public QueueView()
    {
        InitializeComponent();
        _rows = new QueueRows(QueueList, Leaving);

        // Liste ok tuşlarını kendisi kullanır; kısayollar ondan önce yakalanır.
        QueueList.AddHandler(KeyDownEvent, OnListKeyDown, RoutingStrategies.Tunnel);
        QueueList.AddHandler(PointerPressedEvent, (_, e) => _clickCount = e.ClickCount, RoutingStrategies.Tunnel);
        QueueList.AddHandler(PointerReleasedEvent, OnDragReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    private PlayerViewModel? ViewModel => DataContext as PlayerViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Watch(ViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Watch(null);
        _rows.Finish();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
        {
            Watch(ViewModel);
        }
    }

    private void Watch(PlayerViewModel? viewModel)
    {
        _watched?.PropertyChanged -= OnPlayerChanged;
        _watchedQueue?.CollectionChanged -= OnQueueChanged;
        (_watched, _watchedQueue) = (viewModel, viewModel?.Queue);
        _watched?.PropertyChanged += OnPlayerChanged;
        _watchedQueue?.CollectionChanged += OnQueueChanged;
        ShowRows(animates: false);
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        // Bu değişiklik görünümü kaldırdıysa (ör. tam ekrandan çıkış) olay son kez gelir ama izlenen kalmamıştır.
        if (_watched is { } viewModel && !ReferenceEquals(_watchedQueue, viewModel.Queue))
        {
            _watchedQueue?.CollectionChanged -= OnQueueChanged;
            _watchedQueue = viewModel.Queue;
            _watchedQueue.CollectionChanged += OnQueueChanged;
            ShowRows(animates: true);
        }
    }

    private void OnQueueChanged(object? sender, NotifyCollectionChangedEventArgs e) => ShowRows(animates: true);

    /// <summary>Sürüklerken satırlar yerinde kalır; değişen sıra bırakınca gösterilir.</summary>
    private void ShowRows(bool animates)
    {
        if (_draggedId is null && _watched is { } viewModel)
        {
            _rows.Show([.. viewModel.Queue], animates && IsEffectivelyVisible);
        }
    }

    /// <summary>
    /// Tıklanan şarkıya geçer (karar: 22.12.2026). Çift tıklamanın ikinci basışı sayılmaz: satırlar kaydığı için imlecin altında artık
    /// başka bir şarkı vardır.
    /// </summary>
    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (_clickCount <= 1 && e.Source is Control { DataContext: QueueRow { IsCurrent: false } row } source
            && !source.GetSelfAndVisualAncestors().Any(visual => visual is Button or Border { Name: "Handle" }))
        {
            ViewModel?.PlayQueueItemCommand.Execute(row);
        }
    }

    private void OnHandlePressed(object? sender, PointerPressedEventArgs e)
    {
        _rows.Finish();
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
        if (_draggedId is not { } id)
        {
            return;
        }

        var from = _rows.Shown.ToList().FindIndex(row => row.Id == id);
        var target = QueueList.GetVisualDescendants().OfType<ListBoxItem>().FirstOrDefault(item =>
            item.GetVisualParent() is { } panel && e.GetPosition(panel) is var position
            && position.Y >= item.Bounds.Top && position.Y < item.Bounds.Bottom);

        // Çalan şarkı hep en başta kalır; önüne bırakılan satır onun hemen arkasına geçer.
        var first = _rows.Shown is [{ IsCurrent: true }, ..] ? 1 : 0;
        var drop = target is null ? from : Math.Max(first, QueueList.IndexFromContainer(target));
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
        // Sürüklerken şarkı değişmiş olabilir; hedef, sıra numarasıyla değil üstüne bırakılan satırla bulunur.
        var target = _dropIndex >= 0 && _dropIndex < _rows.Shown.Count ? _rows.Shown[_dropIndex].Id : (Guid?)null;
        EndDrag();
        var place = Move(viewModel, IndexOf(viewModel, id), IndexOf(viewModel, target));

        // Tutamağına basılan satır seçilir; sıralamaya klavyeyle de devam edilebilir.
        RowFocus.Set(QueueList, place);

        e.Handled = true;
    }

    /// <summary>
    /// Yalnız gerçekten sürükleme varsa biter: düz tıklama da buraya düşer. Yoksa tıklanan şarkıya geçerken fare bırakılınca
    /// satırların kayması yarıda silinirdi (22.12.2026, 10. madde).
    /// </summary>
    private void OnDragEnded(object? sender, PointerCaptureLostEventArgs e)
    {
        if (_draggedId is not null)
        {
            EndDrag();
        }
    }

    private void EndDrag()
    {
        _draggedId = null;
        _dropIndex = -1;
        RowShift.Clear(QueueList);
        ShowRows(animates: true);
    }

    /// <summary>Enter çalar, Delete çıkarır, Ctrl + Shift + Yukarı/Aşağı sıralar.</summary>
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
            var index = IndexOf(viewModel, row.Id);
            viewModel.RemoveQueueItemCommand.Execute(row);
            RowFocus.Set(QueueList, Math.Min(index, viewModel.Queue.Count - 1));
        }
        else if (RowFocus.MoveStep(e) is not 0 and var step)
        {
            var index = IndexOf(viewModel, row.Id);
            RowFocus.Set(QueueList, Move(viewModel, index, Math.Clamp(index + step, 0, viewModel.Queue.Count - 1)));
        }
        else
        {
            return;
        }

        e.Handled = true;
    }

    private static int Move(PlayerViewModel viewModel, int index, int target) =>
        index >= 0 && target >= 0 && index != target ? viewModel.MoveQueueItem(index, target) : index;

    private static int IndexOf(PlayerViewModel viewModel, Guid? id) => viewModel.Queue.ToList().FindIndex(row => row.Id == id);
}
