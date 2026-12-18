using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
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

        // Panel daralıp genişleyince satırlar yeniden sarılır; çalan satır yine ortaya getirilir.
        Scroller.LayoutUpdated += OnScrollerLayoutUpdated;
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

        var offset = Math.Clamp(y, 0, Math.Max(0, Scroller.Extent.Height - Scroller.Viewport.Height));
        if (isAnimated && !viewModel.ReducesMotion)
        {
            SlideTo(offset);
        }
        else
        {
            _slide = null;
            Scroller.Offset = new Vector(0, offset);
        }
    }, DispatcherPriority.Background);

    /// <summary>Süren kaydırma: başlangıç, hedef ve başlama anı.</summary>
    private (double From, double To, long Started)? _slide;

    /// <summary>
    /// Listeyi 0,4 sn'de yumuşakça kaydırır. Avalonia'nın hazır geçişi (VectorTransition) bitince değeri bırakmadığı
    /// için sonraki kaydırmaları engelliyordu; kaydırma bu yüzden her ekran karesinde elle hesaplanır.
    /// </summary>
    private void SlideTo(double target)
    {
        var isRunning = _slide is not null;
        _slide = (Scroller.Offset.Y, target, Stopwatch.GetTimestamp());
        if (!isRunning)
        {
            TopLevel.GetTopLevel(this)?.RequestAnimationFrame(_ => Step());
        }
    }

    private void Step()
    {
        if (_slide is not { } slide)
        {
            return;
        }

        var progress = Math.Min(1, Stopwatch.GetElapsedTime(slide.Started).TotalMilliseconds / SlideMilliseconds);
        var eased = progress < 0.5 ? 4 * progress * progress * progress : 1 - (Math.Pow((-2 * progress) + 2, 3) / 2);
        Scroller.Offset = new Vector(0, slide.From + ((slide.To - slide.From) * eased));
        if (progress < 1 && TopLevel.GetTopLevel(this) is { } top)
        {
            top.RequestAnimationFrame(_ => Step());
        }
        else
        {
            _slide = null;
        }
    }

    private const double SlideMilliseconds = 400;

    private Size _laidOut;

    /// <summary>Satırların toplam boyu veya görünen alan değiştiyse (ör. panel genişliği) çalan satır yeniden ortalanır.</summary>
    private void OnScrollerLayoutUpdated(object? sender, EventArgs e)
    {
        var size = new Size(Scroller.Viewport.Width, Scroller.Extent.Height);
        if (size != _laidOut)
        {
            _laidOut = size;
            ScrollToActive(isAnimated: false);
        }
    }

    private void StopFollowing()
    {
        _slide = null;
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
