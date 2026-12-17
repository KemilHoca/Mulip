using Mulip.Application.Demo;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Core.Listening;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

public sealed class DemoHistoryTests
{
    private readonly ManualClock _clock = new() { Now = new(2026, 12, 17, 9, 30, 0, TimeSpan.Zero) };

    [Fact]
    public void Sample_history_is_marked_repeatable_and_never_in_the_future()
    {
        var library = DemoSeed.Create(_clock.Now, new Dictionary<string, DemoMediaFiles>());
        var events = DemoHistory.Create(library, _clock);

        Assert.InRange(events.Count, 200, 500);
        Assert.All(events, item => Assert.True(DemoHistory.IsSample(item) && item.EndedAt < _clock.Now && item.EndedAt >= item.StartedAt));
        Assert.Equal(events.Count, events.DistinctBy(item => item.Id).Count());
        Assert.Equal(events.Select(item => (item.SongId, item.StartedAt)), DemoHistory.Create(library, _clock).Select(item => (item.SongId, item.StartedAt)));
        Assert.True(ListeningStatistics.StreakOf(events, new(2026, 12, 17), TimeZoneInfo.Utc).Current >= 8);
        Assert.False(DemoHistory.IsSample(events[0] with { Id = Guid.NewGuid() }));
        Assert.All(DemoHistory.CreateGoals(_clock.Now).Goals, goal => Assert.True(goal.IsValid()));
    }

    [Fact]
    public void Every_song_gets_a_reason_even_without_a_mix()
    {
        var library = DemoSeed.Create(_clock.Now, new Dictionary<string, DemoMediaFiles>());
        var profile = new MixProfile(library, DemoHistory.Create(library, _clock), MixSettings.Default, _clock.Now);
        Assert.All(library.Songs, song => Assert.NotNull(profile.Explain(song.Id)));
        Assert.Equal(MixReasonKind.GoodFlow, profile.Explain(Guid.NewGuid()).Kind);
    }
}
