using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Playback;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Kuyruk, tekrar, karıştırma, uyku zamanlayıcısı ve durum kaydı; sahte saat ve sessiz motorla.</summary>
public sealed class PlaybackTests
{
    private readonly FakePlaybackEngine _engine = new();
    private readonly ManualClock _clock = new();
    private readonly TestWorkspace _workspace = new();
    private readonly LibraryService _library;
    private readonly PreferencesService _preferences;
    private readonly List<PlaybackProblem> _problems = [];
    private Guid[] _songs = [];
    private ListeningHistory _history = null!;
    private PlaybackService _player = null!;

    public PlaybackTests()
    {
        _library = new LibraryService(_workspace.Repository, _clock);
        _preferences = new PreferencesService(_workspace, TimeProvider.System);
    }

    private string Current => _player.CurrentSong?.Song.Title ?? "";

    private string[] QueueTitles =>
        [.. _player.Queue.Items.Select(item => LibraryQueries.FindSong(_library.Current, item.SongId)!.Song.Title)];

    [Fact]
    public async Task Clicking_a_song_replaces_the_queue_with_the_visible_order()
    {
        await StartAsync();

        _player.PlayFrom([_songs[2], _songs[1], _songs[0]], _songs[1]);

        Assert.Equal(["C", "B", "A"], QueueTitles);
        Assert.Equal("B", Current);
        Assert.Equal(PlaybackStatus.Loading, _player.Status);
        _player.Tick();
        Assert.Equal(PlaybackStatus.Playing, _player.Status);
    }

    [Fact]
    public void Reshuffle_keeps_the_playing_song_those_before_it_and_manual_ones()
    {
        var queue = Enumerable.Range(0, 20).Aggregate(PlaybackQueue.Empty, (current, _) => current.Append(Guid.NewGuid()));
        queue = queue.SetShuffle(true, new Random(1));
        queue = queue.MoveTo(queue.Items[3].Id);
        queue = queue with { Items = [.. queue.Items.Select((item, index) => item with { IsManual = index == 10 })] };

        var again = queue.Reshuffle(new Random(2));

        Assert.Equal(queue.Items.Take(4), again.Items.Take(4));
        Assert.Equal(queue.Items[10], again.Items[10]);
        Assert.NotEqual(queue.Items.Skip(4), again.Items.Skip(4));
        Assert.Equal(queue.Items.Select(item => item.Id).Order(), again.Items.Select(item => item.Id).Order());
        Assert.Equal(queue.CurrentId, again.CurrentId);

        // Karıştırma kapalıyken bir şey değişmez.
        var off = queue.SetShuffle(false, new Random(1));
        Assert.Same(off, off.Reshuffle(new Random(3)));
    }

    [Fact]
    public async Task Queue_remembers_where_it_came_from()
    {
        await StartAsync();
        var source = new QueueSource(QueueSourceKind.Playlist, Guid.NewGuid());

        _player.PlayFrom(_songs, _songs[0], source);
        _player.PlayNext(_songs[2]);
        Assert.Equal(source, _player.Queue.Source);
        Assert.False(_player.Queue.Current()!.IsAdded);
        _player.Next();
        Assert.True(_player.Queue.Current()!.IsAdded);

        // Kuyruk boşalınca eski kaynak yeni eklenene kalmaz.
        _player.ClearQueue();
        _player.RemoveFromQueue(_player.Queue.CurrentId!.Value);
        _player.Enqueue(_songs[1]);
        Assert.Null(_player.Queue.Source);
    }

    [Fact]
    public async Task Songs_without_a_file_are_skipped_and_explained()
    {
        await StartAsync();
        var bare = await _library.AddAsync("Dosyasız");

        _player.PlayFrom([_songs[0], bare, _songs[1]], bare);
        Assert.Equal([PlaybackProblem.NoFile], _problems);
        Assert.Equal(PlaybackStatus.Stopped, _player.Status);
        Assert.False(_player.Enqueue(bare));

        _player.PlayFrom([_songs[0], bare, _songs[1]], _songs[0]);
        Assert.Equal(["A", "B"], QueueTitles);
    }

    [Fact]
    public async Task Tracks_follow_each_other_and_the_queue_rewinds_at_the_end()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[1]);

        Advance(minutes: 3);
        Assert.Equal(("C", PlaybackStatus.Playing), (Current, _player.Status));
        Assert.Equal(1, _engine.PlayCount);

        Advance(minutes: 3);
        Assert.Equal(("A", PlaybackStatus.Paused), (Current, _player.Status));
        Assert.Equal(TimeSpan.Zero, _player.Position);
    }

    [Fact]
    public async Task Repeat_one_only_applies_to_automatic_advance()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        _player.CycleRepeat();
        _player.CycleRepeat();
        Assert.Equal(RepeatMode.One, _player.Queue.Repeat);

        Advance(minutes: 3);
        Assert.Equal("A", Current);
        _player.Next();
        Assert.Equal("B", Current);

        _player.CycleRepeat();
        _player.CycleRepeat();
        Assert.Equal(RepeatMode.All, _player.Queue.Repeat);
        _player.Next();
        _player.Next();
        Assert.Equal("A", Current);
        _player.Previous();
        Assert.Equal("C", Current);
    }

    [Fact]
    public async Task Changing_the_queue_after_the_next_track_was_prepared_is_respected()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 2.9);
        Assert.NotNull(_engine.Prepared);

        _player.PlayNext(_songs[2]);
        Assert.Equal(["A", "C", "B", "C"], QueueTitles);
        Advance(minutes: 0.2);

        Assert.Equal("C", Current);
        Assert.Equal(_player.Queue.Items[1].Id, _player.Queue.CurrentId);
    }

    [Fact]
    public async Task Previous_restarts_the_song_after_three_seconds()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[1]);
        Advance(minutes: 0.1);

        _player.Previous();
        Assert.Equal(("B", TimeSpan.Zero), (Current, _player.Position));
        _player.Previous();
        Assert.Equal("A", Current);
    }

    [Fact]
    public async Task Queue_edits_do_not_interrupt_the_current_song()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 1);

        _player.Enqueue(_songs[0]);
        _player.MoveInQueue(_player.Queue.Items[0].Id, 2);
        _player.RemoveFromQueue(_player.Queue.Items[0].Id);
        _player.CycleShuffle();
        _player.CycleShuffle();
        Assert.Equal(["C", "A", "A"], QueueTitles);
        _player.ClearQueue();

        Assert.Equal(["A"], QueueTitles);
        Assert.Equal((1, TimeSpan.FromMinutes(1)), (_engine.PlayCount, _player.Position));
        Assert.Equal(PlaybackStatus.Playing, _player.Status);
    }

    [Fact]
    public async Task Shuffle_keeps_the_current_song_and_can_be_undone()
    {
        await StartAsync(songCount: 20);
        _player.PlayFrom(_songs, _songs[7]);
        var original = QueueTitles;

        _player.CycleShuffle();
        Assert.Equal("H", QueueTitles[0]);
        Assert.NotEqual(original, QueueTitles);
        Assert.Equal(original.Order(), QueueTitles.Order());

        // Karışıkken eklenen şarkı, sıra geri açılınca da çalan şarkının arkasında kalır.
        _player.PlayNext(_songs[0]);
        _player.CycleShuffle();
        Assert.Equal([.. original[..8], "A", .. original[8..]], QueueTitles);
        Assert.Equal("H", Current);

        _player.CycleShuffle();
        _player.PlayFrom(_songs, _songs[3]);
        Assert.Equal("D", QueueTitles[0]);
        Assert.True(_player.Queue.IsShuffled);
    }

    [Fact]
    public async Task Removing_or_trashing_the_playing_song_continues_with_the_next()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);

        _player.RemoveFromQueue(_player.Queue.CurrentId!.Value);
        Assert.Equal("B", Current);
        await _library.MoveToTrashAsync(_songs[1]);
        Assert.Equal(("C", true), (Current, _player.IsActive));
        await _library.MoveToTrashAsync(_songs[2]);
        Assert.Equal(PlaybackStatus.Stopped, _player.Status);
        Assert.Null(_engine.Current);
    }

    [Fact]
    public async Task Broken_files_are_skipped_but_never_loop_forever()
    {
        await StartAsync();
        _player.CycleRepeat();
        _player.PlayFrom(_songs, _songs[0]);

        _engine.Fail();
        _player.Tick();
        Assert.Equal(("B", true), (Current, _player.IsActive));
        _engine.Fail();
        _player.Tick();
        _engine.Fail();
        _player.Tick();

        Assert.False(_player.IsActive);
        Assert.Equal(3, _problems.Count(problem => problem == PlaybackProblem.FileFailed));
    }

    [Fact]
    public async Task Losing_the_device_pauses_and_resume_continues()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 1);

        _engine.LoseDevice();
        _player.Tick();
        Assert.Equal(PlaybackStatus.Paused, _player.Status);
        Assert.Equal([PlaybackProblem.DeviceLost], _problems);

        _player.Resume();
        Assert.False(_engine.IsPaused);
        Assert.Equal(TimeSpan.FromMinutes(1), _player.Position);
    }

    [Fact]
    public async Task Waking_the_computer_does_not_resume_playback()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 1);

        _clock.Now += TimeSpan.FromHours(8);
        _player.Tick();

        Assert.Equal(PlaybackStatus.Paused, _player.Status);
        Assert.Equal(TimeSpan.FromMinutes(1), _player.Position);
    }

    [Fact]
    public async Task State_is_restored_without_playing()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[1]);
        _player.SetVolume(35);
        Advance(minutes: 1.5);
        await _player.DisposeAsync();
        Assert.Null(_engine.Current);

        await OpenPlayerAsync();
        Assert.Equal(("B", PlaybackStatus.Paused, 35), (Current, _player.Status, _player.Volume));
        Assert.Equal(TimeSpan.FromMinutes(1.5), _player.Position);
        Assert.Equal(["A", "B", "C"], QueueTitles);
        Assert.Null(_engine.Current);

        _player.Resume();
        Assert.Equal(TimeSpan.FromMinutes(1.5), _engine.Snapshot.Position);
    }

    [Fact]
    public async Task Position_is_saved_regularly_while_playing()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 1);

        Assert.Equal(60, _workspace.State.PositionSeconds, 1);
    }

    [Fact]
    public async Task Sleep_timer_fades_then_pauses_and_resume_is_audible()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        _player.SetSleepTimer(new SleepTimer(_clock.Now.AddMinutes(1)));

        Advance(minutes: 55 / 60.0);
        Assert.Equal(0.5, _engine.Fade, 0.01);
        Advance(minutes: 0.1);
        Assert.Equal(PlaybackStatus.Paused, _player.Status);
        Assert.Null(_player.SleepTimer);
        Assert.Equal(0, _engine.Fade, 0.03);

        _player.Resume();
        Assert.Equal(1, _engine.Fade);
    }

    [Fact]
    public async Task Sleep_at_end_of_track_stops_before_the_next_song()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Advance(minutes: 2.9);
        _player.SetSleepTimer(SleepTimer.AtEndOfTrack);
        Assert.Null(_engine.Prepared);

        Advance(minutes: 0.2);

        Assert.Equal(("B", PlaybackStatus.Paused), (Current, _player.Status));
        Assert.Equal(TimeSpan.Zero, _player.Position);
        Assert.Null(_player.SleepTimer);
    }

    [Fact]
    public async Task Expired_timer_does_not_stop_music_started_later()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        _player.SetSleepTimer(new SleepTimer(_clock.Now.AddMinutes(1)));
        _player.Pause();
        Advance(minutes: 2);

        _player.Resume();
        Advance(minutes: 0.5);

        Assert.True(_player.IsActive);
    }

    [Fact]
    public async Task Loudness_uses_track_or_album_gain_without_clipping()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[0]);
        Assert.Equal(1, _engine.Current!.Gain);
        await _preferences.UpdateAsync(current => current with { Audio = current.Audio with { Normalization = NormalizationMode.Track } });
        Assert.Equal(Math.Pow(10, -6 / 20.0), _engine.Current!.Gain, 0.0001);

        // İkinci şarkı +12 dB ister, ama en yüksek örneği 0,5 olduğu için yalnız iki katına çıkabilir.
        _player.Next();
        Assert.Equal(2, _engine.Current.Gain, 0.0001);

        Advance(minutes: 1);
        await _preferences.UpdateAsync(current => current with
        {
            Audio = current.Audio with { Normalization = NormalizationMode.Album },
        });
        Assert.Equal(Math.Pow(10, -3 / 20.0), _engine.Current.Gain, 0.0001);
        Assert.Equal(TimeSpan.FromMinutes(1), _player.Position);

        await _preferences.UpdateAsync(current => current with
        {
            Audio = current.Audio with { Normalization = NormalizationMode.Off },
        });
        Assert.Equal(1, _engine.Current.Gain);
    }

    [Fact]
    public async Task Damaged_state_file_starts_with_an_empty_queue()
    {
        using var directory = new TemporaryDirectory();
        var file = Path.Combine(directory.Path, "playback.json");
        var store = new JsonPlaybackStateStore(file);
        Assert.Equal(PlaybackState.Default, await store.LoadAsync(TestContext.Current.CancellationToken));

        var queue = PlaybackQueue.Empty.Append(Guid.NewGuid()).Append(Guid.NewGuid());
        await store.SaveAsync(new PlaybackState { Queue = queue, Volume = 12 }, TestContext.Current.CancellationToken);
        var loaded = await store.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(queue.Items, loaded.Queue.Items);
        Assert.Equal(12, loaded.Volume);

        var text = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        foreach (var damaged in (string[])
            [
                "{", "", "null", "{\"schemaVersion\":2}", "{\"queue\":null}",
                text.Replace($"{queue.OriginalOrder[0]}", $"{Guid.NewGuid()}", StringComparison.Ordinal)[..^20],
                "{\"queue\":{\"items\":[null],\"originalOrder\":[]}}",
                $"{{\"queue\":{{\"items\":[],\"originalOrder\":[\"{Guid.NewGuid()}\"]}}}}",
            ])
        {
            await File.WriteAllTextAsync(file, damaged, TestContext.Current.CancellationToken);
            Assert.Equal(PlaybackState.Default, await store.LoadAsync(TestContext.Current.CancellationToken));
        }
    }

    /// <summary>Zamanı küçük adımlarla ilerletir ve her adımda uygulama gibi <c>Tick</c> çağırır.</summary>
    [Fact]
    public async Task Every_listen_is_recorded_with_the_time_really_heard()
    {
        await StartAsync();
        var start = _clock.Now;
        _player.PlayFrom(_songs, _songs[0]);

        // 1 dakika dinle, 10 dakika duraklat, ileri sar, sonuna kadar dinle: 1 dk + 1 dk.
        Advance(minutes: 1);
        _player.Pause();
        Advance(minutes: 10);
        _player.Resume();
        _player.Seek(TimeSpan.FromMinutes(2));
        Advance(minutes: 1.5);
        var first = Assert.Single(_history.Events);
        Assert.Equal(("A", 120.0, ListeningEnd.Finished, true), (first.Song.Title, Math.Round(first.Listened.TotalSeconds, 1), first.End, first.IsCounted()));
        Assert.Equal((start, start.AddMinutes(12)), (first.StartedAt, first.EndedAt));

        // Sıradakine elle geçmek atlamadır; 30 saniyeden azı sayılmaz ama geçmişte durur.
        _player.Seek(TimeSpan.Zero);
        _player.Next();
        Assert.Equal((ListeningEnd.Skipped, 30.0), (_history.Events[1].End, Math.Round(_history.Events[1].Listened.TotalSeconds, 1)));
        Advance(minutes: 0.2);
        _player.PlayFrom(_songs, _songs[0]);
        Assert.Equal(("C", false), (_history.Events[2].Song.Title, _history.Events[2].IsCounted()));

        // Hiç duyulmadan geçilen şarkı geçmişe girmez.
        _player.Next();
        Assert.Equal(3, _history.Events.Count);
    }

    [Fact]
    public async Task Repeat_creates_separate_listens_and_crossfade_is_not_counted_twice()
    {
        await StartAsync();
        _player.CycleRepeat();
        _player.CycleRepeat();
        _player.PlayFrom([_songs[0]], _songs[0]);
        Advance(minutes: 9.1);
        Assert.Equal([180, 180, 180], _history.Events.Select(item => (int)Math.Round(item.Listened.TotalSeconds)));
        Assert.Equal(3, _history.Events.Select(item => item.Id).Distinct().Count());

        // Ses dengeleme değişince motor yeniden başlar; dinleme bölünmez.
        Advance(minutes: 0.9);
        await _preferences.UpdateAsync(current => current with { Audio = current.Audio with { Normalization = NormalizationMode.Track } });
        Advance(minutes: 0.5);
        await _player.DisposeAsync();
        Assert.Equal((90, ListeningEnd.Stopped), ((int)Math.Round(_history.Events[^1].Listened.TotalSeconds), _history.Events[^1].End));
        Assert.Null(_workspace.State.Listening);
    }

    [Fact]
    public async Task Listening_survives_a_crash_and_is_not_added_twice()
    {
        await StartAsync();
        _player.PlayFrom(_songs, _songs[1]);
        Advance(minutes: 1.2);

        // Çökme: oynatıcı kapatılmadan yeniden açılır. Son saklanan süre (en çok 30 saniye eski) yazılır.
        var saved = _workspace.State;
        Assert.NotNull(saved.Listening);
        await OpenPlayerAsync();
        var listened = Assert.Single(_history.Events);
        Assert.Equal(("B", ListeningEnd.Interrupted), (listened.Song.Title, listened.End));
        Assert.InRange(listened.Listened.TotalSeconds, 42, 72);

        _workspace.Restore(saved);
        await OpenPlayerAsync();
        Assert.Single(_history.Events);
    }

    private void Advance(double minutes)
    {
        for (var remaining = TimeSpan.FromMinutes(minutes); remaining > TimeSpan.Zero;)
        {
            var step = TimeSpan.FromTicks(Math.Min(remaining.Ticks, TimeSpan.TicksPerSecond / 4));
            _clock.Now += step;
            _engine.Advance(step);
            _player.Tick();
            remaining -= step;
        }
    }

    private async Task StartAsync(int songCount = 3)
    {
        await _library.LoadAsync(TestContext.Current.CancellationToken);
        for (var index = 0; index < songCount; index++)
        {
            await _library.AddAsync($"{(char)('A' + index)}");
        }

        var data = _library.Current;
        _songs = [.. data.Songs.OrderBy(song => song.Title).Select(song => song.Id)];
        var album = new Album { Id = Guid.NewGuid(), Title = "Albüm", AlbumGain = -3, AlbumPeak = 1, LastModifiedAt = _clock.Now };
        var info = new AudioInfo { Codec = "FLAC", SampleRate = 44100, Channels = 2, SizeBytes = 1 };
        _workspace.Repository.Stored = new(LibraryLoadStatus.Loaded, data with
        {
            Media = [.. _songs.Select((song, index) => new MediaAsset
            {
                Id = Guid.NewGuid(), SongId = song, Source = info, Archive = info, Sha256 = "", IsBitExact = true,
                TrackGain = index == 1 ? 12 : -6, TrackPeak = index == 1 ? 0.5 : 1, LastModifiedAt = _clock.Now,
            })],
            Albums = [album],
            AlbumTracks = [new AlbumTrack
            {
                Id = Guid.NewGuid(), AlbumId = album.Id, SongId = _songs[1], DiscNumber = 1, TrackNumber = 1, LastModifiedAt = _clock.Now,
            }],
        });
        await _library.LoadAsync(TestContext.Current.CancellationToken);
        await OpenPlayerAsync();
    }

    private async Task OpenPlayerAsync()
    {
        _history = new ListeningHistory(_workspace.Documents);
        await _history.LoadAsync(TestContext.Current.CancellationToken);
        _player = new PlaybackService(_workspace, _library, _engine, _preferences, _clock, new Random(5), _history);
        _player.ProblemOccurred += (_, problem) => _problems.Add(problem);
        await _player.LoadAsync(TestContext.Current.CancellationToken);
    }

    private sealed class TestWorkspace : IWorkspace, IMediaStore, IPlaybackStateStore, IPreferencesStore
    {
        public MemoryLibraryRepository Repository { get; } = new();

        public PlaybackState State { get; private set; } = new();

        public bool IsDemo => true;

        public ILibraryRepository Library => Repository;

        public IPreferencesStore Preferences => this;

        public IMediaStore Media => this;

        public IFileStore Artwork => throw new NotSupportedException();

        public IFileStore Lyrics => throw new NotSupportedException();

        public IVideoStore Videos => throw new NotSupportedException();

        public IPlaybackStateStore PlaybackState => this;

        public IDocumentStore Documents { get; } = new MemoryDocuments();

        public IWorkspaceInspector Inspector => throw new NotSupportedException();

        public IIntegrityStore IntegrityHistory => throw new NotSupportedException();

        public IImportSessionStore Sessions => throw new NotSupportedException();

        public long AvailableBytes => 0;

        public IMediaWork CreateWork(string extension) => throw new NotSupportedException();

        public void Commit(IMediaWork work, Guid id, string extension) => throw new NotSupportedException();

        public MediaInput? Find(Guid id) => throw new NotSupportedException();

        public Stream OpenAudio(Guid id) => throw new NotSupportedException();

        public bool Delete(Guid id) => true;

        public IReadOnlyList<Guid> List() => [];

        public void ClearWorkFiles()
        {
        }

        Task<PlaybackState> IPlaybackStateStore.LoadAsync(CancellationToken cancellationToken) => Task.FromResult(State);

        public void Restore(PlaybackState state) => State = state;

        Task IPlaybackStateStore.SaveAsync(PlaybackState state, CancellationToken cancellationToken)
        {
            State = state;
            return Task.CompletedTask;
        }

        Task<PreferencesLoadResult> IPreferencesStore.LoadAsync(CancellationToken cancellationToken) =>
            Task.FromResult(new PreferencesLoadResult(AppPreferences.Default, PreferencesLoadStatus.NotFound));

        Task IPreferencesStore.SaveAsync(AppPreferences preferences, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
