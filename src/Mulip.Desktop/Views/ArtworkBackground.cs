using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kapaktan türeyen yumuşak arka plan. Kapak çok küçük çözülüp büyütülür; ağır bulanıklık efekti gerekmez.
/// Yazıların okunması için üstüne tema renginde örtü çizilir.
/// </summary>
public sealed class ArtworkBackground : Control
{
    public static readonly StyledProperty<string?> PathProperty =
        AvaloniaProperty.Register<ArtworkBackground, string?>(nameof(Path));

    public static readonly StyledProperty<bool> ReducesMotionProperty =
        AvaloniaProperty.Register<ArtworkBackground, bool>(nameof(ReducesMotion));

    public static readonly StyledProperty<IBrush?> CoverProperty =
        AvaloniaProperty.Register<ArtworkBackground, IBrush?>(nameof(Cover));

    private static readonly StyledProperty<double> BlendProperty =
        AvaloniaProperty.Register<ArtworkBackground, double>("Blend", 1);

    private const int DecodeWidth = 12;
    private const double CoverOpacity = 0.72;

    private Bitmap? _current;
    private Bitmap? _previous;

    static ArtworkBackground() => AffectsRender<ArtworkBackground>(CoverProperty, BlendProperty);

    public string? Path
    {
        get => GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    public bool ReducesMotion
    {
        get => GetValue(ReducesMotionProperty);
        set => SetValue(ReducesMotionProperty, value);
    }

    public IBrush? Cover
    {
        get => GetValue(CoverProperty);
        set => SetValue(CoverProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        var cover = Cover ?? Brushes.Black;
        context.FillRectangle(cover, bounds);

        var blend = GetValue(BlendProperty);
        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.HighQuality }))
        {
            Draw(context, _previous, bounds, 1 - blend);
            Draw(context, _current, bounds, blend);
        }

        using (context.PushOpacity(CoverOpacity))
        {
            context.FillRectangle(cover, bounds);
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PathProperty)
        {
            _ = LoadAsync(Path);
        }
    }

    private static void Draw(DrawingContext context, Bitmap? bitmap, Rect bounds, double opacity)
    {
        if (bitmap is null || opacity <= 0)
        {
            return;
        }

        // Oran korunur; taşan kenarlar kesilir.
        var scale = Math.Max(bounds.Width / bitmap.Size.Width, bounds.Height / bitmap.Size.Height);
        var size = bitmap.Size * scale;
        using (context.PushClip(bounds))
        using (context.PushOpacity(opacity))
        {
            context.DrawImage(bitmap, new Rect(bounds.Center - new Point(size.Width / 2, size.Height / 2), size));
        }
    }

    private async Task LoadAsync(string? path)
    {
        var bitmap = path is null ? null : await Task.Run(() => ArtworkView.TryDecode(path, DecodeWidth));
        if (path != Path)
        {
            return;
        }

        (_previous, _current) = (_current, bitmap);
        Transitions = null;
        SetValue(BlendProperty, 0);
        if (!ReducesMotion)
        {
            Transitions = [new DoubleTransition { Property = BlendProperty, Duration = TimeSpan.FromMilliseconds(600) }];
        }

        SetValue(BlendProperty, 1);
        InvalidateVisual();
    }
}
