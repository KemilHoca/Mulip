using System.Diagnostics;
using Mulip.Application.Listening;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

public sealed class StatisticsTests
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.CreateCustomTimeZone("ist", TimeSpan.FromHours(3), "ist", "ist");
    private static readonly DateOnly Today = new(2026, 12, 17);

    [Fact]
    public void Ranges_and_previous_periods_follow_the_calendar()
    {
        Assert.Equal(new DateRange(new(2026, 12, 14), new(2026, 12, 20)), Range(StatisticsPeriod.Week));
        Assert.Equal(new DateRange(new(2026, 12, 13), new(2026, 12, 19)),
            ListeningStatistics.RangeOf(StatisticsPeriod.Week, Today, null, DayOfWeek.Sunday));
        Assert.Equal(new DateRange(new(2026, 12, 1), new(2026, 12, 31)), Range(StatisticsPeriod.Month));
        Assert.Equal(new DateRange(new(2026, 11, 1), new(2026, 11, 30)), ListeningStatistics.PreviousOf(StatisticsPeriod.Month, Range(StatisticsPeriod.Month)));
        Assert.Equal(new DateRange(new(2025, 1, 1), new(2025, 12, 31)), ListeningStatistics.PreviousOf(StatisticsPeriod.Year, Range(StatisticsPeriod.Year)));
        Assert.Equal(new DateRange(new(2026, 12, 7), new(2026, 12, 13)), ListeningStatistics.PreviousOf(StatisticsPeriod.Week, Range(StatisticsPeriod.Week)));
        Assert.Equal(new DateRange(new(2024, 3, 5), Today), ListeningStatistics.RangeOf(StatisticsPeriod.All, Today, new(2024, 3, 5), DayOfWeek.Monday));
    }

    [Fact]
    public void Totals_count_time_of_every_try_but_only_real_listens()
    {
        var song = Guid.NewGuid();
        var totals = ListeningStatistics.TotalsOf([At(17, 10, 120, song), At(17, 11, 10, song), At(17, 12, 40, artist: Guid.NewGuid())]);
        Assert.Equal((170, 2, 2, 1), ((int)totals.Time.TotalSeconds, totals.Plays, totals.Songs, totals.Artists));
    }

    [Fact]
    public void Charts_use_local_days_and_show_empty_slots()
    {
        // 23:30 UTC, İstanbul'da ertesi günün 02:30'udur.
        var late = ListeningHistoryTests.Create(new(2026, 12, 15, 23, 30, 0, TimeSpan.Zero));
        var week = Range(StatisticsPeriod.Week);
        var days = ListeningStatistics.OverTime([late], week, StatisticsStep.Day, StatisticsMetric.Plays, Istanbul, DayOfWeek.Monday);
        Assert.Equal([0, 0, 1, 0, 0, 0, 0], days.Select(point => point.Value));
        Assert.Equal(2, ListeningStatistics.ByHour([late], StatisticsMetric.Plays, Istanbul).Single(point => point.Value > 0).Number);
        var weekdays = ListeningStatistics.ByWeekday([late], StatisticsMetric.Plays, Istanbul, DayOfWeek.Monday);
        Assert.Equal((1, 3, 0), (weekdays[0].Number, weekdays.Single(point => point.Value > 0).Number, weekdays[^1].Number));
        Assert.Equal(12, ListeningStatistics.OverTime([], Range(StatisticsPeriod.Year), StatisticsStep.Month, StatisticsMetric.Time, Istanbul, DayOfWeek.Monday).Count);
        Assert.Equal(24, ListeningStatistics.OverTime([], Range(StatisticsPeriod.Day), StatisticsStep.Hour, StatisticsMetric.Time, Istanbul, DayOfWeek.Monday).Count);
    }

    [Fact]
    public void Daylight_saving_does_not_split_or_lose_days()
    {
        // Saat 25 Ekim 2026'da 03:00'ten 02:00'ye alınır: aynı yerel saat iki kez yaşanır.
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var events = new[] { new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), new(2026, 10, 25, 1, 30, 0, TimeSpan.Zero) }
            .Select(start => ListeningHistoryTests.Create(start)).ToList();
        var range = new DateRange(new(2026, 10, 24), new(2026, 10, 26));
        Assert.Equal([0, 2, 0], ListeningStatistics.OverTime(events, range, StatisticsStep.Day, StatisticsMetric.Plays, berlin, DayOfWeek.Monday).Select(point => point.Value));
        Assert.Equal(2, ListeningStatistics.ByHour(events, StatisticsMetric.Plays, berlin)[2].Value);
    }

    [Fact]
    public void Deleted_songs_stay_in_totals_but_leave_the_rankings()
    {
        var now = DateTimeOffset.UnixEpoch;
        var kept = new Song { Id = Guid.NewGuid(), Title = "Kalan", Duration = new(180), AddedAt = now, LastModifiedAt = now };
        var artist = new Artist { Id = Guid.NewGuid(), Name = "Yeni Ad", LastModifiedAt = now };
        var library = LibraryData.Empty with
        {
            Songs = [kept], Artists = [Artist.Unknown, artist], SongArtists = [SongArtistRelation.CreatePrimary(kept.Id, artist.Id, now)],
        };
        List<ListeningEvent> events = [At(17, 10, 60, kept.Id), At(17, 11, 60), At(17, 12, 60)];
        Assert.Equal(3, ListeningStatistics.TotalsOf(events).Plays);
        Assert.Equal([kept.Id], Top(StatisticsSubject.Songs));
        Assert.Equal([artist.Id], Top(StatisticsSubject.Artists));
        Assert.Empty(Top(StatisticsSubject.Albums));

        IEnumerable<Guid?> Top(StatisticsSubject subject) =>
            ListeningStatistics.Top(events, subject, StatisticsMetric.Plays, library, 10).Select(point => point.Id);
    }

    [Fact]
    public void Streak_continues_until_a_day_is_missed()
    {
        List<ListeningEvent> events = [At(10, 10), At(11, 10), At(12, 10), At(13, 10), At(15, 10), At(16, 10), At(16, 11)];
        Assert.Equal(new(2, 4), ListeningStatistics.StreakOf(events, Today, Istanbul));
        Assert.Equal(new(0, 4), ListeningStatistics.StreakOf(events, Today.AddDays(1), Istanbul));
        events.Add(At(17, 9));
        Assert.Equal(new(3, 4), ListeningStatistics.StreakOf(events, Today, Istanbul));

        // Yarım bırakılan deneme gün saydırmaz.
        Assert.Equal(new(0, 0), ListeningStatistics.StreakOf([At(17, 9, seconds: 5)], Today, Istanbul));
    }

    [Fact]
    public async Task Goals_are_announced_once_per_period_and_history_is_kept()
    {
        var clock = new ManualClock { Now = new(2026, 12, 17, 9, 0, 0, TimeSpan.Zero) };
        var documents = new MemoryDocuments();
        var history = new ListeningHistory(documents);
        var goals = new GoalService(documents, history, clock, () => DayOfWeek.Monday);
        await goals.LoadAsync(TestContext.Current.CancellationToken);
        var completed = new List<Goal>();
        goals.Completed += (_, goal) => completed.Add(goal);
        Assert.False(await goals.AddAsync(GoalPeriod.Daily, GoalMetric.Plays, 0));
        Assert.True(await goals.AddAsync(GoalPeriod.Daily, GoalMetric.Plays, 2));
        Assert.True(await goals.AddAsync(GoalPeriod.Weekly, GoalMetric.Minutes, 3));

        await history.AddAsync(At(17, 8));
        Assert.Equal(1, goals.ProgressOf(goals.Goals[0]).Value);
        await history.AddAsync(At(17, 8));
        await history.AddAsync(At(17, 8));
        Assert.Equal([GoalMetric.Plays, GoalMetric.Minutes], completed.Select(goal => goal.Metric));
        Assert.Equal(2, goals.Completions.Count);

        // Geçmişi sıfırlamak aynı dönemin bildirimini yinelemez; yeni gün yeniden sayılır.
        await goals.ClearCompletionsAsync();
        await history.AddAsync(At(17, 8));
        Assert.Equal(2, completed.Count);
        clock.Now = clock.Now.AddDays(1);
        await history.AddAsync(At(18, 8));
        await history.AddAsync(At(18, 8));
        Assert.Equal(3, completed.Count);

        var reopened = new GoalService(documents, history, clock, () => DayOfWeek.Monday);
        await reopened.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal((2, 1), (reopened.Goals.Count, reopened.Completions.Count));
        await reopened.RemoveAsync(reopened.Goals[0].Id);
        Assert.Single(reopened.Goals);
        Assert.Single(reopened.Completions);
    }

    [Fact]
    public void Hundred_thousand_listens_are_summarized_quickly()
    {
        var songs = Enumerable.Range(0, 2000).Select(_ => Guid.NewGuid()).ToArray();
        var events = Enumerable.Range(0, 100_000).Select(i => ListeningHistoryTests.Create(new DateTimeOffset(2022, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(i * 25), song: songs[i % 2000])).ToList();
        var library = LibraryData.Empty with
        {
            Songs = [.. songs.Select(id => new Song { Id = id, Title = "x", Duration = new(60), AddedAt = default, LastModifiedAt = default })],
        };
        var watch = Stopwatch.StartNew();
        var range = ListeningStatistics.RangeOf(StatisticsPeriod.All, Today, new(2022, 1, 1), DayOfWeek.Monday);
        var selected = ListeningStatistics.Select(events, range, Istanbul);
        ListeningStatistics.OverTime(selected, range, StatisticsStep.Month, StatisticsMetric.Time, Istanbul, DayOfWeek.Monday);
        ListeningStatistics.Top(selected, StatisticsSubject.Songs, StatisticsMetric.Plays, library, 10);
        ListeningStatistics.StreakOf(selected, Today, Istanbul);
        Assert.Equal(100_000, selected.Count);
        Assert.True(watch.ElapsedMilliseconds < TimedTests.Limit(2000), $"{watch.ElapsedMilliseconds} ms");
    }

    private static DateRange Range(StatisticsPeriod period) => ListeningStatistics.RangeOf(period, Today, null, DayOfWeek.Monday);

    private static ListeningEvent At(int day, int hour, double seconds = 60, Guid? song = null, Guid? artist = null)
    {
        var listened = ListeningHistoryTests.Create(new(2026, 12, day, hour, 0, 0, TimeSpan.Zero), seconds, song);
        return artist is { } id ? listened with { Song = listened.Song with { Artist = new(id, "Sanatçı") } } : listened;
    }
}
