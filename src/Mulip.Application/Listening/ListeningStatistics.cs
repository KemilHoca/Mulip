using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Listening;

public enum StatisticsPeriod
{
    Day,
    Week,
    Month,
    Year,
    All,
    Custom,
}

/// <summary>Zaman grafiğinin adımı.</summary>
public enum StatisticsStep
{
    Hour,
    Day,
    Week,
    Month,
    Year,
}

public enum StatisticsMetric
{
    /// <summary>Gerçek dinleme süresi (saniye).</summary>
    Time,
    Plays,
    Artists,
}

/// <summary>Grafiğin neyi karşılaştırdığı.</summary>
public enum StatisticsSubject
{
    OverTime,
    HourOfDay,
    Weekday,
    Songs,
    Artists,
    Albums,
    Genres,
}

/// <summary>Yerel takvim günleri; iki uç da dahildir.</summary>
public readonly record struct DateRange(DateOnly First, DateOnly Last)
{
    public int Days => Last.DayNumber - First.DayNumber + 1;

    public bool Contains(DateOnly day) => day >= First && day <= Last;
}

public sealed record StatisticsTotals(TimeSpan Time, int Plays, int Songs, int Artists)
{
    public static StatisticsTotals Empty { get; } = new(TimeSpan.Zero, 0, 0, 0);

    public double Of(StatisticsMetric metric) => metric switch
    {
        StatisticsMetric.Time => Time.TotalSeconds,
        StatisticsMetric.Plays => Plays,
        _ => Artists,
    };
}

/// <param name="At">Zaman grafiğinde dilimin başlangıcı (yerel).</param>
/// <param name="Number">Saat (0–23) veya haftanın günü.</param>
/// <param name="Id">Şarkı, sanatçı, albüm veya tür.</param>
public sealed record StatisticsPoint(double Value, DateTime? At = null, int Number = 0, Guid? Id = null);

/// <param name="Current">Bugün veya dün biten kesintisiz gün sayısı.</param>
public sealed record ListeningStreak(int Current, int Longest);

/// <summary>
/// Dinleme olaylarından hesaplanan istatistikler. Hiçbiri saklanmaz; geçmiş değişince yeniden hesaplanır. Gün ve saat,
/// verilen saat dilimine göredir.
/// </summary>
public static class ListeningStatistics
{
    public static DateRange RangeOf(StatisticsPeriod period, DateOnly today, DateOnly? firstDay, DayOfWeek firstDayOfWeek) => period switch
    {
        StatisticsPeriod.Day => new(today, today),
        StatisticsPeriod.Week => new(StartOf(StatisticsStep.Week, today, firstDayOfWeek), StartOf(StatisticsStep.Week, today, firstDayOfWeek).AddDays(6)),
        StatisticsPeriod.Month => new(new(today.Year, today.Month, 1), new DateOnly(today.Year, today.Month, 1).AddMonths(1).AddDays(-1)),
        StatisticsPeriod.Year => new(new(today.Year, 1, 1), new(today.Year, 12, 31)),
        _ => new(firstDay is { } first && first < today ? first : today, today),
    };

    /// <summary>Önceki eşdeğer dönem: ay için önceki ay, diğerlerinde aynı uzunlukta hemen öncesi.</summary>
    public static DateRange PreviousOf(StatisticsPeriod period, DateRange range) => period switch
    {
        StatisticsPeriod.Month => new(range.First.AddMonths(-1), range.First.AddDays(-1)),
        StatisticsPeriod.Year => new(range.First.AddYears(-1), range.First.AddDays(-1)),
        _ => new(range.First.AddDays(-range.Days), range.First.AddDays(-1)),
    };

    public static StatisticsStep DefaultStepOf(DateRange range) => range.Days switch
    {
        1 => StatisticsStep.Hour,
        <= 31 => StatisticsStep.Day,
        <= 120 => StatisticsStep.Week,
        <= 1100 => StatisticsStep.Month,
        _ => StatisticsStep.Year,
    };

    /// <param name="since">İstatistik sıfırlama anı; öncesindeki olaylar geçmişte kalır ama sayılmaz.</param>
    public static IReadOnlyList<ListeningEvent> Select(
        IReadOnlyList<ListeningEvent> events, DateRange range, TimeZoneInfo zone, DateTimeOffset? since = null) =>
        [.. events.Where(item => (since is null || item.StartedAt >= since) && range.Contains(item.DayIn(zone)))];

    /// <summary>Süre bütün denemeleri, sayılar yalnız "dinlendi" sayılanları kapsar. Silinmiş şarkılar da dahildir.</summary>
    public static StatisticsTotals TotalsOf(IEnumerable<ListeningEvent> events)
    {
        var all = events.ToList();
        var counted = all.Where(item => item.IsCounted()).ToList();
        return new(
            TimeSpan.FromTicks(all.Sum(item => item.Listened.Ticks)),
            counted.Count,
            counted.Select(item => item.SongId).Distinct().Count(),
            counted.Select(item => item.Song.Artist.Id).Where(id => id != Artist.Unknown.Id).Distinct().Count());
    }

    /// <summary>Boş dilimler de 0 olarak döner; grafikte boşluk görünmez.</summary>
    public static IReadOnlyList<StatisticsPoint> OverTime(
        IReadOnlyList<ListeningEvent> selected, DateRange range, StatisticsStep step, StatisticsMetric metric, TimeZoneInfo zone, DayOfWeek firstDayOfWeek)
    {
        var groups = selected.ToLookup(item => SlotOf(TimeZoneInfo.ConvertTime(item.StartedAt, zone).DateTime, step, firstDayOfWeek));
        var points = new List<StatisticsPoint>();
        var end = range.Last.ToDateTime(new TimeOnly(23, 0));
        for (var slot = SlotOf(range.First.ToDateTime(TimeOnly.MinValue), step, firstDayOfWeek); slot <= end; slot = Next(slot, step))
        {
            points.Add(new(TotalsOf(groups[slot]).Of(metric), slot));
        }

        return points;
    }

    public static IReadOnlyList<StatisticsPoint> ByHour(IReadOnlyList<ListeningEvent> selected, StatisticsMetric metric, TimeZoneInfo zone)
    {
        var groups = selected.ToLookup(item => TimeZoneInfo.ConvertTime(item.StartedAt, zone).Hour);
        return [.. Enumerable.Range(0, 24).Select(hour => new StatisticsPoint(TotalsOf(groups[hour]).Of(metric), Number: hour))];
    }

    public static IReadOnlyList<StatisticsPoint> ByWeekday(
        IReadOnlyList<ListeningEvent> selected, StatisticsMetric metric, TimeZoneInfo zone, DayOfWeek firstDayOfWeek)
    {
        var groups = selected.ToLookup(item => (int)item.DayIn(zone).DayOfWeek);
        return
        [
            .. Enumerable.Range((int)firstDayOfWeek, 7).Select(day => day % 7)
                .Select(day => new StatisticsPoint(TotalsOf(groups[day]).Of(metric), Number: day)),
        ];
    }

    /// <summary>
    /// En çok dinlenenler, büyükten küçüğe. Çöpteki veya silinmiş şarkılar listede yer almaz. Sanatçı, albüm ve tür,
    /// şarkının bugünkü bilgisinden alınır; düzeltilen bilgi eski dinlemelere de yansır.
    /// </summary>
    public static IReadOnlyList<StatisticsPoint> Top(
        IReadOnlyList<ListeningEvent> selected, StatisticsSubject subject, StatisticsMetric metric, LibraryData library, int count)
    {
        var index = LibraryIndex.Of(library);
        return
        [
            .. selected.Where(item => index.Songs.ContainsKey(item.SongId))
                .SelectMany(item => KeysOf(index, item.SongId, subject).Select(id => (Id: id, Event: item)))
                .GroupBy(pair => pair.Id, pair => pair.Event)
                .Select(group => (group.Key, Totals: TotalsOf(group)))
                .Select(item => (item.Key, Value: item.Totals.Of(metric), item.Totals.Time))
                .Where(item => item.Value > 0)
                .OrderByDescending(item => item.Value).ThenByDescending(item => item.Time).ThenBy(item => item.Key)
                .Take(count)
                .Select(item => new StatisticsPoint(item.Value, Id: item.Key)),
        ];
    }

    /// <summary>En az bir sayılan dinleme olan günlerin kesintisiz dizisi.</summary>
    public static ListeningStreak StreakOf(IEnumerable<ListeningEvent> events, DateOnly today, TimeZoneInfo zone)
    {
        var days = events.Where(item => item.IsCounted()).Select(item => item.DayIn(zone)).Distinct().Order().ToList();
        var (longest, run) = (0, 0);
        DateOnly? previous = null;
        foreach (var day in days)
        {
            run = previous?.AddDays(1) == day ? run + 1 : 1;
            longest = Math.Max(longest, run);
            previous = day;
        }

        // Bugün henüz dinlenmediyse dünkü seri kopmuş sayılmaz.
        return new(previous >= today.AddDays(-1) ? run : 0, longest);
    }

    public static DateOnly StartOf(StatisticsStep step, DateOnly day, DayOfWeek firstDayOfWeek) => step switch
    {
        StatisticsStep.Week => day.AddDays(-(((int)day.DayOfWeek - (int)firstDayOfWeek + 7) % 7)),
        StatisticsStep.Month => new(day.Year, day.Month, 1),
        StatisticsStep.Year => new(day.Year, 1, 1),
        _ => day,
    };

    private static IEnumerable<Guid> KeysOf(LibraryIndex index, Guid songId, StatisticsSubject subject) => subject switch
    {
        StatisticsSubject.Artists => index.PrimaryArtistOf(songId).Id is var artist && artist != Artist.Unknown.Id ? [artist] : [],
        StatisticsSubject.Albums => index.AlbumOf(songId) is { } album ? [album.Id] : [],
        StatisticsSubject.Genres => index.GenresOfSong(songId).Select(genre => genre.Id).Distinct(),
        _ => [songId],
    };

    private static DateTime SlotOf(DateTime local, StatisticsStep step, DayOfWeek firstDayOfWeek) => step == StatisticsStep.Hour
        ? new DateTime(local.Year, local.Month, local.Day, local.Hour, 0, 0)
        : StartOf(step, DateOnly.FromDateTime(local), firstDayOfWeek).ToDateTime(TimeOnly.MinValue);

    private static DateTime Next(DateTime slot, StatisticsStep step) => step switch
    {
        StatisticsStep.Hour => slot.AddHours(1),
        StatisticsStep.Day => slot.AddDays(1),
        StatisticsStep.Week => slot.AddDays(7),
        StatisticsStep.Month => slot.AddMonths(1),
        _ => slot.AddYears(1),
    };
}
