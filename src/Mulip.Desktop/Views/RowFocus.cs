using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Klavyeyle liste kullanımı. Taşınan veya silinen satırın kutusu yeniden kurulur ve odak kaybolurdu; o zaman sonraki tuş
/// listeye hiç ulaşmaz (hata: 24.12.2026).
/// </summary>
public static class RowFocus
{
    /// <summary>Satırı seçer, görünür yapar ve klavye odağını ona verir.</summary>
    public static bool Set(ListBox list, int index)
    {
        if (index < 0 || index >= list.ItemCount)
        {
            return false;
        }

        if (list.SelectedIndex != index)
        {
            list.SelectedIndex = index;
        }

        list.ScrollIntoView(index);
        list.UpdateLayout();
        return list.ContainerFromIndex(index)?.Focus(NavigationMethod.Directional) == true;
    }

    /// <summary>
    /// Kitaplık yenilenince liste baştan kurulur, düzenleme kutusu açılınca liste kapanır; ikisinde de satırın odağı kaybolur ve
    /// oklar çalışmazdı. Odak bu listedeyse ve başka yere geçmediyse seçili satıra döner. Sayfa kaydırılmaz.
    /// </summary>
    public static void Keep(ListBox list)
    {
        NavigationMethod? method = null;
        list.AddHandler(InputElement.GotFocusEvent, (_, e) => method = e.NavigationMethod, RoutingStrategies.Bubble, handledEventsToo: true);

        // Kullanıcı kabuğun başka bir denetimine geçtiyse odak artık onundur; açılan kutu ise geçicidir.
        list.AddHandler(
            InputElement.LostFocusEvent,
            (_, e) =>
            {
                if (e.NewFocusedElement is Visual next && !list.IsVisualAncestorOf(next) && next.FindAncestorOfType<ShellView>() is not null)
                {
                    method = null;
                }
            },
            RoutingStrategies.Bubble,
            handledEventsToo: true);
        list.PropertyChanged += (_, e) =>
        {
            if (method is not null && (e.Property == ItemsControl.ItemsSourceProperty || (e.Property == InputElement.IsEffectivelyEnabledProperty && list.IsEffectivelyEnabled)))
            {
                Dispatcher.UIThread.Post(Restore, DispatcherPriority.Loaded);
            }
        };

        void Restore()
        {
            if (method is not { } last || !list.IsEffectivelyEnabled || !list.IsEffectivelyVisible || TopLevel.GetTopLevel(list) is not { } window)
            {
                return;
            }

            var focused = window.FocusManager?.GetFocusedElement();
            if (focused is Visual visual && focused != window && visual.IsAttachedToVisualTree())
            {
                method = list.IsKeyboardFocusWithin ? method : null;
                return;
            }

            list.UpdateLayout();
            if (list.SelectedIndex >= 0 && list.ContainerFromIndex(list.SelectedIndex) is { } row
                && row.TranslatePoint(default, list) is { } place && place.Y >= 0 && place.Y + row.Bounds.Height <= list.Bounds.Height)
            {
                row.Focus(last);
            }
        }
    }

    /// <summary>Ctrl + Shift + ok (macOS'ta Cmd + Shift + ok) sıralanabilen listede öğeyi taşır.</summary>
    /// <returns>Yukarı veya sol −1, aşağı veya sağ 1, başka tuş 0.</returns>
    public static int MoveStep(KeyEventArgs e) => e.KeyModifiers != (ShellView.CommandKey | KeyModifiers.Shift) ? 0 : e.Key switch
    {
        Key.Up or Key.Left => -1,
        Key.Down or Key.Right => 1,
        _ => 0,
    };
}
