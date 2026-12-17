using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

/// <summary>
/// Oynatıcı çubuğunun üç bölümü: solda şarkı, ortada denetimler, sağda ses ve görünüm düğmeleri. Orta bölüm pencerenin
/// tam ortasında durur; bunun için iki yan bölüm hep aynı genişliktedir (sağdaki düğmeler sığacak kadar).
/// </summary>
public sealed class PlayerBarPanel : Panel
{
    private const double Gap = 12;

    /// <summary>Orta bölüm bundan geniş olmaz; artan yer iki yana eşit dağılır.</summary>
    private const double MaxCentre = 720;

    /// <summary>Sağ bölümün sığması için gereken genişlik; ölçümde bulunur, yerleştirmede kullanılır.</summary>
    private double _right;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Children.Count > 2)
        {
            Children[2].Measure(Size.Infinity);
            _right = Children[2].DesiredSize.Width;
        }

        var (side, centre) = Plan(availableSize.Width);
        var height = 0.0;
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Measure(new Size(index == 1 ? centre : side, availableSize.Height));
            height = Math.Max(height, Children[index].DesiredSize.Height);
        }

        return new Size(double.IsInfinity(availableSize.Width) ? (2 * side) + centre + (2 * Gap) : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (side, centre) = Plan(finalSize.Width);
        double[] starts = [0, side + Gap, side + Gap + centre + Gap];
        double[] widths = [side, centre, side];
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Arrange(new Rect(starts[Math.Min(index, 2)], 0, widths[Math.Min(index, 2)], finalSize.Height));
        }

        return finalSize;
    }

    /// <summary>Yan genişlik: sağ düğmelerin istediği yer ile pencerenin dörtte biri arasında büyük olanı.</summary>
    private (double Side, double Centre) Plan(double width)
    {
        var right = _right;
        if (double.IsInfinity(width))
        {
            return (Math.Max(right, 280), MaxCentre);
        }

        var side = Math.Max(right, width / 4);
        var centre = Math.Max(0, width - (2 * side) - (2 * Gap));
        if (centre > MaxCentre)
        {
            side += (centre - MaxCentre) / 2;
            centre = MaxCentre;
        }

        return (side, centre);
    }
}
