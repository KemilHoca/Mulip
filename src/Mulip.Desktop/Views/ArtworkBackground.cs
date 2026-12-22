using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.Views;

/// <summary>
/// Kapaktan türeyen yumuşak arka plan. Kapak çok küçük çözülüp büyütülür; ağır bulanıklık efekti gerekmez.
/// Yazıların okunması için üstüne tema renginde örtü çizilir.
/// </summary>
public sealed class ArtworkBackground : Control
{
    public static readonly StyledProperty<ArtworkSource?> SourceProperty =
        AvaloniaProperty.Register<ArtworkBackground, ArtworkSource?>(nameof(Source));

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

    public ArtworkSource? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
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
        if (change.Property == SourceProperty)
        {
            _ = LoadAsync(Source);
        }
    }

    private static void Draw(DrawingContext context, Bitmap? bitmap, Rect bounds, double opacity)
    {
        if (bitmap is null || opacity <= 0)
        {
            return;
        }

        // Oran korunur; kapağın yalnız sığan orta bölümü çizilir. Bütününü çizip kesmek olmaz: aşağı doğru sönen maske, kesilen
        // bölümü de sayar ve arka plan ortasından keskin bir çizgiyle biter.
        var scale = Math.Max(bounds.Width / bitmap.Size.Width, bounds.Height / bitmap.Size.Height);
        var part = bounds.Size / scale;
        using (context.PushOpacity(opacity))
        {
            context.DrawImage(bitmap, new Rect(new Point((bitmap.Size.Width - part.Width) / 2, (bitmap.Size.Height - part.Height) / 2), part), bounds);
        }
    }

    private async Task LoadAsync(ArtworkSource? source)
    {
        var bitmap = source is null ? null : await Task.Run(() => ArtworkView.TryDecode(source, DecodeWidth));
        if (source != Source)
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
