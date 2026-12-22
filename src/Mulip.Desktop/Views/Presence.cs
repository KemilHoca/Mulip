using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Açılıp kapanan panel ve ekranlar (özellik turu 2, 8. madde). Açılış <see cref="PageEntrance"/> ile olur; kapanışta denetim aynı
/// yoldan geri gider ve ancak hareket bitince gizlenir. Hareket azaltma açıksa ikisi de anında olur.
/// </summary>
public static class Presence
{
    /// <summary>Denetimin açık olup olmadığı; <c>IsVisible</c> yerine buna bağlanılır. Bağlanana kadar <c>null</c> kalır.</summary>
    public static readonly AttachedProperty<bool?> IsOpenProperty =
        AvaloniaProperty.RegisterAttached<Control, bool?>("IsOpen", typeof(Presence));

    /// <summary>
    /// İçeriği kapanınca <c>null</c> olan kutular için; <c>Content</c> yerine buna bağlanılır. İçerik kapanış bitene kadar kutuda kalır.
    /// </summary>
    public static readonly AttachedProperty<object?> ContentProperty =
        AvaloniaProperty.RegisterAttached<ContentControl, object?>("Content", typeof(Presence));

    /// <summary>Açılış anında olsun; yalnız kapanış hareketlidir.</summary>
    public static readonly AttachedProperty<bool> OpensAtOnceProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("OpensAtOnce", typeof(Presence));

    /// <summary>Denetimin gelirken çıktığı, giderken kaydığı yer (kendi yerine göre).</summary>
    public static readonly AttachedProperty<Vector> SlideProperty =
        AvaloniaProperty.RegisterAttached<Control, Vector>("Slide", typeof(Presence), PageEntrance.Below);

    /// <summary>Süren kapanışın zamanlayıcısı; kapanış yoksa <c>null</c>.</summary>
    private static readonly AttachedProperty<IDisposable?> ClosingProperty =
        AvaloniaProperty.RegisterAttached<Control, IDisposable?>("Closing", typeof(Presence));

    static Presence()
    {
        IsOpenProperty.Changed.AddClassHandler<Control>((control, e) =>
        {
            if (e.NewValue is true)
            {
                Open(control);
            }
            else
            {
                Close(control);
            }
        });
        ContentProperty.Changed.AddClassHandler<ContentControl>((host, e) =>
        {
            if (e.NewValue is { } content)
            {
                host.Content = content;
                Open(host);
            }
            else
            {
                Close(host);
            }
        });
    }

    public static bool? GetIsOpen(Control control) => control.GetValue(IsOpenProperty);

    public static void SetIsOpen(Control control, bool? value) => control.SetValue(IsOpenProperty, value);

    public static object? GetContent(ContentControl control) => control.GetValue(ContentProperty);

    public static void SetContent(ContentControl control, object? value) => control.SetValue(ContentProperty, value);

    public static bool GetOpensAtOnce(Control control) => control.GetValue(OpensAtOnceProperty);

    public static void SetOpensAtOnce(Control control, bool value) => control.SetValue(OpensAtOnceProperty, value);

    public static Vector GetSlide(Control control) => control.GetValue(SlideProperty);

    public static void SetSlide(Control control, Vector value) => control.SetValue(SlideProperty, value);

    /// <summary>Kapanış hareketi sürüyor mu?</summary>
    public static bool IsClosing(Control control) => control.GetValue(ClosingProperty) is not null;

    private static void Open(Control control)
    {
        var wasClosing = Cancel(control);
        control.IsHitTestVisible = true;
        control.IsVisible = true;
        if (wasClosing)
        {
            // Kapanırken yeniden açıldı: baştan başlamadan, bulunduğu yerden geri döner.
            PageEntrance.Return(control);
        }
        else if (control.IsAttachedToVisualTree() && !control.GetValue(OpensAtOnceProperty))
        {
            PageEntrance.Play(control, GetSlide(control));
        }
    }

    private static void Close(Control control)
    {
        Cancel(control);
        if (!control.IsAttachedToVisualTree() || !control.IsVisible || RowShift.IsMotionReduced(control))
        {
            Finish(control);
            return;
        }

        // Kapanan panel tıklama almaz; altındakiler hemen kullanılabilir.
        control.IsHitTestVisible = false;
        PageEntrance.Leave(control, GetSlide(control));
        control.SetValue(ClosingProperty, DispatcherTimer.RunOnce(() => Finish(control), PageEntrance.Duration + TimeSpan.FromMilliseconds(20)));
    }

    private static void Finish(Control control)
    {
        Cancel(control);
        control.IsVisible = false;
        control.IsHitTestVisible = true;
        PageEntrance.Reset(control);
        if (control is ContentControl host && host.IsSet(ContentProperty))
        {
            host.Content = null;
        }
    }

    private static bool Cancel(Control control)
    {
        var closing = control.GetValue(ClosingProperty);
        closing?.Dispose();
        control.SetValue(ClosingProperty, null);
        return closing is not null;
    }
}
