using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Aynı hesabın iki bilgisayarda ayrı ayrı değişen kütüphanelerinin birleştirilmesi.</summary>
public sealed class LibraryMergeTests
{
    private readonly ManualClock _clock = new();

    [Fact]
    public async Task Independent_additions_on_both_copies_are_kept()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Ortak", "Ayşe");
        var list = (await start.AddPlaylistAsync(new CollectionDraft("Liste"))).Id!.Value;
        using var copies = await SplitAsync(start);
        var (here, there) = copies;

        await here.AddToPlaylistAsync(list, [await here.AddAsync("Burada")]);
        Wait();
        await there.AddToPlaylistAsync(list, [await there.AddAsync("Orada")]);
        await there.SetFavoriteAsync(LibraryEntity.Song, [song], true);

        var (merged, report) = Merge(here, there);

        Assert.Equal(["Burada", "Orada", "Ortak"], merged.Songs.Select(item => item.Title).Order());
        Assert.Equal(2, merged.PlaylistTracks.Count);
        Assert.Equal(2, merged.PlaylistTracks.Select(track => track.Order).Distinct().Count());
        Assert.Equal(song, Assert.Single(merged.Favorites).TargetId);
        var songs = Count(report, MergeCategory.Songs);
        Assert.Equal((2, 3, 1, 0, 2), (songs.Before, songs.After, songs.Added, songs.Updated, songs.Unchanged));
        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Newer_whole_record_wins_and_replaced_cover_goes_to_trash()
    {
        using var start = await NewAsync();
        var first = await start.AddAsync("A");
        var second = await start.AddAsync("B");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;

        var cover = Guid.NewGuid();
        Wait();
        await EditAsync(here, first, song => song with { Title = "A-burada", ArtworkId = cover });
        await EditAsync(there, second, song => song with { Title = "B-orada" });
        Wait();
        await EditAsync(there, first, song => song with { Title = "A-orada" });
        await EditAsync(here, second, song => song with { Title = "B-burada" });

        var (merged, report) = Merge(here, there);

        Assert.Equal(["A-orada", "B-burada"], merged.Songs.Select(song => song.Title).Order());
        Assert.Equal((cover, first), (Assert.Single(merged.TrashedImages).ArtworkId, merged.TrashedImages[0].OwnerId));
        Assert.Empty(report.Conflicts);
        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Same_time_with_different_content_is_reported_and_current_stays()
    {
        using var start = await NewAsync();
        var id = await start.AddAsync("A");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await EditAsync(here, id, song => song with { Title = "burada" });
        await EditAsync(there, id, song => song with { Title = "orada" });

        var (merged, report) = Merge(here, there);

        Assert.Equal("burada", merged.Songs[0].Title);
        Assert.Equal([new MergeConflict(MergeCategory.Songs, MergeConflictReason.SameTime, "burada")], report.Conflicts);
        Assert.False(report.HasChanges);
    }

    [Fact]
    public async Task Equal_records_read_from_two_files_are_not_a_conflict()
    {
        using var start = await NewAsync();
        var id = await start.AddAsync("A");
        await EditAsync(start, id, song => song with { AdditionalMetadata = new Dictionary<string, string> { ["ISRC"] = "1" } });
        var copy = start.Current with
        {
            Songs = [.. start.Current.Songs.Select(song => song with { AdditionalMetadata = new Dictionary<string, string>(song.AdditionalMetadata) })],
        };

        var report = AccountMerge.Merge(Content(start.Current), Content(copy), _clock.Now).Report;

        Assert.False(report.HasChanges);
        Assert.Empty(report.Conflicts);
    }

    [Fact]
    public async Task Permanent_deletion_in_the_backup_deletes_here_and_is_named()
    {
        using var start = await NewAsync();
        var deleted = await start.AddAsync("Silinen", "Ayşe");
        var edited = await start.AddAsync("Sonradan değişen");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await there.MoveToTrashAsync(LibraryEntity.Song, [deleted, edited]);
        await there.EmptyTrashAsync();
        Wait();
        await EditAsync(here, edited, song => song with { Notes = "yeni" });

        var (merged, report) = Merge(here, there);

        Assert.Equal(edited, Assert.Single(merged.Songs).Id);
        Assert.Equal([new MergeName(MergeCategory.Songs, "Silinen")], report.Deleted);
        Assert.Equal(1, Count(report, MergeCategory.Songs).Deleted);
        Assert.Equal([new MergeConflict(MergeCategory.Songs, MergeConflictReason.ChangedAfterDeletion, "Sonradan değişen")], report.Conflicts);
        Assert.Contains(merged.Tombstones, item => item.EntityId == deleted);
        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Deleted_here_does_not_come_back_from_an_old_backup()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Silinen");
        var list = (await start.AddPlaylistAsync(new CollectionDraft("Liste"), [song])).Id!.Value;
        var kept = await start.AddAsync("Kalan");
        await start.AddToPlaylistAsync(list, [kept]);
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await here.RemoveFromPlaylistAsync(list, [kept]);
        await here.MoveToTrashAsync(song);
        await here.DeletePermanentlyAsync(song);

        var (merged, report) = Merge(here, there);

        Assert.Equal(kept, Assert.Single(merged.Songs).Id);
        Assert.Empty(merged.PlaylistTracks);
        Assert.Equal(1, Count(report, MergeCategory.Songs).DeletionKept);
        Assert.False(report.HasChanges);
    }

    [Fact]
    public async Task Absence_alone_is_not_a_deletion()
    {
        using var start = await NewAsync();
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        await here.AddAsync("Yalnız burada");

        var (merged, report) = Merge(here, there);

        Assert.Single(merged.Songs);
        Assert.False(report.HasChanges);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Trash_and_later_edit_follow_the_latest_action(bool isEditedLater)
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı", "Ayşe");
        var list = (await start.AddPlaylistAsync(new CollectionDraft("Liste"), [song])).Id!.Value;
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await there.MoveToTrashAsync(LibraryEntity.Song, [song]);
        await there.MoveToTrashAsync(LibraryEntity.Playlist, [list]);
        if (isEditedLater)
        {
            Wait();
            await EditAsync(here, song, item => item with { Notes = "burada değişti" });
            await here.UpdatePlaylistAsync(list, new CollectionDraft("Yeni ad"));
        }

        var (merged, report) = Merge(here, there);

        if (isEditedLater)
        {
            Assert.Single(merged.Songs);
            Assert.Single(merged.PlaylistTracks);
            Assert.Equal("Yeni ad", Assert.Single(merged.Playlists).Name);
            Assert.Empty(merged.AllTrash());
        }
        else
        {
            Assert.Empty(merged.Songs);
            Assert.Equal(song, Assert.Single(merged.Trash).Song.Id);
            Assert.Equal(list, Assert.Single(merged.TrashedPlaylists).Playlist.Id);
            Assert.Equal(
                [new MergeName(MergeCategory.Songs, "Şarkı"), new MergeName(MergeCategory.Playlists, "Liste")], report.MovedToTrash);
        }

        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Lyrics_written_here_survive_when_the_song_was_trashed_elsewhere()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        var text = Guid.NewGuid();
        var lyrics = new LyricsVersion { Id = Guid.NewGuid(), SongId = song, TextId = text, Order = 0, IsActive = true, LastModifiedAt = _clock.Now };
        await ReplaceAsync(here, here.Current with { Lyrics = [lyrics] });
        Wait();
        await there.MoveToTrashAsync(song);

        var merged = Merge(here, there).Data;

        Assert.Equal(text, Assert.Single(Assert.Single(merged.Trash).Lyrics).TextId);
        AssertIdempotent(merged, there.Current);

        // Ters yön: şarkı burada çöpte, sözler yedekte.
        var other = AccountMerge.Merge(Content(there.Current), Content(here.Current), _clock.Now).Content.Library;
        Assert.Equal(text, Assert.Single(Assert.Single(other.Trash).Lyrics).TextId);
    }

    [Fact]
    public async Task Song_kept_alive_gets_back_what_the_trashed_copy_held()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı", "Ayşe");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        var lyrics = new LyricsVersion { Id = Guid.NewGuid(), SongId = song, TextId = Guid.NewGuid(), Order = 0, LastModifiedAt = _clock.Now };
        await ReplaceAsync(there, there.Current with { Lyrics = [lyrics] });
        await there.SetFavoriteAsync(LibraryEntity.Song, [song], true);
        await there.MoveToTrashAsync(song);
        Wait();
        await EditAsync(here, song, item => item with { Notes = "burada" });

        var merged = Merge(here, there).Data;

        Assert.Equal("burada", Assert.Single(merged.Songs).Notes);
        Assert.Single(merged.Favorites);
        Assert.Equal(lyrics, Assert.Single(merged.Lyrics));
        Assert.Equal("Ayşe", LibraryIndex.Of(merged).PrimaryArtistOf(song).Name);
    }

    [Fact]
    public async Task Artist_edited_after_being_trashed_elsewhere_keeps_the_songs()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı", "Ayşe");
        var artist = start.ArtistOf(song).Id;
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await there.MoveToTrashAsync(LibraryEntity.Artist, [artist]);
        Wait();
        await here.UpdateArtistAsync(artist, new ArtistDraft("Ayşe Yılmaz"));

        var merged = Merge(here, there).Data;

        Assert.Equal("Ayşe Yılmaz", LibraryIndex.Of(merged).PrimaryArtistOf(song).Name);
        Assert.Empty(merged.TrashedArtists);
        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Incompatible_links_keep_the_newer_one_and_are_reported()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı");
        var list = (await start.AddPlaylistAsync(new CollectionDraft("Liste"))).Id!.Value;
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        Wait();
        await here.AddAlbumAsync(new CollectionDraft("Eski seçim"), [song]);
        await here.AddToPlaylistAsync(list, [song]);
        await here.SetFavoriteAsync(LibraryEntity.Song, [song], true);
        Wait();
        await there.AddAlbumAsync(new CollectionDraft("Yeni seçim"), [song]);
        await there.AddToPlaylistAsync(list, [song]);
        await there.SetFavoriteAsync(LibraryEntity.Song, [song], true);

        var (merged, report) = Merge(here, there);

        Assert.Equal("Yeni seçim", LibraryIndex.Of(merged).AlbumOf(song)!.Title);
        Assert.Single(merged.PlaylistTracks);
        Assert.Single(merged.Favorites);
        Assert.Equal(2, report.Conflicts.Count(conflict => conflict is { Category: MergeCategory.Links, Reason: MergeConflictReason.Duplicate }));
        AssertIdempotent(merged, there.Current);
    }

    [Fact]
    public async Task Fourth_canvas_goes_to_trash_and_one_stays_active()
    {
        using var start = await NewAsync();
        var song = await start.AddAsync("Şarkı");
        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        await ReplaceAsync(here, here.Current with { Canvases = [Canvas(0, true), Canvas(1, false)] });
        Wait();
        await ReplaceAsync(there, there.Current with { Canvases = [Canvas(0, true), Canvas(1, false)] });

        var merged = Merge(here, there).Data;

        Assert.Equal(3, merged.Canvases.Count);
        Assert.Single(merged.TrashedCanvases);
        Assert.Equal(there.Current.Canvases[0].Id, Assert.Single(merged.Canvases, canvas => canvas.IsActive).Id);
        AssertIdempotent(merged, there.Current);

        SongCanvas Canvas(int order, bool isActive) => new()
        {
            Id = Guid.NewGuid(),
            SongId = song,
            Order = order,
            IsActive = isActive,
            LastModifiedAt = _clock.Now,
            Info = new VideoInfo(10, 10, 30, false, TimeSpan.FromSeconds(5), 1),
        };
    }

    /// <summary>İki kopyada rastgele işlemler: sonuç hep tutarlıdır, aynı yedek ikinci kez hiçbir şeyi değiştirmez.</summary>
    [Theory]
    [MemberData(nameof(Seeds))]
    public async Task Random_changes_on_both_copies_stay_consistent(int seed)
    {
        var random = new Random(seed);
        using var start = await NewAsync();
        for (var i = 0; i < 12; i++)
        {
            await start.AddAsync($"Şarkı {i}", $"Sanatçı {i % 4}");
        }

        for (var i = 0; i < 3; i++)
        {
            await start.AddPlaylistAsync(new CollectionDraft($"Liste {i}"), [.. start.Current.Songs.Skip(i).Take(5).Select(song => song.Id)]);
            await start.AddAlbumAsync(new CollectionDraft($"Albüm {i}"), [.. start.Current.Songs.Skip(i * 3).Take(3).Select(song => song.Id)]);
        }

        using var copies = await SplitAsync(start);
        var (here, there) = copies;
        for (var step = 0; step < 120; step++)
        {
            _clock.Now += TimeSpan.FromMinutes(random.Next(2));
            await ChangeAsync(random.Next(2) == 0 ? here : there);
        }

        Wait();
        var merged = Merge(here, there).Data;
        _ = LibraryIndex.Of(merged);
        AssertIdempotent(merged, there.Current);

        async Task ChangeAsync(LibraryService library)
        {
            var songs = library.Current.Songs.Select(item => item.Id).ToList();
            var song = Pick(songs);
            var entity = (LibraryEntity)random.Next(4);
            var id = Pick(entity switch
            {
                LibraryEntity.Song => songs,
                LibraryEntity.Artist => [.. library.Current.Artists.Where(item => item.Id != Artist.Unknown.Id).Select(item => item.Id)],
                LibraryEntity.Album => [.. library.Current.Albums.Select(item => item.Id)],
                _ => [.. library.Current.Playlists.Select(item => item.Id)],
            });
            var trashed = Pick([.. library.Current.AllTrash().Select(item => item.Id)]);
            _ = random.Next(10) switch
            {
                0 => await library.AddSongAsync(new SongDraft($"Yeni {random.Next(100)}", $"Sanatçı {random.Next(6)}", "3:00")),
                1 => await library.MoveToTrashAsync(entity, [id]),
                2 => await library.RestoreAsync(trashed),
                3 => await library.DeletePermanentlyAsync(trashed),
                4 => await library.AddToPlaylistAsync(Pick([.. library.Current.Playlists.Select(item => item.Id)]), [song]),
                5 => await library.AddToAlbumAsync(Pick([.. library.Current.Albums.Select(item => item.Id)]), [song]),
                6 => await library.SetFavoriteAsync(entity, id == Guid.Empty ? [] : [id], random.Next(2) == 0),
                7 => await library.UndoAsync(),
                _ => await library.UpdateSongAsync(song, new SongDraft($"Değişen {random.Next(100)}", $"Sanatçı {random.Next(6)}", "2:00")),
            };
        }

        Guid Pick(List<Guid> ids) => ids.Count == 0 ? Guid.Empty : ids[random.Next(ids.Count)];
    }

    public static TheoryData<int> Seeds => [.. Enumerable.Range(1, 40)];

    private static MergeCount Count(MergeReport report, MergeCategory category) => report.Counts.Single(count => count.Category == category);

    private static AccountContent Content(LibraryData library) => new()
    {
        Library = library,
        Profile = new AccountProfile { Name = "Talha", CreatedAt = DateTimeOffset.UnixEpoch, LastModifiedAt = DateTimeOffset.UnixEpoch },
    };

    private void Wait() => _clock.Now += TimeSpan.FromHours(1);

    private (LibraryData Data, MergeReport Report) Merge(LibraryService here, LibraryService there)
    {
        var (content, report) = AccountMerge.Merge(Content(here.Current), Content(there.Current), _clock.Now);
        return (content.Library, report);
    }

    private void AssertIdempotent(LibraryData merged, LibraryData backup)
    {
        var (again, report) = AccountMerge.Merge(Content(merged), Content(backup), _clock.Now.AddDays(1));
        Assert.False(report.HasChanges, string.Join(", ", report.Counts.Where(count => count.Added + count.Updated + count.Deleted + count.MovedToTrash > 0)));
        Assert.True(ContentComparer.AreSame(merged.Tombstones, again.Library.Tombstones));
    }

    private async Task<LibraryService> NewAsync(LibraryData? data = null)
    {
        var library = new LibraryService(
            new MemoryLibraryRepository { Stored = new(LibraryLoadStatus.Loaded, data ?? LibraryData.Empty) }, _clock);
        await library.LoadAsync(TestContext.Current.CancellationToken);
        return library;
    }

    private async Task<Copies> SplitAsync(LibraryService start) => new(await NewAsync(start.Current), await NewAsync(start.Current));

    private Task EditAsync(LibraryService library, Guid id, Func<Song, Song> change) => ReplaceAsync(library, library.Current with
    {
        Songs = [.. library.Current.Songs.Select(song => song.Id == id ? change(song) with { LastModifiedAt = _clock.Now } : song)],
    });

    private static async Task ReplaceAsync(LibraryService library, LibraryData data) => Assert.True((await library.ReplaceAllAsync(data)).Succeeded);

    private sealed record Copies(LibraryService Here, LibraryService There) : IDisposable
    {
        public void Dispose()
        {
            Here.Dispose();
            There.Dispose();
        }
    }
}
