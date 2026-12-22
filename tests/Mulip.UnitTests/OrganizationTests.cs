using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Sanatçı, albüm, liste, favori, toplu düzenleme, Çöp Kutusu ve geri al kuralları.</summary>
public sealed class OrganizationTests
{
    private readonly MemoryLibraryRepository _repository = new();
    private readonly ManualClock _clock = new();
    private readonly MemoryArtwork _artwork = new();
    private readonly LibraryService _library;
    private int _retention = TrashRules.DefaultRetentionDays;

    public OrganizationTests() =>
        _library = new LibraryService(_repository, _clock, media: null, _artwork, () => _retention);

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    [Fact]
    public async Task Album_numbers_stay_gapless_per_disc()
    {
        var songs = await SongsAsync("A", "B", "C", "D", "E");
        var album = await AlbumAsync("Albüm", songs[..3]);
        await _library.ArrangeAlbumAsync(album, [(songs[2], 1), (songs[0], 1), (songs[1], 2)]);
        Assert.Equal("C1.1 A1.2 B2.1", Tracks(album));

        // Yeni şarkılar son diskin sonuna, seçildikleri sırayla eklenir.
        await _library.AddToAlbumAsync(album, [songs[4], songs[3], songs[0]]);
        Assert.Equal("C1.1 A1.2 B2.1 E2.2 D2.3", Tracks(album));

        await _library.RemoveFromAlbumAsync([songs[1]]);
        Assert.Equal("C1.1 A1.2 E2.1 D2.2", Tracks(album));
        await _library.MoveToTrashAsync(songs[2]);
        Assert.Equal("A1.1 E2.1 D2.2", Tracks(album));
        await _library.RestoreAsync(songs[2]);
        Assert.Equal("C1.1 A1.2 E2.1 D2.2", Tracks(album));
    }

    [Fact]
    public async Task Song_belongs_to_one_album_and_one_playlist_entry()
    {
        var songs = await SongsAsync("A", "B");
        var first = await AlbumAsync("Bir", songs);
        var second = await AlbumAsync("İki", [songs[0]]);
        Assert.Equal(("B1.1", "A1.1"), (Tracks(first), Tracks(second)));

        var playlist = await PlaylistAsync("Liste", songs);
        var result = await _library.AddToPlaylistAsync(playlist, songs);
        Assert.Equal((0, 2), (result.Count, result.Skipped));
        Assert.Equal(["A", "B"], PlaylistTitles(playlist));
        await _library.ArrangePlaylistAsync(playlist, [songs[1], songs[0]]);
        Assert.Equal(["B", "A"], PlaylistTitles(playlist));
    }

    [Fact]
    public async Task Album_details_are_derived_from_its_songs()
    {
        var songs = await SongsAsync("A", "B", "C");
        var album = await AlbumAsync("Albüm", songs);
        await EditAsync([songs[0]], new() { PrimaryArtist = new(null, "Ada"), ReleaseDate = new(Date("2001")), Genres = [new(null, "jazz")] });
        await EditAsync([songs[1]], new()
        {
            PrimaryArtist = new(null, "Deniz"), Guests = [new(ArtistId("Ada"), "Ada")], ReleaseDate = new(Date("2003-05")),
            Genres = [new(null, "Caz"), new(null, "Uzay Müziği")],
        });

        Assert.Equal(["Ada", "Deniz", Artist.Unknown.Name], Index.ArtistsOfAlbum(album).Select(artist => artist.Name));
        Assert.Equal(["Caz", "Uzay Müziği"], Index.GenresOfAlbum(album).Select(genre => genre.Name));
        Assert.Equal("2003-05", Index.ReleaseDateOfAlbum(album).ToString());
        Assert.Equal("2001", Index.FirstReleaseOfArtist(ArtistId("Ada")).ToString());
        Assert.Equal(2, Index.SongsOfArtist(ArtistId("Ada")).Count());
        Assert.Single(Index.SongsOfArtist(ArtistId("Ada"), ArtistRole.Guest));

        await _library.RemoveFromAlbumAsync([songs[1]]);
        Assert.Equal("2001", Index.ReleaseDateOfAlbum(album).ToString());
        Assert.Null(Index.ReleaseDateOfAlbum(await AlbumAsync("Boş", [])));
    }

    [Fact]
    public async Task Bulk_edit_changes_only_the_given_fields_in_one_save()
    {
        var songs = await SongsAsync("A", "B", "C");
        await EditAsync([songs[0]], new() { Description = "kalsın", Notes = "not" });
        var saves = _repository.SaveCount;

        await EditAsync(songs[..2], new()
        {
            PrimaryArtist = new(null, "Ada"), Guests = [new(null, "Konuk"), new(null, "Diğer")],
            Album = new(new ProfileRef(null, "Yeni Albüm")), Notes = "ortak", IsFavorite = true,
        });

        Assert.Equal(saves + 1, _repository.SaveCount);
        Assert.Equal(["kalsın", "", ""], Songs(songs).Select(song => song.Description));
        Assert.Equal(["ortak", "ortak", ""], Songs(songs).Select(song => song.Notes));
        Assert.Equal(["Konuk", "Diğer"], Index.GuestsOf(songs[1]).Select(artist => artist.Name));
        Assert.Single(_library.Current.Artists, artist => artist.Name == "Ada");
        Assert.Equal("A1.1 B1.2", Tracks(Assert.Single(_library.Current.Albums).Id));
        Assert.NotNull(Index.FavoriteOf(LibraryEntity.Song, songs[0]));
        Assert.Equal(Artist.Unknown, Index.PrimaryArtistOf(songs[2]));

        // Konuk, birincil yapılınca ayrıca konuk kalmaz; toplu işlem tek adımda geri alınır.
        await EditAsync([songs[0]], new() { PrimaryArtist = new(ArtistId("Konuk"), "") });
        Assert.Equal(["Diğer"], Index.GuestsOf(songs[0]).Select(artist => artist.Name));
        await _library.UndoAsync();
        await _library.UndoAsync();
        Assert.All(songs, song => Assert.Equal(Artist.Unknown, Index.PrimaryArtistOf(song)));
        Assert.Empty(_library.Current.Albums);
    }

    [Fact]
    public async Task Deleting_an_artist_keeps_songs_and_restoring_respects_later_choices()
    {
        var songs = await SongsAsync("A", "B", "C");
        await EditAsync(songs, new() { PrimaryArtist = new(null, "Ada") });
        await EditAsync([songs[2]], new() { PrimaryArtist = new(null, "Deniz"), Guests = [new(ArtistId("Ada"), "")] });
        var ada = ArtistId("Ada");
        await _library.SetFavoriteAsync(LibraryEntity.Artist, [ada], true);
        await _library.AddArtistImageAsync(ada, _artwork.Add(), asMain: true);

        await _library.MoveToTrashAsync(LibraryEntity.Artist, [ada]);
        Assert.Equal(Artist.Unknown, Index.PrimaryArtistOf(songs[0]));
        Assert.Empty(Index.GuestsOf(songs[2]));
        Assert.Empty(_library.Current.Favorites);
        Assert.Equal(LibraryError.Protected, (await _library.MoveToTrashAsync(LibraryEntity.Artist, [Artist.Unknown.Id])).Error);

        // Bu arada B'ye başka sanatçı seçildi; geri yükleme bunu ezmez.
        await EditAsync([songs[1]], new() { PrimaryArtist = new(ArtistId("Deniz"), "") });
        await _library.RestoreAsync(ada);
        Assert.Equal(["Ada", "Deniz", "Deniz"], songs.Select(song => Index.PrimaryArtistOf(song).Name));
        Assert.Equal(["Ada"], Index.GuestsOf(songs[2]).Select(artist => artist.Name));
        Assert.NotNull(Index.FavoriteOf(LibraryEntity.Artist, ada));
        Assert.NotNull(Index.PhotoOf(Index.Artists[ada]));
    }

    [Fact]
    public async Task Restoring_an_album_links_only_songs_that_are_still_single()
    {
        var songs = await SongsAsync("A", "B", "C");
        var album = await AlbumAsync("Eski", songs);
        await _library.SetFavoriteAsync(LibraryEntity.Album, [album], true);
        await _library.MoveToTrashAsync(LibraryEntity.Album, [album]);
        Assert.Equal(3, _library.Current.Songs.Count);
        var other = await AlbumAsync("Yeni", [songs[1]]);

        var result = await _library.RestoreAsync(album);

        Assert.Equal(1, result.Skipped);
        Assert.Equal(("A1.1 C1.2", "B1.1"), (Tracks(album), Tracks(other)));
        Assert.NotNull(Index.FavoriteOf(LibraryEntity.Album, album));
    }

    [Fact]
    public async Task Restored_song_returns_to_its_lists_and_reports_missing_places()
    {
        var songs = await SongsAsync("A", "B");
        var kept = await PlaylistAsync("Kalan", songs);
        var removed = await PlaylistAsync("Giden", songs);
        var album = await AlbumAsync("Albüm", songs);
        await _library.SetFavoriteAsync(LibraryEntity.Song, [songs[0]], true);
        await _library.MoveToTrashAsync(songs[0]);
        Assert.Equal(["B"], PlaylistTitles(kept));
        await _library.MoveToTrashAsync(LibraryEntity.Playlist, [removed]);
        await _library.MoveToTrashAsync(LibraryEntity.Album, [album]);

        var result = await _library.RestoreAsync(songs[0]);

        Assert.Equal(2, result.Skipped);
        Assert.Equal(["A", "B"], PlaylistTitles(kept));
        Assert.Null(Index.AlbumOf(songs[0]));
        Assert.NotNull(Index.FavoriteOf(LibraryEntity.Song, songs[0]));

        // Hepsi birlikte geri yüklenince önce profiller döner.
        await _library.MoveToTrashAsync(songs[0]);
        result = await _library.RestoreAsync([songs[0], album, removed]);
        Assert.Equal(3, result.Count);
        Assert.Equal("B1.1", Tracks(album));
        Assert.Contains("B", PlaylistTitles(removed));
    }

    [Fact]
    public async Task Artist_profile_is_validated_reset_and_protected()
    {
        Assert.Equal(LibraryError.NotReady, (await _library.AddArtistAsync(new("Ada"))).Error);
        await _library.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal(LibraryError.NameRequired, (await _library.AddArtistAsync(new("  "))).Error);
        Assert.Equal(LibraryError.InvalidDate, (await _library.AddArtistAsync(new("Ada") { BornOrFormedOn = "dün" })).Error);
        Assert.Equal(LibraryError.Protected, (await _library.UpdateArtistAsync(Artist.Unknown.Id, new("X"))).Error);

        var id = (await _library.AddArtistAsync(new(" Ada ")
        {
            BornOrFormedOn = "1990-02", CountryCode = "TR", Biography = "Satır 1\n\nSatır 2", Genres = [new(null, "Rock"), new(null, "Özel Tür")],
        })).Id!.Value;
        var (first, second) = (_artwork.Add(), _artwork.Add());
        await _library.AddArtistImageAsync(id, first, asMain: true);
        await _library.AddArtistImageAsync(id, second, asMain: false);
        Assert.Equal(first, Index.PhotoOf(Index.Artists[id]));
        await _library.SetArtistPhotoAsync(id, Index.ImagesOfArtist(id).Last().Id);
        Assert.Equal((second, 0), (Index.PhotoOf(Index.Artists[id]), _library.Current.TrashedImages.Count));

        // Yeni ana fotoğraf eskisinin yerine geçer ve eskisi Çöp Kutusu'na gider.
        await _library.AddArtistImageAsync(id, _artwork.Add(), asMain: true);
        Assert.Equal(second, Assert.Single(_library.Current.TrashedImages).ArtworkId);

        await _library.ResetArtistAsync(id);
        var artist = Index.Artists[id];
        Assert.Equal(("Ada", "", null, null), (artist.Name, artist.Biography, artist.CountryCode, artist.BornOrFormedOn?.ToString()));
        Assert.Empty(Index.GenresOfArtist(id));
        Assert.Equal(3, _library.Current.TrashedImages.Count);

        await _library.RestoreAsync(_library.Current.TrashedImages.Select(image => image.Id).ToList());
        Assert.Equal(3, Index.ImagesOfArtist(id).Count());
        Assert.Equal(3, _artwork.Files.Count);
    }

    [Fact]
    public async Task Replaced_cover_goes_to_trash_and_swaps_back()
    {
        await _library.LoadAsync(TestContext.Current.CancellationToken);
        var (old, current) = (_artwork.Add(), _artwork.Add());
        var album = (await _library.AddAlbumAsync(new("Albüm") { Artwork = new(old) })).Id!.Value;
        await _library.UpdateAlbumAsync(album, new("Albüm") { Description = "x" });
        Assert.Equal(old, Index.Albums[album].ArtworkId);
        await _library.UpdateAlbumAsync(album, new("Albüm") { Artwork = new(current) });

        await _library.RestoreAsync(Assert.Single(_library.Current.TrashedImages).Id);

        Assert.Equal(old, Index.Albums[album].ArtworkId);
        Assert.Equal(current, Assert.Single(_library.Current.TrashedImages).ArtworkId);
        await _library.EmptyTrashAsync();
        Assert.Equal([old], _artwork.Files);
    }

    [Fact]
    public async Task Undo_and_redo_cover_every_kind_of_change()
    {
        var songs = await SongsAsync("A", "B", "C");
        var album = await AlbumAsync("Albüm", songs);
        var playlist = await PlaylistAsync("Liste", songs);
        var artist = (await _library.AddArtistAsync(new("Ada"))).Id!.Value;
        Func<Task<LibraryResult>>[] changes =
        [
            () => _library.UpdateSongAsync(songs[0], new("A2", "Yeni Sanatçı", "4:00")),
            () => EditAsync(songs, new() { Genres = [new(null, "Pop")], IsFavorite = true }),
            () => _library.ArrangeAlbumAsync(album, [(songs[2], 1), (songs[1], 1), (songs[0], 2)]),
            () => _library.ArrangePlaylistAsync(playlist, [songs[2], songs[0], songs[1]]),
            () => _library.ArrangeAsync(LibraryEntity.Song, [songs[1], songs[2], songs[0]]),
            () => _library.ArrangeFavoritesAsync(LibraryEntity.Song, [songs[2], songs[1], songs[0]]),
            () => _library.UpdateArtistAsync(artist, new("Ada Lovelace") { Biography = "…" }),
            () => _library.AddArtistImageAsync(artist, _artwork.Add(), asMain: true),
            () => _library.SaveGenreAsync(null, "Özel", "Custom"),
            () => _library.MoveToTrashAsync(LibraryEntity.Song, [songs[0], songs[1]]),
            () => _library.MoveToTrashAsync(LibraryEntity.Album, [album]),
            () => _library.MoveToTrashAsync(LibraryEntity.Playlist, [playlist]),
            () => _library.MoveToTrashAsync(LibraryEntity.Artist, [artist]),
            () => _library.RestoreAsync([songs[1], album]),
        ];
        var states = new List<string> { Describe() };
        foreach (var change in changes)
        {
            Assert.True((await change()).Succeeded);
            states.Add(Describe());
        }

        for (var step = changes.Length - 1; step >= 0; step--)
        {
            Assert.Equal(LibraryError.None, (await _library.UndoAsync()).Error);
            Assert.Equal(states[step], Describe());
        }

        for (var step = 1; step <= changes.Length; step++)
        {
            Assert.Equal(LibraryError.None, (await _library.RedoAsync()).Error);
            Assert.Equal(states[step], Describe());
        }

        Assert.Null(_library.NextRedo);
        Assert.True(_library.Current.IsConsistent());
        Assert.Single(_artwork.Files);
    }

    [Fact]
    public async Task Undo_keeps_unrelated_changes_and_ends_at_permanent_deletion()
    {
        var songs = await SongsAsync("A", "B");
        await _library.MoveToTrashAsync(songs[0]);

        // Geri alınamayan bir değişiklik (arka plandaki ölçüm) araya girse de korunur.
        var album = await AlbumAsync("Albüm", [songs[1]]);
        await _library.SetAlbumGainAsync(album, new Loudness(-4, 1));
        await _library.UndoAsync();
        await _library.UndoAsync();
        Assert.Equal(2, _library.Current.Songs.Count);
        Assert.Equal(LibraryOperation.MoveToTrash, _library.NextRedo);
        await _library.UpdateSongAsync(songs[1], new("B2", "", "3:00"));
        Assert.Null(_library.NextRedo);

        await _library.MoveToTrashAsync(songs[0]);
        await _library.DeletePermanentlyAsync(songs[0]);
        Assert.Null(_library.NextUndo);
        Assert.Equal(LibraryError.NotFound, (await _library.UndoAsync()).Error);
    }

    /// <summary>Geçmiş ve Smart Mix işlemleri kütüphane işlemleriyle aynı sırada geri alınır; kaydedilemeyen adım yerinde kalır (23.12.2026).</summary>
    [Fact]
    public async Task Outside_steps_share_the_order_with_library_steps()
    {
        var song = Assert.Single(await SongsAsync("A"));
        await _library.UpdateSongAsync(song, new("B", "", "3:00"));
        var (state, saves) = ("silindi", true);
        Task<bool> Set(string value)
        {
            state = saves ? value : state;
            return Task.FromResult(saves);
        }

        await _library.AddOutsideStepAsync(LibraryOperation.DeleteHistory, 3, () => Set("duruyor"), () => Set("silindi"));
        await _library.UpdateSongAsync(song, new("C", "", "3:00"));

        await _library.UndoAsync();
        Assert.Equal((LibraryOperation.DeleteHistory, "silindi"), (_library.NextUndo, state));
        saves = false;
        Assert.Equal(LibraryError.SaveFailed, (await _library.UndoAsync()).Error);
        Assert.Equal(LibraryOperation.DeleteHistory, _library.NextUndo);
        saves = true;
        Assert.Equal(3, (await _library.UndoAsync()).Count);
        Assert.Equal(("duruyor", "B"), (state, Assert.Single(_library.Titles())));
        await _library.UndoAsync();
        Assert.Equal("A", Assert.Single(_library.Titles()));

        await _library.RedoAsync();
        await _library.RedoAsync();
        Assert.Equal(("silindi", "B"), (state, Assert.Single(_library.Titles())));
        await _library.RedoAsync();
        Assert.Equal("C", Assert.Single(_library.Titles()));
    }

    [Fact]
    public async Task Undo_is_limited_to_twenty_steps()
    {
        var song = Assert.Single(await SongsAsync("0"));
        for (var index = 1; index <= 25; index++)
        {
            await _library.UpdateSongAsync(song, new($"{index}", "", "3:00"));
        }

        var count = 0;
        while ((await _library.UndoAsync()).Succeeded)
        {
            count++;
        }

        Assert.Equal(20, count);
        Assert.Equal(["5"], _library.Titles());
    }

    [Fact]
    public async Task Permanent_deletion_leaves_marks_for_records_and_links()
    {
        var songs = await SongsAsync("A", "B");
        var playlist = await PlaylistAsync("Liste", songs);
        Assert.Empty(_library.Current.Tombstones);

        await _library.RemoveFromPlaylistAsync(playlist, [songs[0]]);
        Assert.Equal(TombstoneEntity.PlaylistTrack, Assert.Single(_library.Current.Tombstones).EntityType);
        await _library.UndoAsync();
        Assert.Empty(_library.Current.Tombstones);

        await _library.MoveToTrashAsync(songs[0]);
        await _library.MoveToTrashAsync(LibraryEntity.Playlist, [playlist]);
        Assert.Empty(_library.Current.Tombstones);
        await _library.EmptyTrashAsync();
        var marks = _library.Current.Tombstones.Select(mark => mark.EntityType).ToHashSet();
        Assert.Superset(new HashSet<TombstoneEntity> { TombstoneEntity.Song, TombstoneEntity.Playlist, TombstoneEntity.SongArtist, TombstoneEntity.PlaylistTrack }, marks);
    }

    [Theory]
    [InlineData(7, 6, 1)]
    [InlineData(7, 8, 0)]
    [InlineData(30, 8, 1)]
    [InlineData(0, 5000, 1)]
    public async Task Retention_setting_applies_to_every_kind(int days, int elapsed, int left)
    {
        _retention = days;
        var album = await AlbumAsync("Albüm", []);
        await _library.MoveToTrashAsync(LibraryEntity.Album, [album]);
        _clock.Now = _clock.Now.AddDays(elapsed);

        var report = await _library.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal((left, 1 - left), (_library.Current.TrashedAlbums.Count, report.ExpiredItems));
    }

    [Fact]
    public async Task Imported_genres_join_the_built_in_list()
    {
        var songs = await SongsAsync("A");
        var genre = new Genre { Id = Guid.NewGuid(), Name = "hip-hop", LastModifiedAt = _clock.Now };
        var link = new SongGenre { Id = Guid.NewGuid(), SongId = songs[0], GenreId = genre.Id, LastModifiedAt = _clock.Now };
        _repository.Stored = new(LibraryLoadStatus.Loaded, _library.Current with { Genres = [genre], SongGenres = [link] });

        await _library.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(GenreCatalog.All.Count, _library.Current.Genres.Count);
        Assert.Equal("Hip Hop", Assert.Single(Index.GenresOfSong(songs[0])).Name);
        Assert.Equal(48, GenreCatalog.All.Select(item => item.Id).Distinct().Count());
        Assert.Equal(LibraryError.GenreExists, (await _library.SaveGenreAsync(null, "JAZZ", null)).Error);
        Assert.Equal(LibraryError.Protected, (await _library.DeleteGenreAsync(GenreCatalog.All[0].Id)).Error);
    }

    /// <summary>Müzik dosyalarındaki yaygın başka adlar yerleşik türü bulur; kullanıcının kendi türü ve elle yazdığı ad değişmez.</summary>
    [Theory]
    [InlineData("Hip-Hop/Rap", "Hip Hop")]
    [InlineData("alternative rock", "Alternatif")]
    [InlineData("Enstrumental", "Enstrümantal")]
    [InlineData("Soundtracks", "Film Müziği")]
    [InlineData("Drum & Bass", "Drum and Bass")]
    [InlineData("RnB", "R&B")]
    [InlineData("jazz", "Caz")]
    [InlineData("TÜRKÜ", "Türk Halk Müziği")]
    [InlineData("Indie Pop", null)]
    public void Genre_names_in_files_match_the_built_in_list(string name, string? expected)
    {
        Assert.Equal(expected, LibraryQueries.MatchGenre(GenreCatalog.All, name)?.Name);
        var own = new Genre { Id = Guid.NewGuid(), Name = name, LastModifiedAt = _clock.Now };
        if (LibraryQueries.FindGenre(GenreCatalog.All, name) is null)
        {
            Assert.Same(own, LibraryQueries.MatchGenre([.. GenreCatalog.All, own], name));
        }
    }

    [Fact]
    public void Every_other_genre_name_points_to_one_built_in_genre() => Assert.All(
        GenreCatalog.Synonyms, pair => Assert.Equal(pair.Name, LibraryQueries.MatchGenre(GenreCatalog.All, pair.OtherName)?.Name));

    [Fact]
    public async Task Filters_combine_and_sorting_is_stable()
    {
        var songs = await SongsAsync("Çınar", "Arı", "Balık", "Dal");
        await EditAsync(songs[..2], new() { PrimaryArtist = new(null, "Ada"), Genres = [new(null, "Rock")], IsFavorite = true });
        await AlbumAsync("Albüm", [songs[1], songs[0]]);
        await _library.UpdateSongAsync(songs[2], new("Balık", "", "7:00"));
        var rock = GenreCatalog.All.Single(genre => genre.Name == "Rock").Id;

        Assert.Equal(["Arı"], Find(new SongQuery("ar") { GenreId = rock, OnlyFavorites = true, Membership = AlbumMembership.InAlbum }).Take(1));
        Assert.Equal(["Balık"], Find(new() { Duration = DurationRange.Long }));
        Assert.Equal(["Dal", "Balık"], Find(new() { Membership = AlbumMembership.Single }));
        Assert.Empty(Find(new() { AddedAfter = _clock.Now.AddDays(1) }));
        Assert.Equal(["Arı", "Balık", "Çınar", "Dal"], Find(new(), SongSort.Title).Order(StringComparer.Ordinal).Order(StringComparer.CurrentCulture));
        Assert.Equal(["Arı", "Çınar", "Dal", "Balık"], Find(new(), SongSort.Album));
        Assert.Equal("Balık", Find(new(), SongSort.Duration, reversed: true)[0]);

        await _library.ArrangeAsync(LibraryEntity.Song, [songs[3], songs[0], songs[1], songs[2]]);
        await _library.AddAsync("Yeni");
        Assert.Equal(["Yeni", "Dal", "Çınar", "Arı", "Balık"], Find(new(), SongSort.Custom));
        await _library.ArrangeAsync(LibraryEntity.Song, []);
        Assert.Equal(Find(new()), Find(new(), SongSort.Custom));

        string[] Find(SongQuery query, SongSort sort = SongSort.Added, bool reversed = false) =>
            [.. LibraryQueries.FindSongs(_library.Current, query, sort, reversed).Select(song => song.Song.Title)];
    }

    [Fact]
    public async Task Failed_save_changes_nothing_and_cannot_be_undone()
    {
        var songs = await SongsAsync("A");
        var before = _library.Current;
        var undo = _library.NextUndo;
        _repository.SaveError = new IOException("disk");

        Assert.Equal(LibraryError.SaveFailed, (await _library.MoveToTrashAsync(songs[0])).Error);
        Assert.Equal(LibraryError.SaveFailed, (await _library.UndoAsync()).Error);

        Assert.Same(before, _library.Current);
        Assert.Equal(undo, _library.NextUndo);
    }

    private static PartialDate Date(string text) => PartialDate.TryParse(text, out var date) ? date : throw new FormatException(text);

    /// <summary>Zaman damgaları dışında kütüphanenin görünen bütün durumu.</summary>
    private string Describe()
    {
        var library = _library.Current;
        var index = Index;
        return string.Join('\n',
            string.Join(' ', library.Songs.OrderBy(song => song.Id).Select(song =>
                $"{song.Title}/{song.Duration}/{index.PrimaryArtistOf(song.Id).Name}/{string.Join(',', index.GenresOfSong(song.Id).Select(genre => genre.Name))}"
                + $"/{index.Tracks.GetValueOrDefault(song.Id)?.DiscNumber}.{index.Tracks.GetValueOrDefault(song.Id)?.TrackNumber}"
                + $"/{index.FavoriteOf(LibraryEntity.Song, song.Id)?.Order}/{index.OrderOf(LibraryEntity.Song, song.Id)}")),
            string.Join(' ', library.Playlists.Select(playlist => $"{playlist.Name}:{string.Join(',', PlaylistTitles(playlist.Id))}")),
            string.Join(' ', library.Artists.OrderBy(artist => artist.Id).Select(artist => $"{artist.Name}/{artist.Biography}/{index.PhotoOf(artist)}")),
            string.Join(' ', library.Albums.Select(album => album.Title)),
            $"{library.Genres.Count} {string.Join(' ', library.AllTrash().Select(item => item.Id).Order())}");
    }

    private async Task<Guid[]> SongsAsync(params string[] titles)
    {
        if (_library.State == LibraryState.NotLoaded)
        {
            await _library.LoadAsync(TestContext.Current.CancellationToken);
        }

        var ids = new List<Guid>();
        foreach (var title in titles)
        {
            _clock.Now = _clock.Now.AddSeconds(1);
            ids.Add(await _library.AddAsync(title));
        }

        return [.. ids];
    }

    private async Task<Guid> AlbumAsync(string name, IReadOnlyList<Guid> songs)
    {
        if (_library.State == LibraryState.NotLoaded)
        {
            await _library.LoadAsync(TestContext.Current.CancellationToken);
        }

        return (await _library.AddAlbumAsync(new(name), songs)).Id!.Value;
    }

    private async Task<Guid> PlaylistAsync(string name, IReadOnlyList<Guid> songs) =>
        (await _library.AddPlaylistAsync(new(name), songs)).Id!.Value;

    private async Task<LibraryResult> EditAsync(IReadOnlyList<Guid> songs, SongChanges changes)
    {
        var result = await _library.EditSongsAsync(songs, changes);
        Assert.True(result.Succeeded);
        return result;
    }

    private Guid ArtistId(string name) => _library.Current.Artists.Single(artist => artist.Name == name).Id;

    private IEnumerable<Song> Songs(IEnumerable<Guid> ids) => ids.Select(id => Index.Songs[id]);

    private string Tracks(Guid albumId) => string.Join(' ', Index.TracksOfAlbum(albumId)
        .Select(track => $"{Index.Songs[track.SongId].Title}{track.DiscNumber}.{track.TrackNumber}"));

    private string[] PlaylistTitles(Guid playlistId) =>
        [.. Index.TracksOfPlaylist(playlistId).Select(track => Index.Songs[track.SongId].Title)];

    private sealed class MemoryArtwork : IFileStore
    {
        public HashSet<Guid> Files { get; } = [];

        public Guid Add()
        {
            var id = Guid.NewGuid();
            Files.Add(id);
            return id;
        }

        public void Save(Guid id, byte[] jpeg) => Files.Add(id);

        public Stream Open(Guid id) => throw new NotSupportedException();

        public bool Delete(Guid id) => Files.Remove(id);

        public IReadOnlyList<Guid> List() => [.. Files];

        public string? PublicPathOf(Guid id) => null;
    }
}
