using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

/// <summary>Öğeleri pencere genişliğine göre bir veya daha çok eşit sütuna dizer; satır, en uzun öğesi kadar yüksektir.</summary>
public sealed class ResponsivePanel : Panel
{
    public static readonly StyledProperty<double> MinItemWidthProperty =
        AvaloniaProperty.Register<ResponsivePanel, double>(nameof(MinItemWidth), 400);

    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<ResponsivePanel, double>(nameof(Spacing), 16);

    static ResponsivePanel() => AffectsMeasure<ResponsivePanel>(MinItemWidthProperty, SpacingProperty);

    public double MinItemWidth
    {
        get => GetValue(MinItemWidthProperty);
        set => SetValue(MinItemWidthProperty, value);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : MinItemWidth;
        var size = new Size(ItemWidth(width), double.PositiveInfinity);
        foreach (var child in Children)
        {
            child.Measure(size);
        }

        var rows = Rows(width);
        return new Size(width, rows.Sum() + (Spacing * Math.Max(0, rows.Count - 1)));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, width, rows) = (Columns(finalSize.Width), ItemWidth(finalSize.Width), Rows(finalSize.Width));
        var visible = Children.Where(child => child.IsVisible).ToList();
        for (var i = 0; i < visible.Count; i++)
        {
            var row = i / columns;
            visible[i].Arrange(new Rect(i % columns * (width + Spacing), rows.Take(row).Sum() + (row * Spacing), width, rows[row]));
        }

        return finalSize;
    }

    private int Columns(double width) =>
        Math.Clamp((int)((width + Spacing) / (MinItemWidth + Spacing)), 1, Math.Max(1, Children.Count(child => child.IsVisible)));

    private double ItemWidth(double width) => Math.Max(0, (width - (Spacing * (Columns(width) - 1))) / Columns(width));

    private List<double> Rows(double width) =>
        [.. Children.Where(child => child.IsVisible).Chunk(Columns(width)).Select(row => row.Max(child => child.DesiredSize.Height))];
}
