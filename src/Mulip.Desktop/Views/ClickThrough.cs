using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

/// <summary>
/// Düğmelerin adını gösteren ipuçları tıklamayı engellemesin: ipucu imlecin altına düşse bile fare onun içinden geçip düğmeye
/// ulaşır. Windows'ta ipucu ayrı bir penceredir; pencereye "burada fare yok" dedirtilir.
/// </summary>
public static class ClickThrough
{
    public static readonly AttachedProperty<bool> IsEnabledProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("IsEnabled", typeof(ClickThrough));

    /// <summary>İmleç düğmenin üstünde bu kadar durunca adı görünür.</summary>
    private const int ShowDelay = 700;

    static ClickThrough() => IsEnabledProperty.Changed.AddClassHandler<Control>((control, e) =>
    {
        control.IsHitTestVisible = !e.GetNewValue<bool>();
        if (!OperatingSystem.IsWindows() || !e.GetNewValue<bool>())
        {
            return;
        }

        control.AttachedToVisualTree += (_, _) => Attach(control);
        Attach(control);
    });

    public static bool GetIsEnabled(Control control) => control.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(Control control, bool value) => control.SetValue(IsEnabledProperty, value);

    /// <summary>
    /// Düğme ipuçlarının bekleme süresi ve yeri. Düğmelerin adı imlecin altında değil, düğmenin üstünde açılır. Bir ipucu
    /// kapandıktan hemen sonra yanındaki düğmede de süre baştan beklenir.
    /// </summary>
    public static void SetToolTipDefaults()
    {
        ToolTip.ShowDelayProperty.OverrideDefaultValue<Button>(ShowDelay);
        ToolTip.BetweenShowDelayProperty.OverrideDefaultValue<Button>(-1);
        ToolTip.PlacementProperty.OverrideDefaultValue<Button>(PlacementMode.Top);
        ToolTip.VerticalOffsetProperty.OverrideDefaultValue<Button>(-6);
    }

    private static void Attach(Control control)
    {
        if (OperatingSystem.IsWindows() && TopLevel.GetTopLevel(control) is { } popup and not Window)
        {
            Win32Properties.RemoveWndProcHookCallback(popup, OnMessage);
            Win32Properties.AddWndProcHookCallback(popup, OnMessage);
        }
    }

    private static IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const uint HitTest = 0x0084;
        const int Transparent = -1;
        if (message != HitTest)
        {
            return IntPtr.Zero;
        }

        handled = true;
        return Transparent;
    }
}
