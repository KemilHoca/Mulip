using Mulip.Application.Listening;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

public sealed class ListeningHistoryTests
{
    private readonly MemoryDocuments _documents = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(29.9, 180, false)]
    [InlineData(30, 180, true)]
    [InlineData(20, 40, true)]
    [InlineData(19.9, 40, false)]
    [InlineData(29.9, 59.9, false)]
    [InlineData(30, 60, true)]
    [InlineData(29.9, 60, false)]
    [InlineData(30, 0, true)]
    public void Counting_rule_follows_the_specification(double listened, double duration, bool isCounted) =>
        Assert.Equal(isCounted, ListeningRules.IsCounted(TimeSpan.FromSeconds(listened), TimeSpan.FromSeconds(duration)));

    [Fact]
    public void Day_follows_the_local_start_of_the_listen()
    {
        var istanbul = TimeZoneInfo.CreateCustomTimeZone("ist", TimeSpan.FromHours(3), "ist", "ist");
        var listened = Create(new DateTimeOffset(2026, 12, 31, 21, 30, 0, TimeSpan.Zero));
        Assert.Equal(new DateOnly(2027, 1, 1), listened.DayIn(istanbul));
        Assert.Equal(new DateOnly(2026, 12, 31), listened.DayIn(TimeZoneInfo.Utc));
    }

    [Fact]
    public async Task Months_are_separate_documents_and_only_the_changed_one_is_written()
    {
        var history = await OpenAsync();
        var november = Create(new(2026, 11, 30, 23, 59, 0, TimeSpan.Zero));
        var december = Create(new(2026, 12, 1, 0, 1, 0, TimeSpan.Zero));
        await history.AddAsync(december);
        await history.AddAsync(november);
        await history.AddAsync(november);
        Assert.Equal(["history-2026-11", "history-2026-12"], _documents.All.Keys.Order());
        Assert.Equal([november.Id, december.Id], history.Events.Select(item => item.Id));

        var saves = _documents.SaveCount;
        var removed = await history.RemoveAsync(new HashSet<Guid> { december.Id });
        Assert.Equal(saves + 1, _documents.SaveCount);
        var month = (HistoryMonth)_documents.All["history-2026-12"];
        Assert.Equal((0, december.Id), (month.Events.Count, Assert.Single(month.Deleted)));

        await history.RestoreAsync(removed);
        Assert.Equal(2, history.Events.Count);
        Assert.Empty(((HistoryMonth)_documents.All["history-2026-12"]).Deleted);
        Assert.Equal(2, (await OpenAsync()).Events.Count);
    }

    [Fact]
    public async Task Failed_save_is_retried_and_damaged_month_is_set_aside()
    {
        var history = await OpenAsync();
        _documents.FailsToSave = true;
        await history.AddAsync(Create(new(2026, 10, 5, 0, 0, 0, TimeSpan.Zero)));
        Assert.Single(history.Events);
        Assert.Empty(_documents.All);
        _documents.FailsToSave = false;
        await history.AddAsync(Create(new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero)));
        Assert.Equal(2, _documents.All.Count);

        _documents.Damaged.Add("history-2026-10");
        var reopened = await OpenAsync();
        Assert.Equal((1, 1), (reopened.Events.Count, reopened.DamagedMonths));
        Assert.Equal(["history-2026-10"], _documents.Preserved);
    }

    internal static ListeningEvent Create(DateTimeOffset start, double seconds = 60, Guid? song = null, string title = "Şarkı", string artist = "Sanatçı") => new()
    {
        Id = Guid.NewGuid(), SongId = song ?? Guid.NewGuid(), StartedAt = start, EndedAt = start.AddSeconds(seconds),
        Listened = TimeSpan.FromSeconds(seconds), End = ListeningEnd.Finished,
        Song = new() { Title = title, Duration = TimeSpan.FromMinutes(3), Artist = new(Artist.Unknown.Id, artist) },
    };

    private async Task<ListeningHistory> OpenAsync()
    {
        var history = new ListeningHistory(_documents);
        await history.LoadAsync(Token);
        return history;
    }
}
