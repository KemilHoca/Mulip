using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

public sealed class LibraryServiceTests : IAsyncLifetime
{
    private readonly MemoryLibraryRepository _repository = new();
    private readonly ManualClock _clock = new();
    private readonly LibraryService _library;

    public LibraryServiceTests() => _library = new LibraryService(_repository, _clock);

    public async ValueTask InitializeAsync() => await _library.LoadAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Added_song_is_listed_with_its_details()
    {
        var id = await _library.AddAsync("  Gece Yolu ", "Mavi Fener", "3:42");

        var song = LibraryQueries.FindSong(_library.Current, id)!;
        Assert.Equal("Gece Yolu", song.Song.Title);
        Assert.Equal("Mavi Fener", song.Artist.Name);
        Assert.Equal("3:42", song.Song.Duration.ToString());
        Assert.Equal(_clock.Now, song.Song.AddedAt);
        Assert.Equal(_library.Current, _repository.Stored.Data);
    }

    [Theory]
    [InlineData("", "3:00")]
    [InlineData("Ad", "-3:00")]
    [InlineData("Ad", "uzun")]
    public async Task Invalid_song_never_reaches_the_repository(string title, string duration)
    {
        var result = await _library.AddSongAsync(new SongDraft(title, "", duration));

        Assert.Equal(LibraryError.InvalidFields, result.Error);
        Assert.NotEmpty(result.FieldErrors);
        Assert.Empty(_library.Current.Songs);
        Assert.Equal(0, _repository.SaveCount);
    }

    [Fact]
    public async Task Update_changes_only_the_selected_one_of_two_same_named_songs()
    {
        var first = await _library.AddAsync("Gece Yolu", "Mavi Fener", "3:42");
        var second = await _library.AddAsync("Gece Yolu", "Sessiz Harita", "4:15");
        var untouched = LibraryQueries.FindSong(_library.Current, first);
        var added = _clock.Now;
        _clock.Now += TimeSpan.FromMinutes(5);

        var result = await _library.UpdateSongAsync(second, new SongDraft("Sabah Yolu", "Mavi Fener", "4:20"));

        Assert.True(result.Succeeded);
        Assert.Equal(untouched, LibraryQueries.FindSong(_library.Current, first));
        var updated = LibraryQueries.FindSong(_library.Current, second)!;
        Assert.Equal(("Sabah Yolu", "Mavi Fener", "4:20"),
            (updated.Song.Title, updated.Artist.Name, updated.Song.Duration.ToString()));
        Assert.Equal((added, _clock.Now), (updated.Song.AddedAt, updated.Song.LastModifiedAt));
    }

    [Fact]
    public async Task Delete_moves_only_the_selected_one_of_two_same_named_songs_to_trash()
    {
        var first = await _library.AddAsync("Gece Yolu", "Mavi Fener");
        var second = await _library.AddAsync("Gece Yolu", "Mavi Fener");

        Assert.True((await _library.MoveToTrashAsync(first)).Succeeded);

        Assert.Equal(second, Assert.Single(_library.Current.Songs).Id);
        Assert.Equal(first, Assert.Single(_library.Current.Trash).Song.Id);
        Assert.Empty(_library.Current.Tombstones);
    }

    [Fact]
    public async Task Missing_song_cannot_be_updated_or_deleted()
    {
        var unknown = Guid.NewGuid();

        Assert.Equal(LibraryError.NotFound, (await _library.UpdateSongAsync(unknown, new SongDraft("A", "", "1:00"))).Error);
        Assert.Equal(LibraryError.NotFound, (await _library.MoveToTrashAsync(unknown)).Error);
        Assert.Equal(LibraryError.NotFound, (await _library.RestoreAsync(unknown)).Error);
        Assert.Equal(LibraryError.NotFound, (await _library.DeletePermanentlyAsync(unknown)).Error);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("unknown artist")]
    public async Task Empty_artist_is_linked_to_the_protected_profile(string? artist)
    {
        var id = (await _library.AddSongAsync(new SongDraft("Adsız", artist, "1:00"))).Id!.Value;

        Assert.Equal(Artist.Unknown, _library.ArtistOf(id));
        Assert.Single(_library.Current.Artists);
    }

    [Fact]
    public async Task Same_artist_name_reuses_the_profile_and_ambiguity_is_never_guessed()
    {
        var first = await _library.AddAsync("Bir", "Kuzey");
        var second = await _library.AddAsync("İki", "kuzey ");
        Assert.Equal(_library.ArtistOf(first), _library.ArtistOf(second));

        var third = await _library.AddSongAsync(new SongDraft("Üç", "Kuzey", "1:00") { CreateNewArtist = true });
        var otherArtist = _library.ArtistOf(third.Id!.Value);
        Assert.NotEqual(_library.ArtistOf(first).Id, otherArtist.Id);

        var ambiguous = await _library.AddSongAsync(new SongDraft("Dört", "Kuzey", "1:00"));
        Assert.Equal([SongFieldError.ArtistChoiceRequired], ambiguous.FieldErrors);

        var chosen = await _library.AddSongAsync(new SongDraft("Dört", "Kuzey", "1:00") { ArtistId = otherArtist.Id });
        Assert.Equal(otherArtist.Id, _library.ArtistOf(chosen.Id!.Value).Id);
    }

    [Fact]
    public async Task Search_and_artist_filter_work_together_and_clearing_shows_everything()
    {
        await _library.AddAsync("Uzak Şarkı", "Kuzey");
        _clock.Now += TimeSpan.FromMinutes(1);
        var id = await _library.AddAsync("Şarkı", "Kuzey");
        _clock.Now += TimeSpan.FromMinutes(1);
        await _library.AddAsync("Şarkıcı", "Güney");
        _clock.Now += TimeSpan.FromMinutes(1);
        await _library.AddAsync("Gece", "Güney");
        var kuzey = _library.ArtistOf(id).Id;

        // Sıra: tam eşleşme, baştan eşleşme, içinde geçme.
        Assert.Equal(["Şarkı", "Şarkıcı", "Uzak Şarkı"], _library.Titles("sarki"));
        Assert.Equal(["Şarkı", "Uzak Şarkı"], _library.Titles("sarki", kuzey));
        Assert.Equal(["Şarkı", "Uzak Şarkı"], _library.Titles(artistId: kuzey));
        Assert.Empty(_library.Titles("yok"));
        Assert.Equal(["Gece", "Şarkıcı", "Şarkı", "Uzak Şarkı"], _library.Titles());
    }

    [Fact]
    public async Task Failed_save_leaves_the_library_unchanged()
    {
        await _library.AddAsync("Var olan");
        var before = _library.Current;

        _repository.SaveError = new IOException("disk dolu");
        Assert.Equal(LibraryError.SaveFailed, (await _library.AddSongAsync(new SongDraft("Yeni", "", "1:00"))).Error);
        _repository.SaveError = new LibraryChangedOutsideException();
        Assert.Equal(LibraryError.ChangedOutside, (await _library.AddSongAsync(new SongDraft("Yeni", "", "1:00"))).Error);

        Assert.Same(before, _library.Current);
    }

    [Fact]
    public async Task Restored_song_returns_with_its_artist()
    {
        var id = await _library.AddAsync("Gece", "Kuzey");
        var before = LibraryQueries.FindSong(_library.Current, id)!;
        await _library.MoveToTrashAsync(id);

        var result = await _library.RestoreAsync(id);

        Assert.False(result.ArtistWasMissing);
        Assert.Equal(before, LibraryQueries.FindSong(_library.Current, id));
        Assert.Empty(_library.Current.Trash);
    }

    [Fact]
    public async Task Restored_song_whose_artist_is_gone_is_linked_to_unknown_artist()
    {
        var id = await _library.AddAsync("Gece", "Kuzey");
        await _library.MoveToTrashAsync(id);
        _repository.Stored = _repository.Stored with { Data = _library.Current with { Artists = [Artist.Unknown] } };
        await _library.LoadAsync(TestContext.Current.CancellationToken);

        var result = await _library.RestoreAsync(id);

        Assert.True(result.ArtistWasMissing);
        Assert.Equal(Artist.Unknown, _library.ArtistOf(id));
    }

    [Fact]
    public async Task Permanent_delete_and_empty_trash_leave_tombstones()
    {
        var ids = new[] { await _library.AddAsync("A"), await _library.AddAsync("B"), await _library.AddAsync("C") };
        foreach (var id in ids)
        {
            await _library.MoveToTrashAsync(id);
        }

        await _library.DeletePermanentlyAsync(ids[1]);
        Assert.Equal([ids[0], ids[2]], _library.Current.Trash.Select(item => item.Song.Id));
        Assert.Equal([ids[1]], _library.Current.Tombstones.Where(mark => mark.EntityType == TombstoneEntity.Song).Select(tombstone => tombstone.EntityId));

        await _library.EmptyTrashAsync();
        Assert.Empty(_library.Current.Trash);
        Assert.Equal(ids.Order(), _library.Current.Tombstones.Where(mark => mark.EntityType == TombstoneEntity.Song).Select(tombstone => tombstone.EntityId).Order());
    }

    [Fact]
    public async Task Only_songs_older_than_thirty_days_are_purged_at_startup()
    {
        var old = await _library.AddAsync("Eski");
        var recent = await _library.AddAsync("Yeni");
        await _library.MoveToTrashAsync(old);
        _clock.Now += TimeSpan.FromHours(1);
        await _library.MoveToTrashAsync(recent);
        _clock.Now += TimeSpan.FromDays(30) - TimeSpan.FromHours(1);

        var report = await _library.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, report.ExpiredItems);
        var left = Assert.Single(_library.Current.Trash);
        Assert.Equal((recent, 1), (left.Song.Id, left.DaysLeft(30, _clock.Now)));
        Assert.Equal(old, Assert.Single(_library.Current.Tombstones, mark => mark.EntityType == TombstoneEntity.Song).EntityId);
        Assert.Equal(_library.Current, _repository.Stored.Data);
    }

    [Theory]
    [InlineData(LibraryLoadStatus.Corrupt, LibraryState.Corrupt)]
    [InlineData(LibraryLoadStatus.NewerVersion, LibraryState.NewerVersion)]
    [InlineData(LibraryLoadStatus.Unavailable, LibraryState.Unavailable)]
    public async Task Nothing_is_written_when_the_file_could_not_be_opened(LibraryLoadStatus status, LibraryState expected)
    {
        _repository.Stored = new(status, LibraryData.Empty);

        var report = await _library.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, report.State);
        Assert.Equal(LibraryError.NotReady, (await _library.AddSongAsync(new SongDraft("A", "", "1:00"))).Error);
        Assert.Equal(0, _repository.SaveCount);
        if (status != LibraryLoadStatus.Corrupt)
        {
            Assert.Equal(LibraryError.NotReady, (await _library.ReplaceAllAsync(LibraryData.Empty)).Error);
        }
    }

    [Fact]
    public async Task Previous_version_can_be_restored_after_corruption()
    {
        var id = await _library.AddAsync("Kurtarılan");
        _repository.Previous = _library.Current;
        _repository.Stored = new(LibraryLoadStatus.Corrupt, LibraryData.Empty);
        await _library.LoadAsync(TestContext.Current.CancellationToken);

        Assert.True((await _library.RestorePreviousVersionAsync()).Succeeded);

        Assert.Equal(LibraryState.Ready, _library.State);
        Assert.Equal(id, Assert.Single(_library.Current.Songs).Id);
        Assert.Equal(1, _repository.CorruptReplacements);
    }
}
