using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace Mulip.Desktop.Views;

/// <summary>
/// Şarkı satırının ve başlığının ortak sütun düzeni. Sırasıyla dokuz çocuk bekler: parça no, ad, sanatçı, albüm, tür,
/// yayın tarihi, eklenme, favori, süre. Dar listede isteğe bağlı sütunlar kendiliğinden gizlenir.
/// Başlık (<see cref="IsHeader"/>) sütun aralarına ince çizgi çizer; çizgi sürüklenince yalnız iki yanındaki sütun değişir, çift
/// tıklanınca bütün sütunlar kendiliğinden genişliğe döner. Genişlikler <see cref="ColumnWidthsProperty"/> ile satırlara da geçer.
/// </summary>
public sealed class SongColumnsPanel : Panel
{
    public static readonly StyledProperty<bool> ShowsTrackProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsTrack));

    public static readonly StyledProperty<bool> ShowsAlbumProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsAlbum));

    public static readonly StyledProperty<bool> ShowsGenresProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsGenres));

    public static readonly StyledProperty<bool> ShowsReleaseDateProperty =
        AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsReleaseDate));

    public static readonly StyledProperty<bool> ShowsAddedAtProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsAddedAt));

    /// <summary>Kullanıcının verdiği sütun genişlikleri; listenin kökünde verilir, başlığa ve bütün satırlara kendiliğinden geçer.</summary>
    public static readonly AttachedProperty<IReadOnlyList<double>?> ColumnWidthsProperty =
        AvaloniaProperty.RegisterAttached<SongColumnsPanel, Control, IReadOnlyList<double>?>("ColumnWidths", inherits: true);

    public static readonly StyledProperty<bool> IsHeaderProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(IsHeader));

    public static void SetColumnWidths(Control control, IReadOnlyList<double>? value) => control.SetValue(ColumnWidthsProperty, value);

    public static IReadOnlyList<double>? GetColumnWidths(Control control) => control.GetValue(ColumnWidthsProperty);

    private const double Gap = 12;

    /// <summary>Sürüklenerek verilebilecek en küçük genişlik.</summary>
    private const double MinimumColumn = 48;

    /// <summary>Şarkı adı diğer sütunlar genişlerken bundan daha fazla daralmaz.</summary>
    private const double MinimumName = 100;

    /// <summary>Çizginin iki yanında fareyi yakalayan pay.</summary>
    private const double Grip = 5;

    /// <summary>Pencere daralınca elle verilmiş genişlik en çok buna kadar kendiliğinden küçülür.</summary>
    private const double ComfortableColumn = 80;

    // Çizgi, ad (1) ile eklenme (6) arasında görünen sütunların arasında durur. Favori ve süre sabittir; önlerinde çizgi olmaz.
    private const int TitleColumn = 1;
    private const int LastSizable = 6;

    /// <summary>Sürükleme sürerken gizli sütunun işareti: yer açılsa bile bırakılana kadar ortaya çıkmaz.</summary>
    private const double Hidden = -1;

    private static readonly Cursor ResizeCursor = new(StandardCursorType.SizeWestEast);

    private double[] _arranged = [];
    private (int Column, double X)[] _dividers = [];
    private Drag? _drag;

    /// <summary>Başlıkta bir çizgi sürüklendi; <c>IsFinal</c> bırakınca gelir ve kaydedilmelidir.</summary>
    public event EventHandler<ColumnWidthsChangedEventArgs>? ColumnWidthsChanged;

    public bool IsHeader
    {
        get => GetValue(IsHeaderProperty);
        set => SetValue(IsHeaderProperty, value);
    }

    /// <summary>İsteğe bağlı sütunlar ancak ad ve sanatçıya bu kadar yer kalıyorsa görünür.</summary>
    private const double MinimumFlexible = 130;

    /// <summary>Eklenme günü çalma listesinde hep istenir; varsayılan pencerede albümle birlikte sığsın diye payı daha azdır.</summary>
    private const double MinimumFlexibleWithAddedAt = 100;

    static SongColumnsPanel() =>
        AffectsMeasure<SongColumnsPanel>(ShowsTrackProperty, ShowsAlbumProperty, ShowsGenresProperty, ShowsReleaseDateProperty, ShowsAddedAtProperty,
            ColumnWidthsProperty);

    public bool ShowsTrack
    {
        get => GetValue(ShowsTrackProperty);
        set => SetValue(ShowsTrackProperty, value);
    }

    public bool ShowsAlbum
    {
        get => GetValue(ShowsAlbumProperty);
        set => SetValue(ShowsAlbumProperty, value);
    }

    public bool ShowsGenres
    {
        get => GetValue(ShowsGenresProperty);
        set => SetValue(ShowsGenresProperty, value);
    }

    public bool ShowsReleaseDate
    {
        get => GetValue(ShowsReleaseDateProperty);
        set => SetValue(ShowsReleaseDateProperty, value);
    }

    public bool ShowsAddedAt
    {
        get => GetValue(ShowsAddedAtProperty);
        set => SetValue(ShowsAddedAtProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsFinite(availableSize.Width) ? availableSize.Width : 800;
        var widths = Widths(width);
        var height = 0.0;
        for (var index = 0; index < Children.Count; index++)
        {
            // Genişliği sıfır olan sütunun içeriği komşusunun üstüne taşmaz.
            Children[index].ClipToBounds = true;
            Children[index].Measure(new Size(widths[index], availableSize.Height));
            height = Math.Max(height, widths[index] > 0 ? Children[index].DesiredSize.Height : 0);
        }

        _lines?.Measure(availableSize);

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var widths = Widths(finalSize.Width);
        var left = 0.0;
        var dividers = new List<(int, double)>();
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Arrange(new Rect(left, 0, widths[index], finalSize.Height));
            if (widths[index] > 0 && index is >= TitleColumn and <= LastSizable)
            {
                dividers.Add((index, left + widths[index] + (Gap / 2)));
            }

            left += widths[index] > 0 ? widths[index] + Gap : 0;
        }

        // Son sütunun sağında çizgi yoktur: çekilseydi kalpler yerinden oynardı.
        _dividers = [.. dividers.SkipLast(1)];
        _arranged = widths;
        _lines?.Arrange(new Rect(finalSize));
        _lines?.InvalidateVisual();
        return finalSize;
    }

    /// <summary>Başlıkta çizgileri çizen katman; sütun çocuklarından sayılmaz.</summary>
    private sealed class DividerLines(SongColumnsPanel owner) : Control
    {
        public override void Render(DrawingContext context)
        {
            if (!owner.TryFindResource("Brush.Border", owner.ActualThemeVariant, out var resource) || resource is not IBrush brush)
            {
                return;
            }

            var pen = new Pen(brush, 1);
            foreach (var (_, x) in owner._dividers)
            {
                var line = Math.Round(x) + 0.5;
                context.DrawLine(pen, new Point(line, 2), new Point(line, Math.Max(2, Bounds.Height - 2)));
            }
        }
    }

    private DividerLines? _lines;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsHeaderProperty && IsHeader && _lines is null)
        {
            _lines = new DividerLines(this) { IsHitTestVisible = false };
            VisualChildren.Add(_lines);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!IsHeader)
        {
            return;
        }

        var x = e.GetPosition(this).X;
        if (_drag is { } drag)
        {
            // Biri ne kadar genişlerse öteki o kadar daralır; çizgi imleçle gider, öteki çizgiler yerinde kalır.
            var delta = Math.Clamp(x - drag.StartX, -drag.LeftRoom, drag.RightRoom);
            drag.Widths[drag.Left] = drag.Left == TitleColumn ? 0 : drag.LeftWidth + delta;
            drag.Widths[drag.Right] = drag.RightWidth - delta;
            ColumnWidthsChanged?.Invoke(this, new([.. drag.Widths], IsFinal: false));
            e.Handled = true;
            return;
        }

        Cursor = DividerAt(x) is null ? null : ResizeCursor;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!IsHeader || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || DividerAt(e.GetPosition(this).X) is not { } column)
        {
            return;
        }

        e.Handled = true;
        if (e.ClickCount == 2)
        {
            _drag = null;
            ColumnWidthsChanged?.Invoke(this, new([], IsFinal: true));
            return;
        }

        // Sürükleme başında bütün sütunlar ekrandaki genişliklerinde sabitlenir. Adın değeri 0 kalır: o her zaman kalan yeri alır.
        var saved = GetValue(ColumnWidthsProperty) is { Count: 9 } current ? [.. current] : new double[9];
        var widths = new double[9];
        for (var index = TitleColumn + 1; index <= LastSizable; index++)
        {
            widths[index] = _arranged[index] > 0 ? _arranged[index] : Hidden;
        }

        var right = Enumerable.Range(column + 1, LastSizable - column).First(index => _arranged[index] > 0);
        _drag = new(column, right, e.GetPosition(this).X, _arranged[column], _arranged[right],
            Math.Max(0, _arranged[column] - (column == TitleColumn ? MinimumName : MinimumColumn)),
            Math.Max(0, _arranged[right] - MinimumColumn), widths, saved);
        e.Pointer.Capture(this);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag is not null)
        {
            FinishDrag();
            e.Pointer.Capture(null);
            e.Handled = true;
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        FinishDrag();
    }

    /// <summary>Sürüklemeyi bitirir. Çizgi hiç oynamadıysa bir şey kaydedilmez; gizli sütunlar eski kayıtlı genişliğini korur.</summary>
    private void FinishDrag()
    {
        if (_drag is not { } drag)
        {
            return;
        }

        _drag = null;
        if (_arranged[drag.Right] != drag.RightWidth)
        {
            ColumnWidthsChanged?.Invoke(this, new([.. drag.Widths.Select((width, index) => width == Hidden ? Math.Max(0, drag.Saved[index]) : width)], IsFinal: true));
        }
        else
        {
            ColumnWidthsChanged?.Invoke(this, new(drag.Saved.Any(width => width > 0) ? drag.Saved : [], IsFinal: false));
        }
    }

    private sealed record Drag(
        int Left, int Right, double StartX, double LeftWidth, double RightWidth, double LeftRoom, double RightRoom, double[] Widths, double[] Saved);

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_drag is null)
        {
            Cursor = null;
        }
    }

    /// <summary>Bu noktadaki çizginin sütunu; yoksa <c>null</c>.</summary>
    public int? DividerAt(double x) =>
        _dividers.Where(divider => Math.Abs(divider.X - x) <= Grip).Select(divider => (int?)divider.Column).FirstOrDefault();

    /// <summary>Çizgilerin yeri; testler ve erişilebilirlik için.</summary>
    public IReadOnlyList<(int Column, double X)> Dividers => _dividers;

    /// <summary>Sütunların ekrandaki genişlikleri.</summary>
    public IReadOnlyList<double> ArrangedWidths => _arranged;

    /// <summary>Sabit sütunların yazı boyutuna göre büyüme oranı.</summary>
    private double TextScale() => this.TryFindResource("FontSize.Body", out var size) && size is double body ? Math.Max(1, body / 14) : 1;

    private double[] Widths(double total)
    {
        // Sabit sütunlar: parça no, yayın tarihi, eklenme, favori, süre. Esnekler: ad 3, sanatçı 2, albüm 2, tür 1,5 pay.
        // Sabit sütunlar yazı boyutuyla birlikte genişler; yoksa "Süre" gibi başlıklar bölünür.
        var text = TextScale();
        // Kullanıcının sürükleyerek verdiği genişlik, o sütunun payının yerine geçer; ad her zaman kalan yeri alır.
        var chosen = GetValue(ColumnWidthsProperty) is { Count: 9 } saved ? saved : null;
        double[] widths = [ShowsTrack ? 34 * text : 0, 0, 0, 0, 0, 0, 0, 28, 58 * text];
        double[] shares = [0, 3, 2, 0, 0, 0, 0, 0, 0];
        if (chosen?[2] > 0)
        {
            (widths[2], shares[2]) = (chosen[2], 0);
        }

        // Önce elle genişliği verilmiş sütunlar yerleşir; kendiliğinden olanlar kalan yere sığarsa eklenir.
        foreach (var isChosen in new[] { true, false })
        {
            TryAdd(ShowsAlbum, 3, 0, 2, MinimumFlexible, isChosen);
            TryAdd(ShowsAddedAt, 6, 112 * text, 0, MinimumFlexibleWithAddedAt, isChosen);
            TryAdd(ShowsReleaseDate, 5, 84 * text, 0, MinimumFlexible, isChosen);
            TryAdd(ShowsGenres, 4, 0, 1.5, MinimumFlexible, isChosen);
        }

        var remaining = Free(widths, shares);
        var overflow = Math.Max(0, -remaining);
        var unit = Math.Max(0, remaining / shares.Sum());
        for (var index = 0; index < widths.Length; index++)
        {
            widths[index] += shares[index] * unit;
        }

        // Pencere daralınca verilen genişlikler, ad okunur kalacak kadar orantılı küçülür.
        // Sığmayan kısım (overflow) da geri alınır; yoksa kalpler ve süre sağa taşar.
        var missing = MinimumName - widths[TitleColumn] + overflow;
        var shrinkable = Enumerable.Range(2, LastSizable - 1).Sum(Shrinkable);
        if (missing > 0.5 && shrinkable > 0)
        {
            var ratio = Math.Min(1, missing / shrinkable);
            for (var index = 2; index <= LastSizable; index++)
            {
                var cut = Shrinkable(index) * ratio;
                widths[index] -= cut;
                widths[TitleColumn] += cut;
            }

            widths[TitleColumn] = Math.Max(0, widths[TitleColumn] - overflow);
        }

        return widths;

        void TryAdd(bool isWanted, int column, double width, double share, double minimum, bool isChosen)
        {
            var given = chosen?[column] ?? 0;
            if (!isWanted || given < 0 || given > 0 != isChosen)
            {
                return;
            }

            (widths[column], shares[column]) = isChosen ? (given, 0) : (width, share);

            // Elle genişliği verilmiş sütun, ancak hepsi daralınca bile ada yer kalmıyorsa gizlenir.
            var free = Free(widths, shares);
            if (isChosen
                ? (free + Enumerable.Range(2, LastSizable - 1).Sum(Shrinkable)) / shares.Sum() * shares[TitleColumn] < MinimumName - 0.5
                : free / shares.Sum() * 2 < minimum)
            {
                (widths[column], shares[column]) = (0, 0);
            }
        }

        // Elle verilmiş genişliğin pencere daralınca geri alınabilecek kısmı.
        double Shrinkable(int column) => chosen?[column] > 0 && widths[column] > 0
            ? Math.Max(0, widths[column] - ComfortableColumn)
            : 0;

        double Free(double[] fixedWidths, double[] flexible)
        {
            var count = fixedWidths.Zip(flexible).Count(column => column.First > 0 || column.Second > 0);
            return total - fixedWidths.Sum() - ((count - 1) * Gap);
        }
    }
}

/// <summary>Başlıkta sütun genişlikleri değişti; boş liste "hepsi kendiliğinden" demektir.</summary>
public sealed record ColumnWidthsChangedEventArgs(IReadOnlyList<double> Widths, bool IsFinal);
