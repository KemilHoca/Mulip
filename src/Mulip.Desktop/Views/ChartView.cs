using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Media;
using Avalonia.Threading;
using Mulip.Core.Preferences;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Çizgi, alan, sütun, yatay çubuk ve halka grafik. Nokta fareyle veya ok tuşlarıyla seçilir; ayrıntısı grafiğin
/// üstünde gösterilir. Sanatçı, şarkı, albüm veya tür gösteren nokta tıklanınca ya da Enter ile açılır. Renkler açık ve koyu
/// yüzeyde renk körlüğü denetiminden geçmiştir.
/// </summary>
public sealed class ChartView : Control
{
    public static readonly StyledProperty<ChartData?> DataProperty = AvaloniaProperty.Register<ChartView, ChartData?>(nameof(Data));

    public static readonly StyledProperty<ChartKind> KindProperty = AvaloniaProperty.Register<ChartView, ChartKind>(nameof(Kind));

    public static readonly StyledProperty<int> SelectedIndexProperty = AvaloniaProperty.Register<ChartView, int>(nameof(SelectedIndex), -1);

    public static readonly StyledProperty<bool> ReducesMotionProperty = AvaloniaProperty.Register<ChartView, bool>(nameof(ReducesMotion));

    public static readonly StyledProperty<IBrush?> InkProperty = AvaloniaProperty.Register<ChartView, IBrush?>(nameof(Ink));

    public static readonly StyledProperty<IBrush?> MutedInkProperty = AvaloniaProperty.Register<ChartView, IBrush?>(nameof(MutedInk));

    public static readonly StyledProperty<IBrush?> GridProperty = AvaloniaProperty.Register<ChartView, IBrush?>(nameof(Grid));

    public static readonly StyledProperty<IBrush?> SurfaceProperty = AvaloniaProperty.Register<ChartView, IBrush?>(nameof(Surface));

    /// <summary>Yazı boyutu ayarıyla değişir; eksenlere ayrılan yer de onunla büyür.</summary>
    public static readonly StyledProperty<double> TextSizeProperty = AvaloniaProperty.Register<ChartView, double>(nameof(TextSize), StandardTextSize);

    /// <summary>Kimliği olan noktayı (sanatçı, şarkı, albüm, tür) açar; tarih ve saat noktalarında kullanılmaz.</summary>
    public static readonly StyledProperty<ICommand?> OpenCommandProperty = AvaloniaProperty.Register<ChartView, ICommand?>(nameof(OpenCommand));

    /// <summary>Vurgu rengi; tek serili grafikler ve pastanın ilk dilimi bu renktedir.</summary>
    public static readonly StyledProperty<IBrush?> AccentProperty = AvaloniaProperty.Register<ChartView, IBrush?>(nameof(Accent));

    private const double StandardTextSize = 12;
    private const double TopSpace = 10;
    private const double MaxBar = 24;
    private const int DonutSlices = 5;

    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private static readonly Color[] LightSeries = [Color.Parse("#00A878"), Color.Parse("#F47230"), Color.Parse("#257DE0"), Color.Parse("#F2A600"), Color.Parse("#6A4CE2")];
    private static readonly Color[] DarkSeries = [Color.Parse("#00A878"), Color.Parse("#E76624"), Color.Parse("#338CED"), Color.Parse("#D28E05"), Color.Parse("#9887EF")];

    private readonly DispatcherTimer _animation;
    private DateTime _animatedFrom;
    private double _growth = 1;
    private int _hovered = -1;

    /// <summary>Basılan ve bırakılınca açılacak nokta.</summary>
    private ChartPoint? _pressed;

    /// <summary>Tıklanarak seçimi kaldırılan nokta; fare ondan ayrılana kadar üzerine gelmek onu yeniden göstermez.</summary>
    private int _released = -1;

    /// <summary>Pencerenin başka bir yerine tıklanınca seçimi kaldırmak için dinlenen pencere.</summary>
    private TopLevel? _window;

    static ChartView()
    {
        AffectsRender<ChartView>(DataProperty, KindProperty, SelectedIndexProperty, InkProperty, MutedInkProperty, GridProperty, SurfaceProperty, AccentProperty, TextSizeProperty);
        AffectsMeasure<ChartView>(DataProperty, KindProperty, TextSizeProperty);
        FocusableProperty.OverrideDefaultValue<ChartView>(true);
    }

    public ChartView()
    {
        _animation = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, (_, _) => Animate());
        _animation.Stop();
    }

    public double TextSize
    {
        get => GetValue(TextSizeProperty);
        set => SetValue(TextSizeProperty, value);
    }

    private double AxisWidth => 52 * TextSize / StandardTextSize;

    private double AxisHeight => 22 * TextSize / StandardTextSize;

    private double RowHeight => 30 * Math.Max(1, TextSize / StandardTextSize);

    public ChartData? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public ChartKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public int SelectedIndex
    {
        get => GetValue(SelectedIndexProperty);
        set => SetValue(SelectedIndexProperty, value);
    }

    public bool ReducesMotion
    {
        get => GetValue(ReducesMotionProperty);
        set => SetValue(ReducesMotionProperty, value);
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

    public IBrush? Grid
    {
        get => GetValue(GridProperty);
        set => SetValue(GridProperty, value);
    }

    public IBrush? Surface
    {
        get => GetValue(SurfaceProperty);
        set => SetValue(SurfaceProperty, value);
    }

    public IBrush? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public ICommand? OpenCommand
    {
        get => GetValue(OpenCommandProperty);
        set => SetValue(OpenCommandProperty, value);
    }

    private IReadOnlyList<ChartPoint> Points => Data?.Points ?? [];

    private Color[] Series => SeriesFor((Accent as ISolidColorBrush)?.Color, ActualThemeVariant == Avalonia.Styling.ThemeVariant.Light);

    /// <summary>İlk renk vurgu rengidir; hazır renklerden ona en çok benzeyeni çıkar ki pastada iki dilim karışmasın.</summary>
    public static Color[] SeriesFor(Color? accent, bool isLight)
    {
        var colors = isLight ? LightSeries : DarkSeries;
        if (accent is not { } first)
        {
            return colors;
        }

        var closest = colors.MinBy(color => Math.Pow(color.R - first.R, 2) + Math.Pow(color.G - first.G, 2) + Math.Pow(color.B - first.B, 2));
        return [first, .. colors.Where(color => color != closest)];
    }

    private int Active => _hovered >= 0 ? _hovered : SelectedIndex;

    public override void Render(DrawingContext context)
    {
        // Boş alan da fareyi algılar.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));
        if (Points.Count == 0 || Data is not { } data)
        {
            return;
        }

        switch (Kind)
        {
            case ChartKind.Bar:
                DrawBars(context, data);
                break;
            case ChartKind.Donut:
                DrawDonut(context, data);
                break;
            default:
                DrawSeries(context, data);
                break;
        }

        // Çerçeve yalnız Tab ile gelindiğinde çizilir: klavye kullanan nerede olduğunu görür, fareyle tıklayan görmez.
        if (Classes.Contains(":focus-visible"))
        {
            context.DrawRectangle(null, new Pen(new SolidColorBrush(Series[0]), 1), new RoundedRect(new Rect(Bounds.Size).Deflate(0.5), 6));
        }
    }

    protected override Size MeasureOverride(Size availableSize) => new(
        double.IsInfinity(availableSize.Width) ? 400 : availableSize.Width,
        Kind == ChartKind.Bar ? Math.Max(1, Points.Count) * RowHeight : 220);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DataProperty || change.Property == KindProperty)
        {
            (_hovered, SelectedIndex) = (-1, -1);
            if (ReducesMotion || change.OldValue is null)
            {
                _growth = 1;
                return;
            }

            (_growth, _animatedFrom) = (0, DateTime.UtcNow);
            _animation.Start();
        }
        else if (change.Property == IsFocusedProperty || change.Property == ThemeVariantScope.ActualThemeVariantProperty)
        {
            InvalidateVisual();
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var index = HitTest(e.GetPosition(this));
        SetHovered(index);
        Cursor = OpenableAt(index) is null ? null : HandCursor;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        SetHovered(-1);
        Cursor = null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus(NavigationMethod.Pointer);
        e.Handled = true;
        var index = HitTest(e.GetPosition(this));
        _pressed = e.Properties.IsLeftButtonPressed ? OpenableAt(index) : null;
        if (_pressed is not null)
        {
            return;
        }

        if (index >= 0 && index == SelectedIndex)
        {
            // Aynı noktaya ikinci tıklama seçimi kaldırır; fare hâlâ üstünde olsa da ayrıntı kapanır.
            (_released, _hovered) = (index, -1);
            index = -1;
        }

        SetCurrentValue(SelectedIndexProperty, index);
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        // Düğmedeki gibi: fare başka yere kaydırılıp bırakılırsa bir şey açılmaz.
        var (pressed, position) = (_pressed, e.GetPosition(this));
        _pressed = null;
        if (pressed is not null && new Rect(Bounds.Size).Contains(position) && OpenableAt(HitTest(position)) == pressed)
        {
            OpenCommand!.Execute(pressed);
            e.Handled = true;
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _window?.AddHandler(PointerPressedEvent, OnWindowPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _window?.RemoveHandler(PointerPressedEvent, OnWindowPressed);
        _window = null;
    }

    /// <summary>Grafiğin dışına tıklanınca seçili nokta bırakılır; ayrıntı kutusu ekranda takılı kalmaz.</summary>
    private void OnWindowPressed(object? sender, PointerPressedEventArgs e)
    {
        if (SelectedIndex >= 0 && e.Source is Visual source && source != this && !this.IsVisualAncestorOf(source))
        {
            SetCurrentValue(SelectedIndexProperty, -1);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        var (back, forward) = Kind is ChartKind.Bar or ChartKind.Donut ? (Key.Up, Key.Down) : (Key.Left, Key.Right);
        if (Points.Count > 0 && (e.Key == back || e.Key == forward))
        {
            SetCurrentValue(SelectedIndexProperty, Math.Clamp(SelectedIndex + (e.Key == forward ? 1 : -1), 0, Points.Count - 1));
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && OpenableAt(SelectedIndex) is { } point)
        {
            OpenCommand!.Execute(point);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && SelectedIndex >= 0)
        {
            SetCurrentValue(SelectedIndexProperty, -1);
            e.Handled = true;
        }
    }

    /// <summary>Açılabilecek nokta; boş alan, tarih noktası ve "Diğer" dilimi için boştur.</summary>
    private ChartPoint? OpenableAt(int index)
    {
        var points = Kind == ChartKind.Donut ? Slices() : Points;
        return index >= 0 && index < points.Count && points[index] is { Id: not null } point && OpenCommand?.CanExecute(point) == true ? point : null;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ChartPeer(this);

    /// <summary>Temiz aralıklar: sayıda 1-2-5, sürede dakika ve saat katları.</summary>
    internal static double TickStep(double max, bool isTime)
    {
        var rough = Math.Max(max, isTime ? 60 : 1) / 4;
        if (isTime)
        {
            double[] steps = [60, 300, 600, 900, 1800, 3600, 7200, 10800, 18000, 36000, 72000, 180000, 360000];
            return steps.FirstOrDefault(step => step >= rough) is var found and > 0 ? found : Math.Ceiling(rough / 360000) * 360000;
        }

        var power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        return Math.Max(1, new[] { 1, 2, 5, 10 }.Select(step => step * power).First(step => step >= rough));
    }

    private void DrawSeries(DrawingContext context, ChartData data)
    {
        var plot = PlotArea();
        var max = Math.Max(Points.Max(point => point.Value), data.Comparison?.DefaultIfEmpty(0).Max() ?? 0);
        var step = TickStep(max, data.IsTime);
        var top = Math.Max(step, Math.Ceiling(max / step) * step);
        for (var tick = 0.0; tick <= top + (step / 2); tick += step)
        {
            var y = Math.Round(plot.Bottom - (tick / top * plot.Height)) + 0.5;
            context.DrawLine(new Pen(Grid, 1), new Point(plot.Left, y), new Point(plot.Right, y));
            var label = Text(data.Format(tick), MutedInk);
            context.DrawText(label, new Point(plot.Left - label.Width - 8, y - (label.Height / 2)));
        }

        var slot = plot.Width / Points.Count;
        Point At(int index, double value) => new(plot.Left + ((index + 0.5) * slot), plot.Bottom - (value / top * plot.Height * _growth));
        var accent = new SolidColorBrush(Series[0]);
        if (data.Comparison is { } comparison)
        {
            // Önceki dönem, karışmaması için nötr ve kesiklidir.
            DrawLine(context, [.. comparison.Take(Points.Count).Select((value, index) => At(index, value))], new Pen(MutedInk, 1.5, new DashStyle([4, 3], 0)));
        }

        if (Kind == ChartKind.Column)
        {
            var width = Math.Max(1, Math.Min(MaxBar, slot - 2));
            for (var i = 0; i < Points.Count; i++)
            {
                var peak = At(i, Points[i].Value);
                if (Points[i].Value > 0)
                {
                    var bar = new Rect(peak.X - (width / 2), peak.Y, width, Math.Max(1, plot.Bottom - peak.Y));
                    var radius = Math.Min(4, Math.Min(width / 2, bar.Height));
                    context.DrawRectangle(Active < 0 || Active == i ? accent : new SolidColorBrush(Series[0], 0.45), null, new RoundedRect(bar, radius, radius, 0, 0));
                }
            }
        }
        else
        {
            Point[] line = [.. Points.Select((point, index) => At(index, point.Value))];
            if (Kind == ChartKind.Area)
            {
                var area = new StreamGeometry();
                using (var path = area.Open())
                {
                    path.BeginFigure(new Point(line[0].X, plot.Bottom), isFilled: true);
                    foreach (var point in line)
                    {
                        path.LineTo(point);
                    }

                    path.LineTo(new Point(line[^1].X, plot.Bottom));
                    path.EndFigure(isClosed: true);
                }

                context.DrawGeometry(new SolidColorBrush(Series[0], 0.16), null, area);
            }

            DrawLine(context, line, new Pen(accent, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round));
            var marked = Active >= 0 && Active < line.Length ? Active : line.Length - 1;
            if (Active >= 0)
            {
                context.DrawLine(new Pen(MutedInk, 1), new Point(line[marked].X, plot.Top), new Point(line[marked].X, plot.Bottom));
            }

            context.DrawEllipse(accent, new Pen(Surface, 2), line[marked], 5, 5);
        }

        DrawAxisLabels(context, plot, slot);
        if (Active >= 0 && Active < Points.Count)
        {
            DrawTip(context, At(Active, Points[Active].Value), data);
        }
    }

    private void DrawAxisLabels(DrawingContext context, Rect plot, double slot)
    {
        var widest = Points.Max(point => Text(point.Label, MutedInk).Width) + 10;
        var every = Math.Max(1, (int)Math.Ceiling(widest / slot));
        for (var i = 0; i < Points.Count; i += every)
        {
            var label = Text(Points[i].Label, MutedInk);
            var x = Math.Clamp(plot.Left + ((i + 0.5) * slot) - (label.Width / 2), 0, Math.Max(0, Bounds.Width - label.Width));
            context.DrawText(label, new Point(x, plot.Bottom + 5));
        }
    }

    private void DrawBars(DrawingContext context, ChartData data)
    {
        var max = Math.Max(1, Points.Max(point => point.Value));
        var names = Math.Min(Bounds.Width * 0.42, Points.Max(point => Text(point.Label, Ink).Width) + 12);
        var values = Points.Max(point => Text(data.Format(point.Value), MutedInk).Width) + 10;
        var width = Math.Max(10, Bounds.Width - names - values);
        for (var i = 0; i < Points.Count; i++)
        {
            var middle = (i + 0.5) * RowHeight;
            var name = Text(Points[i].Label, Ink, names - 12);
            context.DrawText(name, new Point(0, middle - (name.Height / 2)));
            var bar = new Rect(names, middle - 8, Math.Max(2, Points[i].Value / max * width * _growth), 16);
            context.DrawRectangle(new SolidColorBrush(Series[0], Active < 0 || Active == i ? 1 : 0.45), null, new RoundedRect(bar, 0, 4, 4, 0));
            var value = Text(data.Format(Points[i].Value), MutedInk);
            context.DrawText(value, new Point(bar.Right + 8, middle - (value.Height / 2)));
        }
    }

    private void DrawDonut(DrawingContext context, ChartData data)
    {
        var slices = Slices();
        var total = slices.Sum(slice => slice.Value);
        if (total <= 0)
        {
            return;
        }

        var radius = Math.Min(Bounds.Height / 2, Bounds.Width / 4) - 6;
        var center = new Point(radius + 10, Bounds.Height / 2);
        var start = -Math.PI / 2;
        for (var i = 0; i < slices.Count; i++)
        {
            var sweep = slices[i].Value / total * Math.PI * 2 * _growth;
            var brush = ColorOf(i, slices.Count);
            var isActive = Active == i;
            if (sweep > 0.001)
            {
                var pen = new Pen(Active < 0 || isActive ? brush : new SolidColorBrush(brush.Color, 0.45), isActive ? 32 : 26);
                DrawArc(context, pen, center, radius - 16, start, Math.Max(0.001, sweep - (slices.Count > 1 ? 2.0 / (radius - 16) : 0)));
            }

            start += sweep;
        }

        var sum = Text(data.Format(total), Ink, relativeSize: 1.33, isBold: true);
        context.DrawText(sum, new Point(center.X - (sum.Width / 2), center.Y - (sum.Height / 2)));

        var left = center.X + radius + 24;
        var top = (Bounds.Height - (slices.Count * 28)) / 2;
        for (var i = 0; i < slices.Count; i++)
        {
            var middle = top + ((i + 0.5) * 28);
            context.DrawRectangle(ColorOf(i, slices.Count), null, new RoundedRect(new Rect(left, middle - 5, 10, 10), 2));
            var value = Text($"{data.Format(slices[i].Value)} · {(slices[i].Value / total).ToString("P0", CultureInfo.CurrentCulture)}", MutedInk);
            var name = Text(slices[i].Label, Ink, Math.Max(20, Bounds.Width - left - 26 - value.Width), isBold: Active == i);
            context.DrawText(name, new Point(left + 18, middle - (name.Height / 2)));
            context.DrawText(value, new Point(Bounds.Width - value.Width, middle - (value.Height / 2)));
        }
    }

    /// <summary>En büyük beş dilim; kalanlar nötr renkli "diğer" diliminde toplanır.</summary>
    private List<ChartPoint> Slices()
    {
        var slices = Points.Take(DonutSlices).ToList();
        if (Points.Count > DonutSlices)
        {
            slices.Add(new ChartPoint(Data!.OtherLabel, Data.OtherLabel, Points.Skip(DonutSlices).Sum(point => point.Value)));
        }

        return slices;
    }

    private SolidColorBrush ColorOf(int index, int count) => index < DonutSlices
        ? new SolidColorBrush(Series[index])
        : new SolidColorBrush((MutedInk as ISolidColorBrush)?.Color ?? Colors.Gray, 0.7);

    private void DrawTip(DrawingContext context, Point at, ChartData data)
    {
        var point = Points[Active];
        var value = Text(data.Format(point.Value), Ink, isBold: true);
        var detail = Text(point.Detail, MutedInk);
        var previous = data.Comparison is { } comparison && Active < comparison.Count
            ? Text($"{data.ComparisonLabel}: {data.Format(comparison[Active])}", MutedInk)
            : null;
        var size = new Size(
            Math.Max(Math.Max(value.Width, detail.Width), previous?.Width ?? 0) + 20, value.Height + detail.Height + (previous?.Height ?? 0) + 14);
        var x = Math.Clamp(at.X + 12 + size.Width > Bounds.Width ? at.X - 12 - size.Width : at.X + 12, 0, Math.Max(0, Bounds.Width - size.Width));
        var y = Math.Clamp(at.Y - size.Height - 8, 0, Math.Max(0, Bounds.Height - size.Height));
        context.DrawRectangle(Surface, new Pen(Grid, 1), new RoundedRect(new Rect(new Point(x, y), size), 6));
        context.DrawText(value, new Point(x + 10, y + 6));
        context.DrawText(detail, new Point(x + 10, y + 7 + value.Height));
        if (previous is not null)
        {
            context.DrawText(previous, new Point(x + 10, y + 8 + value.Height + detail.Height));
        }
    }

    private static void DrawLine(DrawingContext context, Point[] points, Pen pen)
    {
        if (points.Length < 2)
        {
            return;
        }

        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(points[0], isFilled: false);
            foreach (var point in points.Skip(1))
            {
                path.LineTo(point);
            }

            path.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, pen, geometry);
    }

    private static void DrawArc(DrawingContext context, Pen pen, Point center, double radius, double start, double sweep)
    {
        // Tam daire tek yayla çizilemez.
        var parts = sweep > Math.PI ? 2 : 1;
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(On(start), isFilled: false);
            for (var i = 1; i <= parts; i++)
            {
                path.ArcTo(On(start + (sweep * i / parts)), new Size(radius, radius), 0, isLargeArc: false, SweepDirection.Clockwise);
            }

            path.EndFigure(isClosed: false);
        }

        context.DrawGeometry(null, pen, geometry);

        Point On(double angle) => new(center.X + (radius * Math.Cos(angle)), center.Y + (radius * Math.Sin(angle)));
    }

    private FormattedText Text(string text, IBrush? brush, double maxWidth = double.PositiveInfinity, double relativeSize = 1, bool isBold = false)
    {
        var typeface = new Typeface(
            Avalonia.Application.Current?.FindResource("Font.Main") as FontFamily ?? FontFamily.Default, weight: isBold ? FontWeight.SemiBold : FontWeight.Normal);
        var formatted = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, TextSize * relativeSize, brush) { MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
        if (!double.IsPositiveInfinity(maxWidth))
        {
            formatted.MaxTextWidth = Math.Max(1, maxWidth);
        }

        return formatted;
    }

    private Rect PlotArea() => new(AxisWidth, TopSpace, Math.Max(10, Bounds.Width - AxisWidth - 8), Math.Max(10, Bounds.Height - TopSpace - AxisHeight));

    /// <summary>Hedef, işaretin kendisinden geniştir: bütün sütun aralığı veya satır.</summary>
    private int HitTest(Point position)
    {
        if (Points.Count == 0)
        {
            return -1;
        }

        if (Kind == ChartKind.Bar)
        {
            return Math.Clamp((int)(position.Y / RowHeight), 0, Points.Count - 1);
        }

        if (Kind == ChartKind.Donut)
        {
            return HitDonut(position);
        }

        var plot = PlotArea();
        return position.X < plot.Left || position.X > plot.Right ? -1
            : Math.Clamp((int)((position.X - plot.Left) / plot.Width * Points.Count), 0, Points.Count - 1);
    }

    private int HitDonut(Point position)
    {
        var slices = Slices();
        var total = slices.Sum(slice => slice.Value);
        var radius = Math.Min(Bounds.Height / 2, Bounds.Width / 4) - 6;
        var offset = position - new Point(radius + 10, Bounds.Height / 2);
        if (position.X > (2 * radius) + 20)
        {
            var row = (int)Math.Floor((position.Y - ((Bounds.Height - (slices.Count * 28)) / 2)) / 28);
            return row >= 0 && row < slices.Count ? row : -1;
        }

        if (total <= 0 || Math.Abs(Math.Sqrt((offset.X * offset.X) + (offset.Y * offset.Y)) - (radius - 16)) > 20)
        {
            return -1;
        }

        var part = ((Math.Atan2(offset.Y, offset.X) + (Math.PI / 2) + (Math.PI * 2)) % (Math.PI * 2)) / (Math.PI * 2) * total;
        for (var i = 0; i < slices.Count; i++)
        {
            part -= slices[i].Value;
            if (part <= 0)
            {
                return i;
            }
        }

        return -1;
    }

    private void SetHovered(int index)
    {
        if (index != _released)
        {
            _released = -1;
        }
        else
        {
            index = -1;
        }

        if (index != _hovered)
        {
            _hovered = index;
            InvalidateVisual();
        }
    }

    private void Animate()
    {
        var part = (DateTime.UtcNow - _animatedFrom).TotalMilliseconds / 300;
        _growth = part >= 1 ? 1 : 1 - Math.Pow(1 - part, 3);
        if (part >= 1)
        {
            _animation.Stop();
        }

        InvalidateVisual();
    }

    /// <summary>Ekran okuyucuya bütün noktaları metin olarak verir.</summary>
    private sealed class ChartPeer(ChartView owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Image;

        protected override string? GetHelpTextCore() => owner.Data is { } data
            ? string.Join("; ", data.Points.Where(point => point.Value > 0).Take(50).Select(point => $"{point.Detail}: {data.Format(point.Value)}"))
            : null;

        protected override bool IsControlElementCore() => true;
    }
}
