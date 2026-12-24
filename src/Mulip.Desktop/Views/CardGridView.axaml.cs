using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Sanatçı, albüm ve liste kartları. Tıklama veya Enter sayfayı açar.</summary>
public sealed partial class CardGridView : UserControl
{
    public static readonly StyledProperty<IReadOnlyList<CollectionCard>?> CardsProperty =
        AvaloniaProperty.Register<CardGridView, IReadOnlyList<CollectionCard>?>(nameof(Cards));

    public static readonly StyledProperty<CollectionActions?> ActionsProperty =
        AvaloniaProperty.Register<CardGridView, CollectionActions?>(nameof(Actions));

    public static readonly StyledProperty<bool> CanArrangeProperty = AvaloniaProperty.Register<CardGridView, bool>(nameof(CanArrange));

    public static readonly StyledProperty<bool> IsShelfProperty = AvaloniaProperty.Register<CardGridView, bool>(nameof(IsShelf));

    private static readonly FuncTemplate<Panel?> TilesPanel = new(() => VirtualizingTilePanel.Create(270, "Tile.CardHeight"));
    private static readonly FuncTemplate<Panel?> ShelfPanel = new(() => VirtualizingTilePanel.Create(270, "Tile.CardHeight", isSingleRow: true));

    public CardGridView()
    {
        InitializeComponent();
        DragReorder.Attach(CardList, () => CanArrange, (dragged, target) => (dragged[0], target) switch
        {
            (CollectionCard card, CollectionCard other) when DataContext is CollectionPageViewModel page => page.MoveAsync(card, other),
            (CollectionCard card, CollectionCard other) when DataContext is FavoritesViewModel favorites => favorites.MoveAsync(card, other),
            _ => Task.CompletedTask,
        }, dragged => (dragged[0] as CollectionCard)?.Title ?? "");
        CardList.Tapped += OnTapped;
        CardList.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        RowFocus.Keep(CardList);
        CardList.ContextMenu!.Opening += (_, e) =>
        {
            e.Cancel = Selected is null;
            EditItem.IsVisible = DeleteItem.IsVisible = Selected?.IsProtected == false;
            ExportItem.IsVisible = Actions?.CanExport == true && Selected?.SongCount > 0;
        };
    }

    public IReadOnlyList<CollectionCard>? Cards
    {
        get => GetValue(CardsProperty);
        set => SetValue(CardsProperty, value);
    }

    public CollectionActions? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }

    public bool CanArrange
    {
        get => GetValue(CanArrangeProperty);
        set => SetValue(CanArrangeProperty, value);
    }

    /// <summary>Kartları tek satırda, yatay kaydırmayla gösterir.</summary>
    public bool IsShelf
    {
        get => GetValue(IsShelfProperty);
        set => SetValue(IsShelfProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsShelfProperty)
        {
            CardList.ItemsPanel = IsShelf ? ShelfPanel : TilesPanel;
            ScrollViewer.SetHorizontalScrollBarVisibility(CardList, IsShelf ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled);
        }
    }

    private CollectionCard? Selected => CardList.SelectedItem as CollectionCard;

    private void OnTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Visual source && source.FindAncestorOfType<Button>(includeSelf: true) is null
            && source.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is CollectionCard card)
        {
            Actions?.OpenCommand.Execute(card);
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (Selected is not { } card || e.Key is not (Key.Enter or Key.Delete or Key.F2) || (e.Key != Key.Enter && card.IsProtected))
        {
            return;
        }

        System.Windows.Input.ICommand? command = e.Key switch { Key.Enter => Actions?.OpenCommand, Key.F2 => Actions?.EditCommand, _ => Actions?.DeleteCommand };
        command?.Execute(card);
        e.Handled = true;
    }

    /// <summary>Kart çalıyorsa düğme duraklatır veya sürdürür; çalmıyorsa kartı baştan çalar.</summary>
    private void OnCardPlayClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Classes: var classes } && classes.Contains("now")
            && (TopLevel.GetTopLevel(this)?.DataContext as MainViewModel)?.Screen is ShellViewModel shell)
        {
            shell.Player.TogglePlayCommand.Execute(null);
        }
        else
        {
            Actions?.PlayCommand.Execute((sender as Control)?.DataContext);
        }
    }

    private void OnOpenClick(object? sender, RoutedEventArgs e) => Actions?.OpenCommand.Execute(Selected);

    private void OnPlayClick(object? sender, RoutedEventArgs e) => Actions?.PlayCommand.Execute(Selected);

    private void OnFavoriteClick(object? sender, RoutedEventArgs e) => Actions?.ToggleFavoriteCommand.Execute(Selected);

    private void OnEditClick(object? sender, RoutedEventArgs e) => Actions?.EditCommand.Execute(Selected);

    private void OnExportClick(object? sender, RoutedEventArgs e) => Actions?.ExportCommand.Execute(Selected);

    private void OnDeleteClick(object? sender, RoutedEventArgs e) => Actions?.DeleteCommand.Execute(Selected);
}
