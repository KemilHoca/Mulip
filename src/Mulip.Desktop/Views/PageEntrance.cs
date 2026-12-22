using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media.Transformation;

namespace Mulip.Desktop.Views;

/// <summary>
/// Sayfa geçişi (özellik turu, 5. madde): yeni sayfa 0,2 saniyede belirir ve hafifçe yukarı süzülür. Eski sayfa hemen kaybolur;
/// iki sayfa üst üste binmez. Hareket azaltma açıksa sayfa doğrudan görünür.
/// </summary>
public static class PageEntrance
{
    public static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(200);

    /// <summary>Alışılmış giriş: hafifçe aşağıdan.</summary>
    public static readonly Vector Below = new(0, 10);

    /// <summary>
    /// Değeri her değiştiğinde denetim girişle belirir. XAML'de: <c>views:PageEntrance.Key="{Binding Stage}"</c>.
    /// İlk değer (denetim ilk açıldığında) animasyonsuz uygulanır.
    /// </summary>
    public static readonly AttachedProperty<object?> KeyProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("Key", typeof(PageEntrance));

    static PageEntrance() => KeyProperty.Changed.AddClassHandler<Control>((control, e) =>
    {
        if (e.OldValue is not null && !Equals(e.OldValue, e.NewValue))
        {
            Play(control);
        }
    });

    public static object? GetKey(Control control) => control.GetValue(KeyProperty);

    public static void SetKey(Control control, object? value) => control.SetValue(KeyProperty, value);

    /// <summary>İçeriği değişince <paramref name="host"/> denetimini girişle gösterir.</summary>
    public static void Attach(ContentControl host) => host.PropertyChanged += (_, e) =>
    {
        if (e.Property == ContentControl.ContentProperty)
        {
            Play(host);
        }
    };

    /// <summary>Denetim aşağıdan hafifçe süzülerek belirir.</summary>
    public static void Play(Control host) => Play(host, Below);

    /// <summary>Denetim, <paramref name="from"/> kadar uzaktan yerine kayarak belirir.</summary>
    public static void Play(Control host, Vector from)
    {
        host.Transitions = null;
        if (RowShift.IsMotionReduced(host))
        {
            Reset(host);
            return;
        }

        // Geçişler kapalıyken başlangıç yerine konur; içerik yerleşip çizildikten sonra son yerine gider. Hemen başlasaydı büyük
        // kütüphanede hazırlanması 0,2 saniyeden uzun süren sayfanın (ör. Smart Mix) hareketi görünmeden biterdi.
        host.Opacity = 0;
        host.RenderTransform = Translate(from);
        if (TopLevel.GetTopLevel(host) is not { } top)
        {
            Return(host);
            return;
        }

        // İlk kare yerleşimden önce, ikincisi sonra gelir.
        top.RequestAnimationFrame(_ => top.RequestAnimationFrame(_ =>
        {
            // Bu arada kapanma başladıysa veya hareket bırakıldıysa dokunulmaz.
            if (host.Transitions is null && host.Opacity == 0)
            {
                Return(host);
            }
        }));
    }

    /// <summary>Bulunduğu yerden görünür hâline döner.</summary>
    public static void Return(Control host)
    {
        AddTransitions(host);
        host.Opacity = 1;
        host.RenderTransform = Translate(default);
    }

    /// <summary>Girişin tersi: denetim solarak geldiği yöne süzülür. Gizlemek çağırana kalır; bkz. <see cref="Presence"/>.</summary>
    public static void Leave(Control host, Vector to)
    {
        host.RenderTransform ??= Translate(default);
        AddTransitions(host);
        host.Opacity = 0;
        host.RenderTransform = Translate(to);
    }

    /// <summary>Hareketi bırakır; denetim yerinde ve görünür olur.</summary>
    public static void Reset(Control host)
    {
        host.Transitions = null;
        host.Opacity = 1;
        host.RenderTransform = null;
    }

    /// <summary>Geçişler zaten kuruluysa dokunulmaz; değiştirilirse süren hareket yarıda kesilir.</summary>
    private static void AddTransitions(Control host)
    {
        if (host.Transitions is [DoubleTransition, TransformOperationsTransition])
        {
            return;
        }

        var easing = new CubicEaseOut();
        host.Transitions =
        [
            new DoubleTransition { Property = Visual.OpacityProperty, Duration = Duration, Easing = easing },
            new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = Duration, Easing = easing },
        ];
    }

    private static TransformOperations Translate(Vector offset)
    {
        var builder = TransformOperations.CreateBuilder(1);
        builder.AppendTranslate(offset.X, offset.Y);
        return builder.Build();
    }
}
