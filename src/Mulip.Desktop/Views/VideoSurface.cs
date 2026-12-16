using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Media.Immutable;
using Avalonia.Platform;
using Avalonia.Rendering.Composition;
using Mulip.Application.Videos;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.Views;

/// <summary>
/// Videonun karesini çizer. Kare sıradan bir görsel olduğu için düğmeler üstünde durabilir. Kareler çizim iş
/// parçacığında, ekranın yenilenme anında alınır; arayüz meşgulken de video akıcı kalır.
/// </summary>
public sealed class VideoSurface : Control
{
    public static readonly StyledProperty<VideoSession?> SessionProperty =
        AvaloniaProperty.Register<VideoSurface, VideoSession?>(nameof(Session));

    public static readonly StyledProperty<bool> IsBackdropProperty =
        AvaloniaProperty.Register<VideoSurface, bool>(nameof(IsBackdrop));

    public static readonly StyledProperty<IBrush?> CoverProperty =
        AvaloniaProperty.Register<VideoSurface, IBrush?>(nameof(Cover));

    public static readonly StyledProperty<double> RadiusProperty =
        AvaloniaProperty.Register<VideoSurface, double>(nameof(Radius));

    private CompositionCustomVisual? _visual;
    private FrameHandler? _handler;
    private VideoSession? _connected;

    static VideoSurface() => AffectsMeasure<VideoSurface>(SessionProperty, IsBackdropProperty);

    public VideoSession? Session
    {
        get => GetValue(SessionProperty);
        set => SetValue(SessionProperty, value);
    }

    /// <summary>Bulanık arka plan: kare çok küçültülüp büyütülür ve alanı doldurur.</summary>
    public bool IsBackdrop
    {
        get => GetValue(IsBackdropProperty);
        set => SetValue(IsBackdropProperty, value);
    }

    /// <summary>Bulanık arka planın üstündeki tema rengi; yazılar okunur kalır.</summary>
    public IBrush? Cover
    {
        get => GetValue(CoverProperty);
        set => SetValue(CoverProperty, value);
    }

    public double Radius
    {
        get => GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    /// <summary>Çizilen farklı kare sayısı.</summary>
    public long FrameCount => _handler?.FrameCount ?? 0;

    /// <summary>Videonun oranını korur; arka plan verilen alanı doldurur.</summary>
    protected override Size MeasureOverride(Size availableSize)
    {
        if (Session is not { } session || IsBackdrop)
        {
            return default;
        }

        var size = new Size(session.Width, session.Height);
        var scale = Math.Min(
            double.IsInfinity(availableSize.Width) ? double.MaxValue : availableSize.Width / size.Width,
            double.IsInfinity(availableSize.Height) ? double.MaxValue : availableSize.Height / size.Height);
        return scale == double.MaxValue ? size : size * scale;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var size = IsBackdrop ? finalSize : MeasureOverride(finalSize);
        _visual?.Size = new Vector2((float)size.Width, (float)size.Height);
        return size;
    }

    /// <summary>Tıklama, boş görünen yüzeyde de algılanır.</summary>
    public override void Render(DrawingContext context) => context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Connect(Session);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Connect(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SessionProperty || change.Property == IsBackdropProperty)
        {
            if (TopLevel.GetTopLevel(this) is not null)
            {
                Connect(null);
                Connect(Session);
            }
        }
        else if (change.Property == CoverProperty || change.Property == RadiusProperty)
        {
            SendLook();
        }
    }

    private void Connect(VideoSession? session)
    {
        if (_connected == session)
        {
            return;
        }

        _connected?.Changed -= OnSessionChanged;
        _visual?.SendHandlerMessage(FrameHandler.Stop);
        ElementComposition.SetElementChildVisual(this, null);
        (_visual, _handler, _connected) = (null, null, session);
        if (session is null || ElementComposition.GetElementVisual(this)?.Compositor is not { } compositor)
        {
            return;
        }

        session.Changed += OnSessionChanged;
        _handler = new FrameHandler(session, IsBackdrop);
        _visual = compositor.CreateCustomVisual(_handler);
        _visual.Size = new Vector2((float)Bounds.Width, (float)Bounds.Height);
        ElementComposition.SetElementChildVisual(this, _visual);
        SendLook();
        OnSessionChanged(this, EventArgs.Empty);
    }

    private void OnSessionChanged(object? sender, EventArgs e) => _visual?.SendHandlerMessage(FrameHandler.Wake);

    private void SendLook() => _visual?.SendHandlerMessage(new Look((Cover ?? Brushes.Black).ToImmutable(), Radius));

    private sealed record Look(IImmutableBrush Cover, double Radius);

    /// <summary>Çizim iş parçacığında çalışır. Duraklatılmış videoda döngü kendiliğinden durur.</summary>
    private sealed class FrameHandler(VideoSession session, bool isBackdrop) : CompositionCustomVisualHandler
    {
        public static readonly object Wake = new();
        public static readonly object Stop = new();

        private const int BackdropWidth = 16;
        private const double CoverOpacity = 0.6;

        /// <summary>Duraklatılmış videoda atlamadan sonra yeni kare en çok bu kadar beklenir.</summary>
        private static readonly TimeSpan FrameWait = TimeSpan.FromSeconds(5);

        private WriteableBitmap? _bitmap;
        private byte[] _pixels = [];
        private Look _look = new(Brushes.Black, 0);
        private long _shown;
        private long _frameCount;
        private long _awaitingSince;
        private bool _isAwaiting;
        private bool _isLooping;
        private bool _isStopped;

        public long FrameCount => Interlocked.Read(ref _frameCount);

        public override void OnMessage(object message)
        {
            if (message is Look look)
            {
                _look = look;
                Invalidate();
            }
            else if (ReferenceEquals(message, Stop))
            {
                _isStopped = true;
                _bitmap?.Dispose();
                _bitmap = null;
            }
            else
            {
                (_isAwaiting, _awaitingSince) = (true, Stopwatch.GetTimestamp());
                Continue();
            }
        }

        public override void OnAnimationFrameUpdate()
        {
            _isLooping = false;
            if (_isStopped)
            {
                return;
            }

            if (Copy())
            {
                _isAwaiting = false;
                Interlocked.Increment(ref _frameCount);
                Invalidate();
            }

            if (session.State is VideoPlayerState.Playing or VideoPlayerState.Loading
                || (_isAwaiting && Stopwatch.GetElapsedTime(_awaitingSince) < FrameWait))
            {
                Continue();
            }
        }

        public override void OnRender(ImmediateDrawingContext context)
        {
            if (_bitmap is not { } bitmap || FrameCount == 0)
            {
                return;
            }

            var bounds = new Rect(0, 0, EffectiveSize.X, EffectiveSize.Y);
            using var clip = context.PushClip(new RoundedRect(bounds, _look.Radius));
            if (!isBackdrop)
            {
                context.DrawBitmap(bitmap, bounds);
                return;
            }

            var scale = Math.Max(bounds.Width / bitmap.Size.Width, bounds.Height / bitmap.Size.Height);
            var size = bitmap.Size * scale;
            context.DrawBitmap(bitmap, new Rect(bounds.Center - new Point(size.Width / 2, size.Height / 2), size));
            using (context.PushOpacity(CoverOpacity, bounds))
            {
                context.FillRectangle(_look.Cover, bounds);
            }
        }

        private void Continue()
        {
            if (!_isLooping && !_isStopped)
            {
                _isLooping = true;
                RegisterForNextAnimationFrameUpdate();
            }
        }

        private bool Copy()
        {
            if (!isBackdrop)
            {
                _bitmap ??= Create(session.Width, session.Height);
                using var target = _bitmap.Lock();
                unsafe
                {
                    var length = target.RowBytes * session.Height;
                    return session.TryCopyFrame(new Span<byte>((void*)target.Address, length), target.RowBytes, ref _shown);
                }
            }

            if (_pixels.Length == 0)
            {
                _pixels = new byte[session.Width * session.Height * 4];
            }

            if (!session.TryCopyFrame(_pixels, session.Width * 4, ref _shown))
            {
                return false;
            }

            Shrink();
            return true;
        }

        /// <summary>Her küçük piksel, kendi bölgesinden alınan örneklerin ortalamasıdır.</summary>
        private void Shrink()
        {
            const int Samples = 8;
            var height = Math.Max(2, BackdropWidth * session.Height / session.Width);
            _bitmap ??= Create(BackdropWidth, height);
            using var target = _bitmap.Lock();
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < BackdropWidth; x++)
                {
                    var (blue, green, red) = (0, 0, 0);
                    for (var sample = 0; sample < Samples * Samples; sample++)
                    {
                        var column = ((x * Samples) + (sample % Samples)) * session.Width / (BackdropWidth * Samples);
                        var row = ((y * Samples) + (sample / Samples)) * session.Height / (height * Samples);
                        var offset = ((row * session.Width) + column) * 4;
                        blue += _pixels[offset];
                        green += _pixels[offset + 1];
                        red += _pixels[offset + 2];
                    }

                    const int Count = Samples * Samples;
                    var pixel = (0xFFu << 24) | ((uint)(red / Count) << 16) | ((uint)(green / Count) << 8) | (uint)(blue / Count);
                    Marshal.WriteInt32(target.Address + (y * target.RowBytes) + (x * 4), unchecked((int)pixel));
                }
            }
        }

        private static WriteableBitmap Create(int width, int height) =>
            new(new PixelSize(width, height), new Avalonia.Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
    }
}
