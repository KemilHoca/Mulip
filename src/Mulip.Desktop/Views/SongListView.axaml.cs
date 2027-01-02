using System.ComponentModel;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Seçim, çift tıklama, klavye ve sürükleme hareketlerini ViewModel'e iletir; iş mantığı içermez.</summary>
public sealed partial class SongListView : UserControl
{
    private static readonly FuncTemplate<Panel?> RowsPanel = new(() => new VirtualizingStackPanel());
    private static readonly FuncTemplate<Panel?> TilesPanel = new(() => VirtualizingTilePanel.Create(168, "Tile.SongHeight"));

    private static readonly FuncTemplate<Panel?> ShelfPanel = new(() => VirtualizingTilePanel.Create(160, "Tile.SongHeight", isSingleRow: true));

    private SongListViewModel? _viewModel;
    private bool _isApplyingSelection;

    public SongListView()
    {
        InitializeComponent();
        SongList.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        SongList.ContainerPrepared += (_, e) => e.Container.Classes.Set("group", SongList.Items[e.Index] is SongGroup);
        RowFocus.Keep(SongList);
        DragReorder.Attach(SongList, () => _viewModel?.CanArrange == true, (dragged, target) =>
            target is SongRow other ? _viewModel!.MoveAsync([.. dragged.OfType<SongRow>().Select(row => row.Id)], other.Id) : Task.CompletedTask,
            dragged => _viewModel!.DescribeDrag([.. dragged.OfType<SongRow>()]));
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        Detach();
        _viewModel = DataContext as SongListViewModel;
        if (_viewModel is not null)
        {
            _viewModel.SelectionInvalidated += OnSelectionInvalidated;
            _viewModel.RevealRequested += OnRevealRequested;
            _viewModel.PropertyChanged += OnViewModelChanged;
            ApplyLayout();
            ApplySelection();
            Reveal();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ApplySelection();
        Reveal();
    }

    private void Detach()
    {
        _viewModel?.SelectionInvalidated -= OnSelectionInvalidated;
        _viewModel?.RevealRequested -= OnRevealRequested;
        _viewModel?.PropertyChanged -= OnViewModelChanged;
        _viewModel = null;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SongListViewModel.IsGrid))
        {
            ApplyLayout();
        }
    }

    private void ApplyLayout()
    {
        ScrollViewer.SetHorizontalScrollBarVisibility(SongList, _viewModel!.IsShelf ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        var panel = _viewModel.IsShelf ? ShelfPanel : _viewModel.IsGrid ? TilesPanel : RowsPanel;
        if (SongList.ItemsPanel != panel)
        {
            SongList.ItemsPanel = panel;
        }
    }

    private void OnSelectionInvalidated(object? sender, EventArgs e) => ApplySelection();

    private void OnRevealRequested(object? sender, EventArgs e) => Reveal();

    /// <summary>İstenen satıra kaydırır. Görünüm ekranda değilse istek açılınca yerine getirilir.</summary>
    private void Reveal()
    {
        if (!this.IsAttachedToVisualTree())
        {
            return;
        }

        // Yeni açılan sayfada satırlar yerleştikten sonra kaydırılır.
        Dispatcher.UIThread.Post(() =>
        {
            if (!this.IsAttachedToVisualTree() || _viewModel is not { } viewModel)
            {
                return;
            }

            if (viewModel.TakeStartsAtTop())
            {
                SongList.Scroll?.Offset = default;
            }
            else if (viewModel.TakeRevealed() is { } row)
            {
                SongList.ScrollIntoView(row);
            }
        }, DispatcherPriority.Loaded);
    }

    /// <summary>Liste yeniden kurulunca aynı şarkılar yeniden seçili gösterilir.</summary>
    private void ApplySelection()
    {
        if (_viewModel is not { } viewModel)
        {
            return;
        }

        _isApplyingSelection = true;
        try
        {
            var selected = viewModel.Selected.Select(song => song.Id).ToHashSet();
            SongList.Selection.BeginBatchUpdate();
            SongList.Selection.Clear();
            for (var index = 0; index < viewModel.Items.Count && selected.Count > 0; index++)
            {
                if (viewModel.Items[index] is SongRow row && selected.Remove(row.Id))
                {
                    SongList.Selection.Select(index);
                }
            }

            SongList.Selection.EndBatchUpdate();
        }
        finally
        {
            _isApplyingSelection = false;
        }
    }

    /// <summary>Başlıktaki çizgi sürüklenirken genişlik anında uygulanır, bırakınca bütün listeler için kaydedilir.</summary>
    private void OnColumnWidthsChanged(object? sender, ColumnWidthsChangedEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        _viewModel.ColumnWidths = e.Widths;
        if (e.IsFinal)
        {
            _viewModel.SaveColumnWidths();
        }
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_isApplyingSelection && _viewModel is { IsRefreshing: false } viewModel)
        {
            viewModel.SetSelection(SongList.SelectedItems!.OfType<SongRow>().Select(song => song.Id));
        }
    }

    /// <summary>Kapaktaki düğmeye art arda basmak çift tıklama sayılmaz; yoksa duraklatılan şarkı baştan başlardı.</summary>
    private void OnDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is null)
        {
            _viewModel?.PlayRowCommand.Execute((e.Source as Control)?.DataContext as SongRow);
        }
    }

    /// <summary>Enter çalar, Shift + Enter sıradaki yapar, Ctrl + Enter kuyruğa ekler, F2 düzenler, Delete siler.</summary>
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel?.SelectedSong is { } song)
        {
            var command = e.KeyModifiers == KeyModifiers.Shift ? _viewModel.PlayNextCommand
                : e.KeyModifiers == ShellView.CommandKey ? _viewModel.EnqueueCommand
                : null;
            if (command is null)
            {
                _viewModel.PlayRowCommand.Execute(song);
            }
            else if (command.CanExecute(null))
            {
                command.Execute(null);
            }

            e.Handled = true;
        }
        else if (e.Key == Key.F2 && _viewModel?.HasSelection == true)
        {
            _viewModel.EditCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && _viewModel?.HasSelection == true)
        {
            _viewModel.TrashCommand.Execute(null);
            e.Handled = true;
        }
    }
}

/// <summary>Öğeye ve görünüme göre satır, kart veya grup başlığı şablonunu seçer.</summary>
public sealed class SongTemplateSelector : IDataTemplate
{
    public IDataTemplate? Group { get; set; }

    public IDataTemplate? Row { get; set; }

    public IDataTemplate? Tile { get; set; }

    public bool Match(object? data) => data is SongRow or SongGroup;

    // Kart ve satır ayrı kaplardadır; hangi görünümde olunduğunu kabın kendisi bildiği için içerik orada seçilir.
    public Control Build(object? param) => param is SongGroup ? Group!.Build(param)! : new SongItem(Row!, Tile!);

    private sealed class SongItem(IDataTemplate row, IDataTemplate tile) : ContentControl
    {
        protected override Type StyleKeyOverride => typeof(ContentControl);

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ContentTemplate = this.FindAncestorOfType<VirtualizingTilePanel>() is null ? row : tile;
            this[!ContentProperty] = this[!DataContextProperty];
            base.OnAttachedToVisualTree(e);
        }
    }
}

/// <summary>Kalp düğmesinin ipucu: ekler mi, çıkarır mı?</summary>
public sealed class FavoriteTipConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Avalonia.Application.Current?.FindResource(LocalizationService.ResourcePrefix + (value is true ? "Favorite_Remove" : "Favorite_Add"));

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
