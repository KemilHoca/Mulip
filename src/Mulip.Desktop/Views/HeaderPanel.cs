using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

/// <summary>
/// Sayfa başlığı: solda geri düğmesi, ortada sayfanın adı (son çocuk), sağda düğmeler (<c>DockPanel.Dock="Right"</c>). Büyük
/// yazıda veya dar pencerede yer kalmazsa ad kısaltılmaz, düğmeler alt satıra geçer.
/// </summary>
public sealed class HeaderPanel : Panel
{
    private const double Gap = 12;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (var child in Children)
        {
            child.Measure(new Size(double.PositiveInfinity, availableSize.Height));
        }

        var (isOneRow, left, right) = Plan(availableSize.Width);
        if (!isOneRow)
        {
            // Tek başına da sığmayan ad alt satıra geçer.
            Children[^1].Measure(new Size(Math.Max(0, availableSize.Width - left), double.PositiveInfinity));
        }

        var first = Children.Where(child => isOneRow || !IsAction(child)).Max(child => child.DesiredSize.Height);
        var second = isOneRow ? 0 : Children.Where(IsAction).Max(child => child.DesiredSize.Height) + Gap;
        return new Size(Math.Min(availableSize.Width, left + Children[^1].DesiredSize.Width + right + Gap), first + second);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (isOneRow, left, right) = Plan(finalSize.Width);
        var actionsHeight = isOneRow ? finalSize.Height : Children.Where(IsAction).Max(child => child.DesiredSize.Height);
        var titleHeight = isOneRow ? finalSize.Height : finalSize.Height - actionsHeight - Gap;
        var (start, end) = (0.0, isOneRow ? finalSize.Width - right : 0);
        foreach (var child in Children)
        {
            var width = child.DesiredSize.Width;
            if (child == Children[^1])
            {
                child.Arrange(new Rect(left, 0, Math.Max(0, finalSize.Width - left - (isOneRow ? right : 0)), titleHeight));
            }
            else if (IsAction(child))
            {
                child.Arrange(new Rect(end, isOneRow ? 0 : titleHeight + Gap, width, actionsHeight));
                end += width;
            }
            else
            {
                child.Arrange(new Rect(start, 0, width, titleHeight));
                start += width;
            }
        }

        return finalSize;
    }

    private static bool IsAction(Control child) => child.IsVisible && DockPanel.GetDock(child) == Dock.Right;

    private (bool IsOneRow, double Left, double Right) Plan(double width)
    {
        var right = Children.Where(IsAction).Sum(child => child.DesiredSize.Width);
        var left = Children.Take(Children.Count - 1).Where(child => !IsAction(child)).Sum(child => child.DesiredSize.Width);
        return (right == 0 || left + Children[^1].DesiredSize.Width + Gap + right <= width, left, right);
    }
}
