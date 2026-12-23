using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Mulip.Core.Playback;
using Mulip.Desktop.ViewModels;
using Avalonia.VisualTree;
using System.ComponentModel;

namespace Mulip.Desktop.Views;

/// <summary>
/// Çalan şarkının kapağındaki hoparlör. Çalarken ses dalgaları açılıp kısılıyormuş gibi sırayla belirir; hareket azaltma
/// açıkken durgun çizilir. Şarkı duraklatılınca hoparlörün yerini oynat üçgeni alır.
/// </summary>
public sealed class PlayingIndicator : Control
{
    public static readonly StyledProperty<bool> IsActiveProperty = AvaloniaProperty.Register<PlayingIndicator, bool>(nameof(IsActive));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<PlayingIndicator>();

    /// <summary>
    /// Verilirse gösterge kendini yönetir: kuyruk bu listeden (albüm, sanatçı, liste…) çalınıyorsa görünür, çalarken hareket
    /// eder ve içinde durduğu düğmeye <c>now</c> sınıfını koyar (düğme hep görünür, oynat üçgeni gizlenir).
    /// </summary>
    public static readonly StyledProperty<QueueSource?> SourceProperty = AvaloniaProperty.Register<PlayingIndicator, QueueSource?>(nameof(Source));

    /// <summary>Dalgaların bir kez açılıp kısılma süresi.</summary>
    private static readonly TimeSpan Cycle = TimeSpan.FromMilliseconds(1100);

    private static readonly Geometry Body = Geometry.Parse("M4,9.5 L7.5,9.5 L12,5.5 L12,18.5 L7.5,14.5 L4,14.5 Z");
    private static readonly Geometry Near = Geometry.Parse("M15.5,9 A4.5,4.5 0 0 1 15.5,15");
    private static readonly Geometry Far = Geometry.Parse("M18,6.5 A8,8 0 0 1 18,17.5");

    /// <summary>Icon.Play ile aynı üçgen.</summary>
    private static readonly Geometry Triangle = Geometry.Parse("M8,5 L19,12 L8,19 Z");

    private long? _start;
    private TimeSpan _elapsed;
    private bool _isFrameRequested;

    static PlayingIndicator() => AffectsRender<PlayingIndicator>(IsActiveProperty, ForegroundProperty);

    public bool IsActive
    {
        get => GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public QueueSource? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Kuyruğun kaynağını izlemek için oynatıcı; pencerenin açık çalışma alanından bulunur.</summary>
    private PlayerViewModel? _player;

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Dalgalar şu an hareket ediyor mu?</summary>
    public bool IsWaving => IsActive && IsEffectivelyVisible && !RowShift.IsMotionReduced(this);

    /// <summary>Yakın ve uzak dalganın o anki görünürlüğü (0–1); testler için.</summary>
    public (double Near, double Far) Waves
    {
        get
        {
            if (!IsWaving)
            {
                return (1, 1);
            }

            var level = 0.5 - (0.5 * Math.Cos(2 * Math.PI * (_elapsed.TotalMilliseconds % Cycle.TotalMilliseconds) / Cycle.TotalMilliseconds));
            return (0.25 + (0.75 * Math.Clamp(level * 1.6, 0, 1)), 0.25 + (0.75 * Math.Clamp((level * 1.6) - 0.6, 0, 1)));
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsActiveProperty || change.Property == IsVisibleProperty)
        {
            RequestFrame();
        }
        else if (change.Property == SourceProperty)
        {
            FollowSource();
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Kaynak bağlaması eklendikten sonra gelebilir; bu yüzden oynatıcı her zaman izlenir.
        if ((TopLevel.GetTopLevel(this)?.DataContext as MainViewModel)?.Screen is ShellViewModel shell)
        {
            _player = shell.Player;
            _player.PropertyChanged += OnPlayerChanged;
        }

        FollowSource();
        RequestFrame();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _player?.PropertyChanged -= OnPlayerChanged;
        _player = null;
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e) => FollowSource();

    /// <summary>Bu liste çalınıyor mu? Düğmeye sınıfı önce konur ki gösterge görünür olduğunda düğme de görünür olsun.</summary>
    private void FollowSource()
    {
        if (Source is null)
        {
            return;
        }

        var isPlayingFrom = _player is { HasSource: true } player && player.PlayingSource == Source;
        this.FindAncestorOfType<Button>()?.Classes.Set("now", isPlayingFrom);
        IsActive = isPlayingFrom && _player!.IsPlaying;
        IsVisible = isPlayingFrom;
    }

    public override void Render(DrawingContext context)
    {
        if (Foreground is not { } brush || Bounds.Width <= 0)
        {
            return;
        }

        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((Bounds.Width - (24 * scale)) / 2, (Bounds.Height - (24 * scale)) / 2));
        if (!IsActive)
        {
            context.DrawGeometry(brush, null, Triangle);
            return;
        }

        context.DrawGeometry(brush, null, Body);
        var (near, far) = Waves;
        Wave(Near, near);
        Wave(Far, far);

        void Wave(Geometry geometry, double opacity)
        {
            using var faded = context.PushOpacity(opacity);
            context.DrawGeometry(null, new Pen(brush, 1.8, lineCap: PenLineCap.Round), geometry);
        }
    }

    /// <summary>Gizli bekleyen sayfa yeniden gösterilince hareketi sürdürür.</summary>
    public void Resume() => RequestFrame();

    private void RequestFrame()
    {
        if (_isFrameRequested || !IsWaving || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _isFrameRequested = true;
        top.RequestAnimationFrame(_ =>
        {
            // Kare zamanı yerine saat: bazı platformlarda kare zamanı ilerlemeden gelir.
            _isFrameRequested = false;
            _start ??= Stopwatch.GetTimestamp();
            _elapsed = Stopwatch.GetElapsedTime(_start.Value);
            InvalidateVisual();
            RequestFrame();
        });
    }
}
