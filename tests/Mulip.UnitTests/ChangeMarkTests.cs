using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Birleştirmenin dayandığı izler: ayar zamanları, silme izleri ve işlem geçmişi.</summary>
public sealed class ChangeMarkTests
{
    private readonly ManualClock _clock = new();
    private readonly MemoryDocuments _documents = new();

    [Fact]
    public async Task Each_setting_gets_its_own_change_time()
    {
        var service = new PreferencesService(new Store(), _clock);
        await service.LoadAsync(TestContext.Current.CancellationToken);
        var first = _clock.Now;
        await service.UpdateAsync(current => current with { Theme = ThemeMode.Light });

        _clock.Now += TimeSpan.FromHours(1);
        await service.UpdateAsync(current => current with { Audio = current.Audio with { CrossfadeSeconds = 5 } });

        Assert.Equal(
            new Dictionary<string, DateTimeOffset> { ["Theme"] = first, ["Audio.CrossfadeSeconds"] = _clock.Now },
            service.Current.ChangedAt);
    }

    [Fact]
    public void Every_setting_can_be_read_and_replaced()
    {
        var changed = AppPreferences.Default with
        {
            Theme = ThemeMode.Light,
            Audio = new AudioSettings { CrossfadeSeconds = 3 },
            RecentSearches = ["a"],
        };
        var result = SettingFields.All.Aggregate(AppPreferences.Default, (current, field) => field.With(current, field.Get(changed)));

        Assert.True(ContentComparer.AreSame(changed, result));
        Assert.Equal(0, AppPreferences.Default.Audio.CrossfadeSeconds);
        Assert.Contains(SettingFields.All, field => field.Key == "Home.Sections");
        Assert.DoesNotContain(SettingFields.All, field => field.Key.StartsWith("ChangedAt", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Removed_goals_and_mix_items_leave_a_mark()
    {
        var history = new ListeningHistory(_documents);
        var goals = new GoalService(_documents, history, _clock, () => DayOfWeek.Monday);
        await goals.LoadAsync(TestContext.Current.CancellationToken);
        await goals.AddAsync(GoalPeriod.Daily, GoalMetric.Plays, 3);
        var goal = goals.Goals[0].Id;
        await goals.RemoveAsync(goal);
        Assert.Equal([new DeletedGoal(goal, _clock.Now)], ((GoalBook)_documents.All[DocumentNames.Goals]).Deleted);

        using var library = new LibraryService(new MemoryLibraryRepository(), _clock);
        var mix = new MixService(_documents, history, library, _clock, new Random(1));
        await mix.LoadAsync(TestContext.Current.CancellationToken);
        var (pop, rock) = (GenreCatalog.All[10].Id, GenreCatalog.All[11].Id);
        await mix.SetLinkAsync(pop, rock, 0.5);
        await mix.SetDiscoveryAsync(30);
        var key = MixSettings.KeyOf(mix.Settings.Links[0]);
        await mix.ResetLinkAsync(rock, pop);
        Assert.Equal([new RemovedMixItem(key, _clock.Now)], mix.Settings.Removed);
        Assert.Equal(_clock.Now, mix.Settings.DiscoveryChangedAt);

        await mix.SetLinkAsync(rock, pop, 0.7);
        Assert.Empty(mix.Settings.Removed);
    }

    [Fact]
    public async Task Restored_playlist_is_newer_than_its_deletion()
    {
        using var library = new LibraryService(new MemoryLibraryRepository(), _clock);
        await library.LoadAsync(TestContext.Current.CancellationToken);
        var id = (await library.AddPlaylistAsync(new CollectionDraft("Liste"))).Id!.Value;
        _clock.Now += TimeSpan.FromDays(1);
        await library.MoveToTrashAsync(LibraryEntity.Playlist, [id]);
        _clock.Now += TimeSpan.FromDays(1);
        await library.RestoreAsync(id);

        Assert.Equal(_clock.Now, library.Current.Playlists[0].LastModifiedAt);
    }

    [Fact]
    public async Task Operations_are_logged_with_name_result_and_limits()
    {
        var log = new OperationLog(_documents, _clock);
        var repository = new MemoryLibraryRepository();
        using var library = new LibraryService(repository, _clock, operations: log);
        await library.LoadAsync(TestContext.Current.CancellationToken);

        await library.AddSongAsync(new SongDraft("Gece", "", "3:00"));
        _clock.Now += TimeSpan.FromMinutes(1);
        await library.UndoAsync();
        _clock.Now += TimeSpan.FromMinutes(1);
        repository.SaveError = new IOException();
        await library.RedoAsync();
        await library.AddSongAsync(new SongDraft("", "", "3:00"));

        Assert.Equal(
            [("Redo", false, null, "AddSong"), ("Undo", true, null, "AddSong"), ("AddSong", true, "Gece", null)],
            log.Items.Select(item => (item.Kind, item.Succeeded, item.Name, item.Step)));

        for (var i = 0; i < 25; i++)
        {
            await log.AddAsync(OperationKinds.Import, true, i);
        }

        Assert.Equal(OperationLog.Limit, log.Items.Count);
        var reopened = new OperationLog(_documents, _clock);
        await reopened.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(log.Items, reopened.Items);

        _clock.Now += TimeSpan.FromDays(31);
        Assert.Empty(reopened.Items);
    }

    [Fact]
    public async Task Unwritable_or_damaged_log_never_blocks_an_operation()
    {
        _documents.FailsToSave = true;
        var log = new OperationLog(_documents, _clock);
        using var library = new LibraryService(new MemoryLibraryRepository(), _clock, operations: log);
        await library.LoadAsync(TestContext.Current.CancellationToken);
        Assert.True((await library.AddSongAsync(new SongDraft("Gece", "", "3:00"))).Succeeded);
        Assert.Single(log.Items);

        _documents.FailsToSave = false;
        _documents.Damaged.Add(DocumentNames.Operations);
        var other = new OperationLog(_documents, _clock);
        await other.AddAsync(OperationKinds.Undo, true);
        Assert.Equal([DocumentNames.Operations], _documents.Preserved);
        Assert.Single(other.Items);
    }

    private sealed class Store : IPreferencesStore
    {
        public Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new PreferencesLoadResult(AppPreferences.Default, PreferencesLoadStatus.NotFound));

        public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
