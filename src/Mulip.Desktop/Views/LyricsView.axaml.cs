using System.ComponentModel;
using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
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
        else if (e.PropertyName == nameof(LyricsViewModel.ReducesMotion))
        {
            foreach (var line in LineList.GetVisualDescendants().OfType<TextBlock>())
            {
                FadeSmoothly(line);
            }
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
            // Kapak yoksa zemin seçilen vurgu rengindedir.
            var accent = (this.FindResource(ActualThemeVariant, "Brush.Accent") as ISolidColorBrush)?.Color;
            var tone = await Task.Run(() => LyricsTone.From(artwork) ?? (accent is { } color ? LyricsTone.From(color) : LyricsTone.Default));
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
            StopSliding();
            Scroller.Offset = new Vector(0, offset);
        }
    }, DispatcherPriority.Background);

    /// <summary>Süren kayma: başladığında kalan yol ve başlama anı.</summary>
    private (double Distance, long Started)? _slide;

    private static readonly TimeSpan SlideTime = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds(300);
    private static readonly Easing SlideEasing = new CubicEaseInOut();

    /// <summary>
    /// Listeyi yumuşakça kaydırır. Liste hemen yeni yerine konur, eski yerinden oraya kayışını ekran kartı çizer: arayüz o sırada
    /// başka iş yapsa da (satırların rengi, oynatıcının ilerlemesi) kayma takılmaz.
    /// </summary>
    private void SlideTo(double target)
    {
        var distance = target - Scroller.Offset.Y + Remaining();
        Scroller.Offset = new Vector(0, target);
        if (Math.Abs(distance) < 0.5 || ElementComposition.GetElementVisual(LineList) is not { } visual)
        {
            return;
        }

        _slide = (distance, Stopwatch.GetTimestamp());
        var slide = visual.Compositor.CreateVector3DKeyFrameAnimation();
        slide.Duration = SlideTime;
        slide.InsertKeyFrame(0, new Vector3D(0, distance, 0));
        slide.InsertKeyFrame(1, new Vector3D(0, 0, 0), SlideEasing);
        visual.StartAnimation("Translation", slide);
    }

    /// <summary>Önceki kaymanın daha gidilmemiş yolu; yeni kayma oradan sürer.</summary>
    private double Remaining() => _slide is { } slide
        ? slide.Distance * (1 - SlideEasing.Ease(Math.Min(1, Stopwatch.GetElapsedTime(slide.Started) / SlideTime)))
        : 0;

    private void StopSliding()
    {
        if (_slide is not null && ElementComposition.GetElementVisual(LineList) is { } visual)
        {
            // Süren hareket, bitmiş bir hareketle değiştirilir; liste yerinde kalır.
            var stop = visual.Compositor.CreateVector3DKeyFrameAnimation();
            stop.Duration = TimeSpan.FromMilliseconds(1);
            stop.InsertKeyFrame(1, new Vector3D(0, 0, 0));
            visual.StartAnimation("Translation", stop);
        }

        _slide = null;
    }

    private void OnLineAttached(object? sender, VisualTreeAttachmentEventArgs e) => FadeSmoothly((TextBlock)sender!);

    /// <summary>Satırın görünürlüğü değişince geçişi ekran kartı yapar; bütün satırlar her karede yeniden hesaplanmaz.</summary>
    private void FadeSmoothly(TextBlock line)
    {
        if (ElementComposition.GetElementVisual(line) is not { } visual)
        {
            return;
        }

        if (_viewModel?.ReducesMotion ?? (DataContext as LyricsViewModel)?.ReducesMotion ?? true)
        {
            visual.ImplicitAnimations = null;
            return;
        }

        var fade = visual.Compositor.CreateScalarKeyFrameAnimation();
        fade.Target = "Opacity";
        fade.Duration = FadeTime;
        fade.InsertExpressionKeyFrame(1, "this.FinalValue");
        var animations = visual.Compositor.CreateImplicitAnimationCollection();
        animations["Opacity"] = fade;
        visual.ImplicitAnimations = animations;
    }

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
        StopSliding();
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
