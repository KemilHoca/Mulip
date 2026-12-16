using Avalonia;
using Avalonia.Controls;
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

    public CardGridView()
    {
        InitializeComponent();
        DragReorder.Attach(CardList, () => CanArrange, (dragged, target) => (dragged, target) switch
        {
            (CollectionCard card, CollectionCard other) when DataContext is CollectionPageViewModel page => page.MoveAsync(card, other),
            (CollectionCard card, CollectionCard other) when DataContext is FavoritesViewModel favorites => favorites.MoveAsync(card, other),
            _ => Task.CompletedTask,
        });
        CardList.Tapped += OnTapped;
        CardList.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        CardList.ContextMenu!.Opening += (_, e) =>
        {
            e.Cancel = Selected is null;
            EditItem.IsVisible = DeleteItem.IsVisible = Selected?.IsProtected == false;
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
        if (Selected is not { } card || e.Key is not (Key.Enter or Key.Delete) || (e.Key == Key.Delete && card.IsProtected))
        {
            return;
        }

        (e.Key == Key.Enter ? Actions?.OpenCommand : (System.Windows.Input.ICommand?)Actions?.DeleteCommand)?.Execute(card);
        e.Handled = true;
    }

    private void OnCardPlayClick(object? sender, RoutedEventArgs e) => Actions?.PlayCommand.Execute((sender as Control)?.DataContext);

    private void OnOpenClick(object? sender, RoutedEventArgs e) => Actions?.OpenCommand.Execute(Selected);

    private void OnPlayClick(object? sender, RoutedEventArgs e) => Actions?.PlayCommand.Execute(Selected);

    private void OnFavoriteClick(object? sender, RoutedEventArgs e) => Actions?.ToggleFavoriteCommand.Execute(Selected);

    private void OnEditClick(object? sender, RoutedEventArgs e) => Actions?.EditCommand.Execute(Selected);

    private void OnDeleteClick(object? sender, RoutedEventArgs e) => Actions?.DeleteCommand.Execute(Selected);
}
