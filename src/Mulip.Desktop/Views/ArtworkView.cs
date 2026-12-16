using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kare kapak. Görsel arka planda ve gösterileceği boyutta çözülür; yoksa varsayılan görsel çizilir.
/// </summary>
public sealed class ArtworkView : Control
{
    public static readonly StyledProperty<string?> PathProperty = AvaloniaProperty.Register<ArtworkView, string?>(nameof(Path));

    public static readonly StyledProperty<int> DecodeWidthProperty =
        AvaloniaProperty.Register<ArtworkView, int>(nameof(DecodeWidth), 96);

    public static readonly StyledProperty<IBrush?> EmptyBackgroundProperty =
        AvaloniaProperty.Register<ArtworkView, IBrush?>(nameof(EmptyBackground));

    public static readonly StyledProperty<IBrush?> EmptyForegroundProperty =
        AvaloniaProperty.Register<ArtworkView, IBrush?>(nameof(EmptyForeground));

    /// <summary>Kaydırırken aynı kapak yeniden çözülmez; kullanılmayan görseller bellekten atılabilir.</summary>
    private static readonly ConcurrentDictionary<(string Path, int Width), WeakReference<Bitmap>> Cache = [];

    private Bitmap? _bitmap;

    static ArtworkView() => AffectsRender<ArtworkView>(EmptyBackgroundProperty, EmptyForegroundProperty);

    public string? Path
    {
        get => GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    public int DecodeWidth
    {
        get => GetValue(DecodeWidthProperty);
        set => SetValue(DecodeWidthProperty, value);
    }

    public IBrush? EmptyBackground
    {
        get => GetValue(EmptyBackgroundProperty);
        set => SetValue(EmptyBackgroundProperty, value);
    }

    public IBrush? EmptyForeground
    {
        get => GetValue(EmptyForegroundProperty);
        set => SetValue(EmptyForegroundProperty, value);
    }

    public bool HasImage => _bitmap is not null;

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        using var clip = context.PushClip(new RoundedRect(bounds, 6));
        if (_bitmap is { } bitmap)
        {
            // Kare olmayan görselin ortası gösterilir; oran bozulmaz.
            var side = Math.Min(bitmap.Size.Width, bitmap.Size.Height);
            context.DrawImage(bitmap,
                new Rect((bitmap.Size.Width - side) / 2, (bitmap.Size.Height - side) / 2, side, side), bounds);
            return;
        }

        context.FillRectangle(EmptyBackground ?? Brushes.Gray, bounds);
        var unit = bounds.Width / 24;
        var pen = new Pen(EmptyForeground ?? Brushes.White, unit * 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        context.DrawEllipse(null, pen, new Point(8.5 * unit, 16.5 * unit), 2.5 * unit, 2.2 * unit);
        context.DrawLine(pen, new Point(11 * unit, 16.5 * unit), new Point(11 * unit, 6 * unit));
        context.DrawLine(pen, new Point(11 * unit, 6 * unit), new Point(17 * unit, 8 * unit));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PathProperty || change.Property == DecodeWidthProperty)
        {
            _ = LoadAsync(Path, DecodeWidth);
        }
    }

    private async Task LoadAsync(string? path, int width)
    {
        SetBitmap(null);
        if (path is null)
        {
            return;
        }

        if (!Cache.TryGetValue((path, width), out var reference) || !reference.TryGetTarget(out var bitmap))
        {
            bitmap = await Task.Run(() => TryDecode(path, width));
            if (bitmap is not null)
            {
                Cache[(path, width)] = new WeakReference<Bitmap>(bitmap);
            }
        }

        // Satır bu arada başka bir şarkı için kullanılmaya başlamış olabilir.
        if (path == Path && width == DecodeWidth)
        {
            SetBitmap(bitmap);
        }
    }

    private void SetBitmap(Bitmap? bitmap)
    {
        _bitmap = bitmap;
        InvalidateVisual();
    }

    internal static Bitmap? TryDecode(string path, int width)
    {
        try
        {
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, width);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
