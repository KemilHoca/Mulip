using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;

namespace Mulip.Desktop.Views;

/// <summary>
/// Logo: işaret ve "Mulip" yazısı, istenirse altında "MUSIC LIBRARY". Yüksekliği verilir, genişliği orandan çıkar. Yeşil yerleri
/// vurgu rengini, yazısı temanın yazı rengini alır.
/// </summary>
public sealed class MulipLogo : Control
{
    public static readonly StyledProperty<bool> ShowsSubtitleProperty = AvaloniaProperty.Register<MulipLogo, bool>(nameof(ShowsSubtitle));

    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<MulipLogo, IBrush?>(nameof(Accent));

    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<MulipLogo, IBrush?>(nameof(Ink));

    static MulipLogo() => AffectsRender<MulipLogo>(ShowsSubtitleProperty, AccentProperty, InkProperty);

    public MulipLogo() => AutomationProperties.SetName(this, "Mulip");

    public bool ShowsSubtitle
    {
        get => GetValue(ShowsSubtitleProperty);
        set => SetValue(ShowsSubtitleProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var height = double.IsFinite(Height) ? Height : 32;
        return new Size(height * LogoArt.Lockup.Width / LogoArt.Lockup.Height, height);
    }

    public override void Render(DrawingContext context)
    {
        if (Accent is not { } accent || Ink is not { } ink || Bounds.Height <= 0)
        {
            return;
        }

        var scale = Math.Min(Bounds.Height / LogoArt.Lockup.Height, Bounds.Width / LogoArt.Lockup.Width);
        using var placed = context.PushTransform(Matrix.CreateTranslation(-LogoArt.Lockup.X, -LogoArt.Lockup.Y) * Matrix.CreateScale(scale, scale));
        LogoArt.DrawMark(context, accent, LogoArt.MarkArea.Height * scale > LogoArt.ShadeAbove);
        if (ShowsSubtitle)
        {
            LogoArt.DrawWord(context, ink, accent);
            LogoArt.DrawSubtitle(context, accent);
            return;
        }

        using var centred = context.PushTransform(Matrix.CreateTranslation(0, LogoArt.WordDropWithoutSubtitle));
        LogoArt.DrawWord(context, ink, accent);
    }
}
