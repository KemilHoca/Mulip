using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Preferences;

namespace Mulip.UnitTests;

/// <summary>Kütüphanenin dışındaki kayıtların birleştirilmesi: geçmiş, ayarlar, hedefler, Smart Mix ve profil.</summary>
public sealed class AccountMergeTests
{
    private static readonly DateTimeOffset Early = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Late = Early.AddHours(1);

    private static AccountContent Empty { get; } = new()
    {
        Library = LibraryData.Empty,
        Profile = new AccountProfile { Name = "Talha", CreatedAt = Early, LastModifiedAt = Early },
    };

    [Fact]
    public void Listening_events_are_joined_by_id_and_deleted_ones_stay_deleted()
    {
        var (shared, onlyThere, deletedHere, deletedThere) = (Event(1), Event(2), Event(3), Event(4));
        var here = Empty with { History = Months(new HistoryMonth([shared, deletedThere], [deletedHere.Id])) };
        var there = Empty with { History = Months(new HistoryMonth([shared, onlyThere, deletedHere], [deletedThere.Id])) };

        var (merged, report) = AccountMerge.Merge(here, there, Late);

        var month = Assert.Single(merged.History).Value;
        Assert.Equal([shared.Id, onlyThere.Id], month.Events.Select(item => item.Id));
        Assert.Equal(new HashSet<Guid> { deletedHere.Id, deletedThere.Id }, month.Deleted.ToHashSet());
        var count = Count(report, MergeCategory.Listening);
        Assert.Equal((1, 1, 1), (count.Added, count.Deleted, count.DeletionKept));

        var again = AccountMerge.Merge(merged, there, Late).Content;
        Assert.Same(month, again.History.Single().Value);

        static ListeningEvent Event(int minute) => new()
        {
            Id = Guid.NewGuid(),
            SongId = Guid.NewGuid(),
            StartedAt = Early.AddMinutes(minute),
            EndedAt = Early.AddMinutes(minute + 1),
            Listened = TimeSpan.FromMinutes(1),
            End = ListeningEnd.Finished,
            Song = new ListeningSnapshot { Title = "a", Duration = TimeSpan.FromMinutes(1), Artist = new(Guid.NewGuid(), "b") },
        };

        static Dictionary<string, HistoryMonth> Months(HistoryMonth month) => new() { ["history-2026-12"] = month };
    }

    [Fact]
    public void Settings_merge_one_by_one_and_unknown_times_are_not_guessed()
    {
        var here = AppPreferences.Default with
        {
            Theme = ThemeMode.Light,
            TrashRetentionDays = 7,
            VideoVolume = 10,
            ChangedAt = new Dictionary<string, DateTimeOffset> { ["Theme"] = Early, ["TrashRetentionDays"] = Late },
        };
        var there = AppPreferences.Default with
        {
            Theme = ThemeMode.System,
            TrashRetentionDays = 90,
            VideoVolume = 20,
            Audio = new() { CrossfadeSeconds = 4 },
            ChangedAt = new Dictionary<string, DateTimeOffset>
            {
                ["Theme"] = Late,
                ["TrashRetentionDays"] = Early,
                ["Audio.CrossfadeSeconds"] = Early,
            },
        };

        var (merged, report) = AccountMerge.Merge(Empty with { Preferences = here }, Empty with { Preferences = there }, Late);

        var result = merged.Preferences;
        Assert.Equal((ThemeMode.System, 7, 10, 4), (result.Theme, result.TrashRetentionDays, result.VideoVolume, result.Audio.CrossfadeSeconds));
        Assert.Equal([new MergeConflict(MergeCategory.Settings, MergeConflictReason.SameTime, "VideoVolume")], report.Conflicts);
        Assert.Equal(2, Count(report, MergeCategory.Settings).Updated);
        Assert.Equal(Late, result.ChangedAt!["Theme"]);
    }

    [Fact]
    public void Deleted_goals_and_mix_links_stay_deleted()
    {
        var goal = new Goal { Id = Guid.NewGuid(), Period = GoalPeriod.Daily, Metric = GoalMetric.Plays, Target = 3, CreatedAt = Early, LastModifiedAt = Early };
        var kept = goal with { Id = Guid.NewGuid() };
        var done = new GoalCompletion(goal.Id, new DateOnly(2026, 12, 1), Early, GoalPeriod.Daily, GoalMetric.Plays, 3);
        var link = new GenreLink(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 0.5, Early);
        var excluded = new ExcludedGenre(Guid.NewGuid(), Early);
        var here = Empty with
        {
            Goals = GoalBook.Empty with { Deleted = [new DeletedGoal(goal.Id, Late)], CompletionsClearedAt = Late },
            Mix = MixSettings.Default with { Removed = [new RemovedMixItem(MixSettings.KeyOf(link), Late)] },
        };
        var there = Empty with
        {
            Goals = new GoalBook([goal, kept], [done], []),
            Mix = new MixSettings { Links = [link], Excluded = [excluded], DiscoveryPercent = 40, DiscoveryChangedAt = Early },
        };

        var (merged, report) = AccountMerge.Merge(here, there, Late);

        Assert.Equal([kept], merged.Goals.Goals);
        Assert.Empty(merged.Goals.Completions);
        Assert.Empty(merged.Mix.Links);
        Assert.Equal([excluded], merged.Mix.Excluded);
        Assert.Equal(40, merged.Mix.DiscoveryPercent);
        Assert.Equal((1, 1), (Count(report, MergeCategory.Goals).DeletionKept, Count(report, MergeCategory.Mix).DeletionKept));
    }

    [Fact]
    public void Newer_profile_wins_and_operations_are_joined()
    {
        var shared = new OperationRecord(Guid.NewGuid(), Early, "AddSong", true);
        var other = new OperationRecord(Guid.NewGuid(), Late, "EditSongs", true);
        var (merged, report) = AccountMerge.Merge(
            Empty with { Operations = new OperationBook([shared]) },
            Empty with { Profile = Empty.Profile with { Name = "Yeni ad", LastModifiedAt = Late }, Operations = new OperationBook([other, shared]) },
            Late);

        Assert.Equal("Yeni ad", merged.Profile.Name);
        Assert.Equal(1, Count(report, MergeCategory.Profile).Updated);
        Assert.Equal([other, shared], merged.Operations.Items);
    }

    private static MergeCount Count(MergeReport report, MergeCategory category) => report.Counts.Single(count => count.Category == category);
}
