using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Türler bir halka üzerinde, yakınlıkları aralarındaki çizgilerle. Çizgi kalınlaştıkça bağ güçlenir. Tıklanan tür
/// seçilir; aynı işlemler yanındaki listeden klavyeyle de yapılır.
/// </summary>
public sealed class GenreGraphView : Control
{
    public static readonly StyledProperty<GenreGraph?> GraphProperty = AvaloniaProperty.Register<GenreGraphView, GenreGraph?>(nameof(Graph));

    public static readonly StyledProperty<ICommand?> SelectCommandProperty = AvaloniaProperty.Register<GenreGraphView, ICommand?>(nameof(SelectCommand));

    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<GenreGraphView, IBrush?>(nameof(Ink));

    public static readonly StyledProperty<IBrush?> MutedInkProperty = AvaloniaProperty.Register<GenreGraphView, IBrush?>(nameof(MutedInk));

    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<GenreGraphView, IBrush?>(nameof(Accent));

    public static readonly StyledProperty<IBrush?> SurfaceProperty = AvaloniaProperty.Register<GenreGraphView, IBrush?>(nameof(Surface));

    public static readonly StyledProperty<double> TextSizeProperty = AvaloniaProperty.Register<GenreGraphView, double>(nameof(TextSize), 12);

    /// <summary>Adların halkanın dışında kapladığı yer.</summary>
    private const double LabelSpace = 96;

    /// <summary>Bundan çok türde adlar yan yana sığmaz; halkanın dışına doğru döndürülür.</summary>
    private const int MaxStraightLabels = 14;
    private const double HitRadius = 22;

    private int _hovered = -1;

    static GenreGraphView() =>
        AffectsRender<GenreGraphView>(GraphProperty, InkProperty, MutedInkProperty, AccentProperty, SurfaceProperty, TextSizeProperty);

    public double TextSize
    {
        get => GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    public GenreGraph? Graph
    {
        get => GetValue(GraphProperty);
        set => SetValue(GraphProperty, value);
    }

    public ICommand? SelectCommand
    {
        get => GetValue(SelectCommandProperty);
        set => SetValue(SelectCommandProperty, value);
    }

    public IBrush? Ink
    {
        get => GetValue(InkProperty);
        set => SetValue(InkProperty, value);
    }

    public IBrush? MutedInk
    {
        get => GetValue(MutedInkProperty);
        set => SetValue(MutedInkProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public IBrush? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Graph is not { Nodes.Count: > 0 } graph)
        {
            return;
        }

        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        var focused = _hovered >= 0 ? _hovered : graph.Nodes.ToList().FindIndex(node => node.Id == graph.SelectedId);

        // Seçili türün bağları en üstte ve vurgulu çizilir.
        foreach (var line in graph.Lines.OrderBy(line => line.From == focused || line.To == focused).ThenBy(line => line.Strength))
        {
            var isFocused = line.From == focused || line.To == focused;
            using (context.PushOpacity(isFocused ? 0.45 + (0.55 * line.Strength) : 0.16))
            {
                var geometry = new StreamGeometry();
                using (var path = geometry.Open())
                {
                    path.BeginFigure(At(line.From), isFilled: false);
                    path.QuadraticBezierTo(center, At(line.To));
                    path.EndFigure(isClosed: false);
                }

                context.DrawGeometry(null, new Pen(isFocused ? Accent : MutedInk, 1 + (4 * line.Strength)), geometry);
            }
        }

        for (var i = 0; i < graph.Nodes.Count; i++)
        {
            var node = graph.Nodes[i];
            var isSelected = node.Id == graph.SelectedId;
            var radius = isSelected ? 9 : i == _hovered ? 8 : 6;
            context.DrawEllipse(
                node.IsExcluded ? Surface : isSelected ? Accent : Ink, new Pen(node.IsExcluded ? MutedInk : Surface, 2), At(i), radius, radius);
            DrawLabel(context, node, i, isSelected || i == _hovered);
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsInfinity(availableSize.Width) ? 420 : availableSize.Width, double.IsInfinity(availableSize.Height) ? 420 : availableSize.Height);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == GraphProperty && _hovered >= (Graph?.Nodes.Count ?? 0))
        {
            _hovered = -1;
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        SetHovered(HitTest(e.GetPosition(this)));
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHovered(-1);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var index = HitTest(e.GetPosition(this));
        if (index >= 0)
        {
            SelectCommand?.Execute(Graph!.Nodes[index].Id);
            e.Handled = true;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new GraphPeer(this);

    /// <summary>Düğümün yeri; ilk tür tepededir, sıra saat yönündedir.</summary>
    public Point At(int index)
    {
        var radius = Math.Max(40, (Math.Min(Bounds.Width, Bounds.Height) / 2) - LabelSpace);
        var angle = AngleOf(index);
        return new Point((Bounds.Width / 2) + (radius * Math.Cos(angle)), (Bounds.Height / 2) + (radius * Math.Sin(angle)));
    }

    private double AngleOf(int index) => (index * Math.PI * 2 / Graph!.Nodes.Count) - (Math.PI / 2);

    private void DrawLabel(DrawingContext context, GenreNode node, int index, bool isStrong)
    {
        var typeface = new Typeface(
            Avalonia.Application.Current?.FindResource("Font.Main") as FontFamily ?? FontFamily.Default,
            weight: isStrong ? FontWeight.SemiBold : FontWeight.Normal);
        var text = new FormattedText(
            node.Name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, TextSize, node.IsExcluded ? MutedInk : Ink)
        {
            MaxLineCount = 1, MaxTextWidth = LabelSpace - 16, Trimming = TextTrimming.CharacterEllipsis,
        };
        if (node.IsExcluded)
        {
            text.SetTextDecorations(TextDecorations.Strikethrough);
        }

        var (at, angle) = (At(index), AngleOf(index));
        var (x, y) = (Math.Cos(angle), Math.Sin(angle));
        if (Graph!.Nodes.Count <= MaxStraightLabels)
        {
            context.DrawText(text, new Point(
                at.X + (x * 14) + (Math.Abs(x) < 0.3 ? -text.Width / 2 : x < 0 ? -text.Width : 0),
                at.Y + (y * 18) - (text.Height / 2)));
            return;
        }

        // Sol yarıda yazı baş aşağı durmasın diye ters yönden başlar.
        var isLeft = x < -0.001;
        using (context.PushTransform(Matrix.CreateRotation(isLeft ? angle + Math.PI : angle) * Matrix.CreateTranslation(at.X, at.Y)))
        {
            context.DrawText(text, new Point(isLeft ? -text.Width - 14 : 14, -text.Height / 2));
        }
    }

    private int HitTest(Point position)
    {
        var best = -1;
        var bestDistance = HitRadius;
        for (var i = 0; i < (Graph?.Nodes.Count ?? 0); i++)
        {
            var offset = position - At(i);
            var distance = Math.Sqrt((offset.X * offset.X) + (offset.Y * offset.Y));
            if (distance < bestDistance)
            {
                (best, bestDistance) = (i, distance);
            }
        }

        return best;
    }

    private void SetHovered(int index)
    {
        if (_hovered != index)
        {
            _hovered = index;
            Cursor = index >= 0 ? new Cursor(StandardCursorType.Hand) : null;
            InvalidateVisual();
        }
    }

    private sealed class GraphPeer(GenreGraphView owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override bool IsControlElementCore() => true;
    }
}
