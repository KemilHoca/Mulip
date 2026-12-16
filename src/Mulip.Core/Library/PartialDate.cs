using System.Globalization;

namespace Mulip.Core.Library;

/// <summary>
/// Yayın tarihi: yalnız yıl, yıl-ay veya tam tarih. Etikette yalnız yıl varsa ay ve gün uydurulmaz.
/// </summary>
public readonly record struct PartialDate : IComparable<PartialDate>
{
    private PartialDate(int year, int? month, int? day) => (Year, Month, Day) = (year, month, day);

    public int Year { get; }

    public int? Month { get; }

    public int? Day { get; }

    /// <summary><c>2019</c>, <c>2019-05</c>, <c>2019-05-03</c> veya bunlarla başlayan saatli değer.</summary>
    public static bool TryParse(string? text, out PartialDate date)
    {
        date = default;
        var parts = (text ?? "").Trim().Split('T', ' ')[0].Split('-');
        if (parts.Length is < 1 or > 3 || parts[0].Length != 4 || !TryRead(parts[0], 1, 9999, out var year))
        {
            return false;
        }

        int? month = null;
        int? day = null;
        if (parts.Length > 1)
        {
            if (!TryRead(parts[1], 1, 12, out var parsedMonth))
            {
                return false;
            }

            month = parsedMonth;
        }

        if (parts.Length > 2)
        {
            if (!TryRead(parts[2], 1, DateTime.DaysInMonth(year, month!.Value), out var parsedDay))
            {
                return false;
            }

            day = parsedDay;
        }

        date = new PartialDate(year, month, day);
        return true;
    }

    public int CompareTo(PartialDate other) =>
        (Year, Month ?? 0, Day ?? 0).CompareTo((other.Year, other.Month ?? 0, other.Day ?? 0));

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{Year:0000}")
        + (Month is { } month ? string.Create(CultureInfo.InvariantCulture, $"-{month:00}") : "")
        + (Day is { } day ? string.Create(CultureInfo.InvariantCulture, $"-{day:00}") : "");

    private static bool TryRead(string text, int min, int max, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
}
