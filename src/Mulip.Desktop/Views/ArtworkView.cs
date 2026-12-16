using System.Collections.Concurrent;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kare kapak. Görsel arka planda ve gösterileceği boyutta çözülür; yoksa varsayılan görsel çizilir.
/// </summary>
public sealed class ArtworkView : Control
{
    public static readonly StyledProperty<ArtworkSource?> SourceProperty = AvaloniaProperty.Register<ArtworkView, ArtworkSource?>(nameof(Source));

    public static readonly StyledProperty<bool> IsRoundProperty = AvaloniaProperty.Register<ArtworkView, bool>(nameof(IsRound));

    public static readonly StyledProperty<bool> IsWholeProperty = AvaloniaProperty.Register<ArtworkView, bool>(nameof(IsWhole));

    public static readonly StyledProperty<int> DecodeWidthProperty =
        AvaloniaProperty.Register<ArtworkView, int>(nameof(DecodeWidth), 96);

    public static readonly StyledProperty<IBrush?> EmptyBackgroundProperty =
        AvaloniaProperty.Register<ArtworkView, IBrush?>(nameof(EmptyBackground));

    public static readonly StyledProperty<IBrush?> EmptyForegroundProperty =
        AvaloniaProperty.Register<ArtworkView, IBrush?>(nameof(EmptyForeground));

    /// <summary>Kaydırırken aynı kapak yeniden çözülmez; kullanılmayan görseller bellekten atılabilir.</summary>
    private static readonly ConcurrentDictionary<(ArtworkSource Source, int Width), WeakReference<Bitmap>> Cache = [];

    private Bitmap? _bitmap;

    static ArtworkView() => AffectsRender<ArtworkView>(EmptyBackgroundProperty, EmptyForegroundProperty, IsRoundProperty, IsWholeProperty);

    public ArtworkSource? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>Sanatçı fotoğrafı daire içinde gösterilir.</summary>
    public bool IsRound
    {
        get => GetValue(IsRoundProperty);
        set => SetValue(IsRoundProperty, value);
    }

    /// <summary>Galeri görüntüleyicide görselin tamamı gösterilir, kenarı kesilmez.</summary>
    public bool IsWhole
    {
        get => GetValue(IsWholeProperty);
        set => SetValue(IsWholeProperty, value);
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
        using var clip = context.PushClip(new RoundedRect(bounds, IsRound ? bounds.Width / 2 : 6));
        if (_bitmap is { } bitmap)
        {
            if (IsWhole)
            {
                var scale = Math.Min(bounds.Width / bitmap.Size.Width, bounds.Height / bitmap.Size.Height);
                var size = bitmap.Size * scale;
                context.DrawImage(bitmap, new Rect(bounds.Center - new Point(size.Width / 2, size.Height / 2), size));
                return;
            }

            // Alanın oranına uymayan görselin ortası gösterilir; oran bozulmaz.
            var fit = Math.Min(bitmap.Size.Width / bounds.Width, bitmap.Size.Height / bounds.Height);
            var part = bounds.Size * fit;
            context.DrawImage(bitmap,
                new Rect((bitmap.Size.Width - part.Width) / 2, (bitmap.Size.Height - part.Height) / 2, part.Width, part.Height), bounds);
            return;
        }

        context.FillRectangle(EmptyBackground ?? Brushes.Gray, bounds);
        var unit = Math.Min(bounds.Width, bounds.Height) / 24;
        using var center = context.PushTransform(Matrix.CreateTranslation((bounds.Width / 2) - (12 * unit), (bounds.Height / 2) - (12 * unit)));
        var pen = new Pen(EmptyForeground ?? Brushes.White, unit * 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        context.DrawEllipse(null, pen, new Point(8.5 * unit, 16.5 * unit), 2.5 * unit, 2.2 * unit);
        context.DrawLine(pen, new Point(11 * unit, 16.5 * unit), new Point(11 * unit, 6 * unit));
        context.DrawLine(pen, new Point(11 * unit, 6 * unit), new Point(17 * unit, 8 * unit));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty || change.Property == DecodeWidthProperty)
        {
            _ = LoadAsync(Source, DecodeWidth);
        }
    }

    private async Task LoadAsync(ArtworkSource? source, int width)
    {
        SetBitmap(null);
        if (source is null)
        {
            return;
        }

        if (!Cache.TryGetValue((source, width), out var reference) || !reference.TryGetTarget(out var bitmap))
        {
            bitmap = await Task.Run(() => TryDecode(source, width));
            if (bitmap is not null)
            {
                Cache[(source, width)] = new WeakReference<Bitmap>(bitmap);
            }
        }

        // Satır bu arada başka bir şarkı için kullanılmaya başlamış olabilir.
        if (source == Source && width == DecodeWidth)
        {
            SetBitmap(bitmap);
        }
    }

    private void SetBitmap(Bitmap? bitmap)
    {
        _bitmap = bitmap;
        InvalidateVisual();
    }

    /// <summary>Hesap kilitlenince çözülmüş görseller bellekten bırakılır.</summary>
    public static void ClearCache() => Cache.Clear();

    internal static Bitmap? TryDecode(ArtworkSource source, int width)
    {
        try
        {
            using var stream = source.Open();
            return Bitmap.DecodeToWidth(stream, width);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}
