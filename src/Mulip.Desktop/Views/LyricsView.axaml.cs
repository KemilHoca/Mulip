using System.ComponentModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Aktif satırı ortada tutar; kullanıcı kaydırınca takibi bırakır.</summary>
public sealed partial class LyricsView : UserControl
{
    private LyricsViewModel? _viewModel;
    private ArtworkSource? _shownArtwork;

    public LyricsView()
    {
        InitializeComponent();
        Backdrop.Background = new SolidColorBrush(LyricsTone.Default);
        Scroller.AddHandler(PointerWheelChangedEvent, (_, _) => StopFollowing(), RoutingStrategies.Tunnel);
        Scroller.AddHandler(PointerPressedEvent, OnScrollerPressed, RoutingStrategies.Tunnel);
        Scroller.AddHandler(InputElement.ScrollGestureEvent, (_, _) => StopFollowing(), RoutingStrategies.Tunnel);
        Scroller.AddHandler(KeyDownEvent, OnScrollerKeyDown, RoutingStrategies.Tunnel);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Connect(DataContext as LyricsViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Connect(null);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (this.IsAttachedToVisualTree())
        {
            Connect(DataContext as LyricsViewModel);
        }
    }

    private void Connect(LyricsViewModel? viewModel)
    {
        if (_viewModel == viewModel)
        {
            return;
        }

        _viewModel?.PropertyChanged -= OnViewModelChanged;
        _viewModel?.Watch(isVisible: false);
        _viewModel = viewModel;
        _viewModel?.PropertyChanged += OnViewModelChanged;
        _viewModel?.Watch(isVisible: true);
        ShowTone();
        ScrollToActive(isAnimated: false);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(LyricsViewModel.ActiveIndex) or nameof(LyricsViewModel.Lines))
        {
            ScrollToActive(isAnimated: e.PropertyName == nameof(LyricsViewModel.ActiveIndex));
        }
        else if (string.IsNullOrEmpty(e.PropertyName))
        {
            ShowTone();
        }
    }

    private void ShowTone()
    {
        if (_viewModel?.Artwork is var artwork && artwork == _shownArtwork)
        {
            return;
        }

        _shownArtwork = artwork;
        _ = ApplyAsync();

        async Task ApplyAsync()
        {
            var tone = await Task.Run(() => LyricsTone.From(artwork));
            if (_shownArtwork == artwork)
            {
                Backdrop.Background = new SolidColorBrush(tone);
            }
        }
    }

    /// <summary>Satırların boyu değiştiği için yerleşim bittikten sonra kaydırılır.</summary>
    private void ScrollToActive(bool isAnimated) => Dispatcher.UIThread.Post(() =>
    {
        if (_viewModel is not { IsFollowing: true } viewModel)
        {
            return;
        }

        var target = viewModel.ActiveIndex < 0 ? 0
            : LineList.ContainerFromIndex(viewModel.ActiveIndex) is { } line
                && line.TranslatePoint(new Point(0, line.Bounds.Height / 2), (Visual)Scroller.Content!) is { } middle
                ? middle.Y + LineList.Margin.Top - (Scroller.Viewport.Height / 2)
                : (double?)null;
        if (target is not { } y)
        {
            return;
        }

        Scroller.Transitions = isAnimated && !viewModel.ReducesMotion
            ? [new VectorTransition { Property = ScrollViewer.OffsetProperty, Duration = TimeSpan.FromMilliseconds(400), Easing = new CubicEaseInOut() }]
            : null;
        Scroller.Offset = new Vector(0, Math.Clamp(y, 0, Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height)));
    }, DispatcherPriority.Background);

    private void StopFollowing()
    {
        Scroller.Transitions = null;
        _viewModel?.StopFollowing();
    }

    private void OnScrollerPressed(object? sender, PointerPressedEventArgs e)
    {
        if ((e.Source as Visual)?.FindAncestorOfType<ScrollBar>(includeSelf: true) is not null)
        {
            StopFollowing();
        }
    }

    private void OnScrollerKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End or Key.Tab)
        {
            StopFollowing();
        }
    }
}
