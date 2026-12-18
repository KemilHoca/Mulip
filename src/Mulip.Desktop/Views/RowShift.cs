using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media.Transformation;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Sürüklerken satırların yer açması (özellik turu, 14. madde). Sürüklenen satır bırakılacağı yerde görünür; aradaki satırlar
/// bir sıra kayar. Satırların kendisi taşınmaz, yalnız çizildikleri yer değişir; taşıma bırakınca yapılır. Hareket azaltma
/// açıksa kayma anında olur.
/// </summary>
public static class RowShift
{
    public const string DraggedClass = "dragged";

    private static readonly TimeSpan Duration = TimeSpan.FromMilliseconds(180);

    /// <summary>Sürüklenen <paramref name="from"/> satırı <paramref name="to"/> satırının yerine geçecekmiş gibi gösterir.</summary>
    public static void Show(ListBox list, int from, int to)
    {
        var animates = !IsMotionReduced(list);
        foreach (var container in list.GetRealizedContainers())
        {
            var index = list.IndexFromContainer(container);
            var neighbour = index == from ? to
                : from < to && index > from && index <= to ? index - 1
                : to < from && index >= to && index < from ? index + 1
                : index;
            var offset = list.ContainerFromIndex(neighbour) is { } other ? other.Bounds.Position - container.Bounds.Position : default;
            container.Classes.Set(DraggedClass, index == from);
            Move(container, offset, animates);
        }
    }

    /// <summary>
    /// Satırları yerlerine döndürür; geri dönüş anında olur, çünkü taşıma hemen ardından (veya hemen öncesinde) yapılır.
    /// Liste taşırken satır kutularını yeniden kullanır; kayma, yedekte bekleyen kutularda da kalmasın diye hepsi temizlenir.
    /// </summary>
    public static void Clear(ListBox list)
    {
        foreach (var container in list.GetVisualDescendants().OfType<ListBoxItem>()
            .Where(item => ItemsControl.ItemsControlFromItemContainer(item) == list))
        {
            container.Classes.Remove(DraggedClass);
            container.Transitions = null;
            container.RenderTransform = null;
        }
    }

    /// <summary>Ayar <see cref="Services.ThemeService"/> tarafından <c>Motion.Reduced</c> kaynağına yazılır.</summary>
    public static bool IsMotionReduced(Control control) =>
        control.TryFindResource("Motion.Reduced", out var value) && value is true;

    private static void Move(Control container, Vector offset, bool animates)
    {
        if (offset == default && container.RenderTransform is null)
        {
            return;
        }

        // Geçiş satır başına bir kez kurulur; değiştirilirse süren kayma yarıda kalır.
        if (!animates)
        {
            container.Transitions = null;
        }
        else if (container.Transitions is not [TransformOperationsTransition])
        {
            container.Transitions =
                [new TransformOperationsTransition { Property = Visual.RenderTransformProperty, Duration = Duration, Easing = new CubicEaseOut() }];
        }
        var builder = TransformOperations.CreateBuilder(1);
        builder.AppendTranslate(offset.X, offset.Y);
        container.RenderTransform = builder.Build();
    }
}
