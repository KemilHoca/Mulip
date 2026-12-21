using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Şarkı favoriye eklenince yukarı süzülen küçük kalpler (özellik turu 2, 15. madde). Favori düğmesinin üstüne konur; tıklamayı
/// engellemez. Başka bir favori şarkıya geçmek, favoriden çıkarmak ve hareket azaltma kalp çıkarmaz.
/// </summary>
public sealed class HeartBurst : Control
{
    /// <summary>Son kalbin de kaybolduğu an.</summary>
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(1100);

    public static readonly StyledProperty<SongRow?> SongProperty = AvaloniaProperty.Register<HeartBurst, SongRow?>(nameof(Song));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = AvaloniaProperty.Register<HeartBurst, IBrush?>(nameof(Foreground));

    /// <summary>Tek kalbin yolculuğu.</summary>
    private const double Flight = 800;

    /// <summary>Yana açılma, yükselme, boy (piksel) ve gecikme (ms).</summary>
    private static readonly (double X, double Rise, double Size, double Delay)[] Hearts =
    [
        (0, 124, 24, 0), (-28, 88, 17, 60), (25, 108, 18, 110), (-10, 146, 15, 190), (38, 74, 13, 230), (-42, 64, 13, 280),
    ];

    private static readonly Geometry Shape = Geometry.Parse("M12,20 C5,15 3,11.5 3,8.5 A4.5,4.5 0 0 1 12,7 A4.5,4.5 0 0 1 21,8.5 C21,11.5 19,15 12,20 Z");

    /// <summary>Testler hareketin belli bir anını görebilsin diye değiştirilebilir.</summary>
    public static TimeProvider Clock { get; set; } = TimeProvider.System;

    private long? _start;
    private bool _isFrameRequested;

    static HeartBurst() => IsHitTestVisibleProperty.OverrideDefaultValue<HeartBurst>(false);

    public SongRow? Song
    {
        get => GetValue(SongProperty);
        set => SetValue(SongProperty, value);
    }

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Kalpler şu an havada mı?</summary>
    public bool IsFlying => _start is not null;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != SongProperty)
        {
            return;
        }

        var (before, after) = change.GetOldAndNewValue<SongRow?>();
        if (before?.Id != after?.Id || after?.IsFavorite != true)
        {
            Stop();
        }
        else if (before is { IsFavorite: false } && !RowShift.IsMotionReduced(this))
        {
            _start = Clock.GetTimestamp();
            RequestFrame();
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Stop();
    }

    public override void Render(DrawingContext context)
    {
        if (_start is not { } start || Foreground is not { } brush)
        {
            return;
        }

        var elapsed = Clock.GetElapsedTime(start).TotalMilliseconds;
        foreach (var (x, rise, size, delay) in Hearts)
        {
            var progress = (elapsed - delay) / Flight;
            if (progress is <= 0 or >= 1)
            {
                continue;
            }

            // Hızlı çıkar, yavaşlayarak yükselir; ilk beşte birde büyür, son yarıda söner.
            var eased = 1 - Math.Pow(1 - progress, 2);
            var scale = size / 24 * Math.Min(1, 0.4 + (progress * 3));
            using var faded = context.PushOpacity(Math.Min(1, (1 - progress) * 2));
            using var placed = context.PushTransform(Matrix.CreateTranslation(-12, -12.5) * Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation((Bounds.Width / 2) + (x * eased), (Bounds.Height / 2) - 8 - (rise * eased)));
            context.DrawGeometry(brush, null, Shape);
        }
    }

    private void Stop()
    {
        _start = null;
        InvalidateVisual();
    }

    private void RequestFrame()
    {
        if (_isFrameRequested || _start is null || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        _isFrameRequested = true;
        top.RequestAnimationFrame(_ =>
        {
            _isFrameRequested = false;
            if (_start is { } start && Clock.GetElapsedTime(start) >= Duration)
            {
                _start = null;
            }

            InvalidateVisual();
            RequestFrame();
        });
    }
}
