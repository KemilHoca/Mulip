using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

/// <summary>
/// Şarkı satırının ve başlığının ortak sütun düzeni. Sırasıyla dokuz çocuk bekler: parça no, ad, sanatçı, albüm, tür,
/// yayın tarihi, eklenme, favori, süre. Dar listede isteğe bağlı sütunlar kendiliğinden gizlenir.
/// </summary>
public sealed class SongColumnsPanel : Panel
{
    public static readonly StyledProperty<bool> ShowsTrackProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsTrack));

    public static readonly StyledProperty<bool> ShowsAlbumProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsAlbum));

    public static readonly StyledProperty<bool> ShowsGenresProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsGenres));

    public static readonly StyledProperty<bool> ShowsReleaseDateProperty =
        AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsReleaseDate));

    public static readonly StyledProperty<bool> ShowsAddedAtProperty = AvaloniaProperty.Register<SongColumnsPanel, bool>(nameof(ShowsAddedAt));

    private const double Gap = 12;

    /// <summary>İsteğe bağlı sütunlar ancak ad ve sanatçıya bu kadar yer kalıyorsa görünür.</summary>
    private const double MinimumFlexible = 130;

    static SongColumnsPanel() =>
        AffectsMeasure<SongColumnsPanel>(ShowsTrackProperty, ShowsAlbumProperty, ShowsGenresProperty, ShowsReleaseDateProperty, ShowsAddedAtProperty);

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

        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var widths = Widths(finalSize.Width);
        var left = 0.0;
        for (var index = 0; index < Children.Count; index++)
        {
            Children[index].Arrange(new Rect(left, 0, widths[index], finalSize.Height));
            left += widths[index] > 0 ? widths[index] + Gap : 0;
        }

        return finalSize;
    }

    private double[] Widths(double total)
    {
        // Sabit sütunlar: parça no, yayın tarihi, eklenme, favori, süre. Esnekler: ad 3, sanatçı 2, albüm 2, tür 1,5 pay.
        // Sabit sütunlar yazı boyutuyla birlikte genişler; yoksa "Süre" gibi başlıklar bölünür.
        var text = this.TryFindResource("FontSize.Body", out var size) && size is double body ? Math.Max(1, body / 14) : 1;
        double[] widths = [ShowsTrack ? 34 * text : 0, 0, 0, 0, 0, 0, 0, 28, 58 * text];
        double[] shares = [0, 3, 2, 0, 0, 0, 0, 0, 0];
        TryAdd(ShowsAlbum, 3, 0, 2);
        TryAdd(ShowsReleaseDate, 5, 84 * text, 0);
        TryAdd(ShowsGenres, 4, 0, 1.5);
        TryAdd(ShowsAddedAt, 6, 120 * text, 0);

        var unit = Math.Max(0, Free(widths, shares) / shares.Sum());
        for (var index = 0; index < widths.Length; index++)
        {
            widths[index] += shares[index] * unit;
        }

        return widths;

        void TryAdd(bool isWanted, int column, double width, double share)
        {
            if (!isWanted)
            {
                return;
            }

            (widths[column], shares[column]) = (width, share);
            if (Free(widths, shares) / shares.Sum() * 2 < MinimumFlexible)
            {
                (widths[column], shares[column]) = (0, 0);
            }
        }

        double Free(double[] fixedWidths, double[] flexible)
        {
            var count = fixedWidths.Zip(flexible).Count(column => column.First > 0 || column.Second > 0);
            return total - fixedWidths.Sum() - ((count - 1) * Gap);
        }
    }
}
