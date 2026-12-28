using System.Security.Cryptography;
using System.Text.Json.Nodes;
using ATL;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Core.Library;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>İçe aktarma oturumu: gerçek dosyalar, gerçek FFmpeg, demo'nun gerçek klasör düzeni.</summary>
public sealed class ImportSessionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new() { Now = DateTimeOffset.UtcNow };
    private readonly MulipDataPaths _paths;
    private readonly string _music;

    public ImportSessionTests()
    {
        MediaFixture.RequireFfmpeg();
        _paths = new MulipDataPaths(Path.Combine(_root, "MulipData"));
        _music = Path.Combine(_root, "Müziğim ğüşiöç");
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => TestFolder.Delete(_root);

    [Fact]
    public async Task Folder_is_imported_in_order_with_artists_album_genre_and_artwork()
    {
        CreateAlbum("Gece", 3);
        var before = Fingerprint(_music);
        using var app = await OpenAsync();

        await app.ImportAsync(_music);

        Assert.Equal(ImportState.Finished, app.Import.State);
        Assert.Equal(["Parça 1", "Parça 2", "Parça 3"], app.Library.Titles());
        var library = app.Library.Current;
        var album = Assert.Single(library.Albums);
        Assert.Equal(("Gece", true), (album.Title, album.AlbumGain is not null));
        Assert.Equal([1, 2, 3], library.AlbumTracks.OrderBy(track => track.TrackNumber).Select(track => track.TrackNumber));
        Assert.Equal(["Pop", "Rock"], LibraryIndex.Of(library).GenresOfAlbum(album.Id).Select(genre => genre.Name).Order());
        Assert.Equal(["Ana Sanatçı", "Konuk", "Unknown Artist"], library.Artists.Select(artist => artist.Name).Order());
        Assert.Equal(3, library.SongArtists.Count(relation => relation.Role == ArtistRole.Guest));
        Assert.All(library.Media, media =>
        {
            var file = _paths.DemoMusicDirectory + Path.DirectorySeparatorChar + $"{media.Id:D}{ArchiveFormat.ExtensionOf(media.Archive)}";
            Assert.Equal(media.Sha256, Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(file))));
            Assert.NotNull(media.TrackGain);
        });
        Assert.All(library.Songs, song => Assert.True(File.Exists(Path.Combine(_paths.DemoArtworkDirectory, $"{song.ArtworkId:D}.jpg"))));
        Assert.Equal("2020", library.Songs[0].ReleaseDate.ToString());

        Assert.Equal(before, Fingerprint(_music));
        Assert.Empty(await app.Demo.InspectAllAsync(Token));
        Assert.Empty(Directory.GetFiles(Path.Combine(_paths.DemoImportDirectory, "work")));

        // Yeniden açılınca bütün bilgiler yerindedir.
        await app.Import.CloseAsync();
        using var reopened = await OpenAsync();
        Assert.Equal(library.Media.Select(media => media.Sha256), reopened.Library.Current.Media.Select(media => media.Sha256));
        Assert.Equal(ImportState.Idle, reopened.Import.State);
    }

    [Fact]
    public async Task Untagged_file_becomes_an_independent_single_with_default_values()
    {
        MediaFixture.CreateAudio(_music, "İsimsiz Kayıt.mp3", "libmp3lame");
        using var app = await OpenAsync();

        await app.ImportAsync(_music);

        var library = app.Library.Current;
        var song = Assert.Single(library.Songs);
        Assert.Equal(("İsimsiz Kayıt", null, null), (song.Title, song.ReleaseDate, song.ArtworkId));
        Assert.Equal(Artist.Unknown, app.Library.ArtistOf(song.Id));
        Assert.Empty(library.Albums);
        Assert.Equal("mp3", library.Media[0].Source.Codec);
    }

    [Fact]
    public async Task Embedded_lyrics_become_the_first_version()
    {
        MediaFixture.Tag(MediaFixture.CreateAudio(_music, "1.mp3", "libmp3lame", 1), track =>
            track.Lyrics = [new ATL.LyricsInfo { UnsynchronizedLyrics = "Çığlık\nGece" }]);
        MediaFixture.Tag(MediaFixture.CreateAudio(_music, "2.flac", "flac", 1), track =>
            track.Lyrics = [new ATL.LyricsInfo { UnsynchronizedLyrics = "[00:00.10]Bir\n[00:00.50]İki" }]);
        MediaFixture.CreateAudio(_music, "3.mp3", "libmp3lame", 1);
        using var app = await OpenAsync();
        await app.ImportAsync(_music);

        var library = app.Library.Current;
        Assert.Equal([false, true], library.Lyrics.Select(lyrics => lyrics.IsSynced).Order());
        var texts = library.Lyrics.Select(lyrics => LyricsService.Read(app.Demo.Lyrics, lyrics.TextId)!.ToPlainText()).Order(StringComparer.Ordinal);
        Assert.Equal(["Bir\nİki", "Çığlık\nGece"], texts);
        Assert.Empty(await app.Demo.InspectAllAsync(Token));

        // Oturum geri alınınca söz dosyası da kalmaz.
        await app.Library.RemoveImportedAsync([.. library.Songs.Select(song => song.Id)], []);
        Assert.Empty(app.Demo.Lyrics.List());
    }

    [Fact]
    public async Task Chosen_artist_and_album_are_used_even_when_names_repeat()
    {
        MediaFixture.CreateAudio(_music, "1.flac", "flac", 0.5);
        using var app = await OpenAsync();
        var now = DateTimeOffset.UtcNow;
        Artist[] artists = [new() { Id = Guid.NewGuid(), Name = "Mabel", LastModifiedAt = now }, new() { Id = Guid.NewGuid(), Name = "Mabel", LastModifiedAt = now }];
        Album[] albums = [new() { Id = Guid.NewGuid(), Title = "Best", LastModifiedAt = now }, new() { Id = Guid.NewGuid(), Title = "Best", LastModifiedAt = now }];
        await app.Demo.Library.SaveAsync(app.Library.Current with { Artists = [.. app.Library.Current.Artists, .. artists], Albums = [.. albums] }, Token);
        await app.Library.LoadAsync(Token);

        var candidate = Assert.Single(await app.ScanAsync(_music));
        await app.RunAsync([candidate with
        {
            Item = candidate.Item with
            {
                Fields = candidate.Item.Fields with
                {
                    PrimaryArtist = "Mabel", ChosenArtists = new Dictionary<string, Guid> { ["Mabel"] = artists[1].Id },
                    Album = "Best", AlbumId = albums[1].Id, AlbumKey = albums[1].Id.ToString(),
                },
            },
        }]);

        var library = app.Library.Current;
        var song = Assert.Single(library.Songs);
        Assert.Equal(artists[1].Id, app.Library.ArtistOf(song.Id).Id);
        Assert.Equal(albums[1].Id, Assert.Single(library.AlbumTracks).AlbumId);
        Assert.Equal(2, library.Albums.Count);
    }

    [Theory]
    [InlineData("klip.mp4", "aac", "mpeg4")]
    [InlineData("klip.mkv", "aac", "mpeg4")]
    [InlineData("klip.mov", "pcm_s16le", "mpeg4")]
    [InlineData("klip.avi", "libmp3lame", "mpeg4")]
    [InlineData("klip.wmv", "wmav2", "wmv2")]
    [InlineData("klip.mpg", "mp2", "mpeg2video")]
    [InlineData("klip.flv", "aac", "flv")]
    [InlineData("klip.3gp", "aac", "mpeg4")]
    [InlineData("klip.webm", "libvorbis", "libvpx-vp9")]
    public async Task Audio_is_taken_from_a_video(string name, string audio, string video)
    {
        MediaFixture.RequireEncoder(audio);
        MediaFixture.RequireEncoder(video);
        var path = CreateVideo(name, audio, video);
        var before = Fingerprint(_music);
        using var app = await OpenAsync();

        await app.RunAsync((await new ImportScanner(new MediaReader(MediaFixture.Runner)).ScanAsync([path], [], cancellationToken: Token)).Candidates);

        // Görüntü 5, ses 2 saniyedir: yalnız ses alınır ve eksik sanılmaz.
        Assert.All(app.Import.Session!.Items, item => Assert.Null(item.Error));
        var song = Assert.Single(app.Library.Current.Songs);
        Assert.Equal("klip", song.Title);
        Assert.InRange(song.Duration.TotalSeconds, 2, 3);
        var media = Assert.Single(app.Library.Current.Media);
        Assert.Equal(audio switch { "aac" => "aac", "libmp3lame" => "mp3", _ => "flac" }, media.Archive.Codec);
        Assert.Empty(app.Library.Current.Videos);
        Assert.Equal(before, Fingerprint(_music));
        Assert.Empty(await app.Demo.InspectAllAsync(Token));
    }

    [Fact]
    public async Task Silent_and_folder_videos_are_reported()
    {
        Directory.CreateDirectory(_music);
        var silent = Path.Combine(_music, "sessiz.mp4");
        MediaFixture.Run("-f", "lavfi", "-i", "color=c=teal:s=64x64:d=1", "-c:v", "mpeg4", silent);
        MediaFixture.CreateAudio(_music, "1.flac", "flac", 0.5);
        var scanner = new ImportScanner(new MediaReader(MediaFixture.Runner));

        var folder = await scanner.ScanAsync([_music], [], cancellationToken: Token);
        Assert.Equal((1, 1), (folder.Candidates.Count, folder.SkippedVideos));

        var single = await scanner.ScanAsync([silent], [], cancellationToken: Token);
        Assert.Empty(single.Candidates);
        Assert.Empty(single.Unreadable);
        Assert.Equal(["sessiz.mp4"], single.SilentVideos.Select(Path.GetFileName));
    }

    private string CreateVideo(string name, string audio, string video)
    {
        Directory.CreateDirectory(_music);
        var path = Path.Combine(_music, name);
        MediaFixture.Run(
            "-f", "lavfi", "-i", "color=c=teal:s=176x144:r=25:d=5", "-f", "lavfi", "-i", "sine=frequency=440:sample_rate=44100:duration=2",
            "-map", "0:v", "-map", "1:a", "-ac", "2", "-c:v", video, "-c:a", audio, path);
        return path;
    }

    [Fact]
    public async Task Scan_keeps_folder_order_and_reports_only_single_unsupported_files()
    {
        MediaFixture.CreateAudio(_music, "10.flac", "flac", 0.5);
        MediaFixture.CreateAudio(_music, "2.flac", "flac", 0.5);
        MediaFixture.CreateAudio(Path.Combine(_music, "Alt"), "1.flac", "flac", 0.5);
        File.WriteAllText(Path.Combine(_music, "kapak.jpg"), "x");
        File.WriteAllText(Path.Combine(_music, "bozuk.mp3"), "x");
        var scanner = new ImportScanner(new MediaReader(MediaFixture.Runner));

        var result = await scanner.ScanAsync([_music, Path.Combine(_music, "kapak.jpg")], [], cancellationToken: Token);

        Assert.Equal(["2", "10", "1"], result.Candidates.Select(candidate => candidate.Item.Fields.Title));
        Assert.Equal(["kapak.jpg"], result.Unsupported.Select(Path.GetFileName));
        Assert.Equal(["bozuk.mp3"], result.Unreadable.Select(Path.GetFileName));

        var again = await scanner.ScanAsync(
            [Path.Combine(_music, "2.flac")], [.. result.Candidates.Select(candidate => candidate.Item.SourcePath)], cancellationToken: Token);
        Assert.Empty(again.Candidates);
        Assert.Equal(["2.flac"], again.AlreadySelected.Select(Path.GetFileName));
    }

    [Fact]
    public async Task Never_more_than_two_conversions_run_together()
    {
        CreateAlbum("A", 5);
        var slow = new SlowConverter();
        using var app = await OpenAsync(slow);

        await app.ImportAsync(_music);

        Assert.Equal(2, slow.MostParallel);
        Assert.Equal(5, app.Library.Current.Songs.Count);
    }

    [Fact]
    public async Task One_bad_file_does_not_stop_the_others_and_can_be_retried()
    {
        CreateAlbum("A", 3);
        using var app = await OpenAsync();
        var candidates = await app.ScanAsync(_music);
        var changed = candidates[1].Item.SourcePath;
        File.AppendAllText(changed, "değişti");

        await app.RunAsync(candidates);

        Assert.Equal(2, app.Library.Current.Songs.Count);
        Assert.Equal(ImportError.SourceChanged, app.Import.Session!.Items.Single(item => item.Status == ImportItemStatus.Failed).Error);

        await app.Import.RetryFailedAsync();
        await app.WaitAsync(ImportState.Finished);
        Assert.Equal(["Parça 1", "Parça 2", "Parça 3"], app.Library.Titles());
        Assert.Single(app.Library.Current.Albums);
    }

    [Fact]
    public async Task Stopped_session_can_resume()
    {
        CreateAlbum("A", 6);
        using var app = await OpenAsync(new SlowConverter());
        await app.StopAfterAsync(_music, 2);
        var partial = app.Library.Current.Songs.Count;
        Assert.InRange(partial, 2, 5);

        app.Import.Resume();
        await app.WaitAsync(ImportState.Finished);

        Assert.Equal(Enumerable.Range(1, 6).Select(index => $"Parça {index}"), app.Library.Titles());
        Assert.Single(app.Library.Current.Albums);
    }

    [Fact]
    public async Task Stopped_session_can_be_rolled_back_completely()
    {
        using var app = await OpenAsync(new SlowConverter());
        var own = await app.Library.AddAsync("Önceden Var", "Ana Sanatçı");
        CreateAlbum("A", 5);
        var sourceBefore = Fingerprint(_music);
        await app.StopAfterAsync(_music, 2);

        Assert.True(await app.Import.RollBackAsync());

        Assert.Equal(ImportState.Idle, app.Import.State);
        var library = app.Library.Current;
        Assert.Equal(own, Assert.Single(library.Songs).Id);
        Assert.Equal((0, GenreCatalog.All.Count, 0), (library.Albums.Count, library.Genres.Count, library.Media.Count));

        // Başka şarkının kullandığı sanatçı kalır, yalnız oturumun eklediği konuk gider.
        Assert.Equal(["Ana Sanatçı", "Unknown Artist"], library.Artists.Select(artist => artist.Name).Order());
        Assert.Empty(Directory.GetFiles(_paths.DemoMusicDirectory));
        Assert.Empty(Directory.GetFiles(_paths.DemoArtworkDirectory));
        Assert.Equal(sourceBefore, Fingerprint(_music));
    }

    [Fact]
    public async Task Stopped_session_can_finish_with_imported_songs()
    {
        CreateAlbum("A", 5);
        using var app = await OpenAsync(new SlowConverter());
        await app.StopAfterAsync(_music, 2);
        var imported = app.Library.Current.Songs.Count;

        await app.Import.FinishWithImportedAsync();
        Assert.Equal(ImportState.Finished, app.Import.State);
        await app.Import.CloseAsync();

        using var reopened = await OpenAsync();
        Assert.Equal((imported, ImportState.Idle), (reopened.Library.Current.Songs.Count, reopened.Import.State));
    }

    [Theory]
    [InlineData("convert")]
    [InlineData("commit-audio")]
    [InlineData("save-library")]
    public async Task Crash_at_any_step_is_recovered_without_duplicates_or_leftovers(string step)
    {
        CreateAlbum("A", 3);
        using (var app = await OpenAsync())
        {
            var candidates = await app.ScanAsync(_music);
            await app.RunAsync([candidates[0]]);

            // Çökmeyi canlandır: ikinci şarkı verilen adıma kadar ilerlemiş, oturum dosyası ise geride kalmış olsun.
            var second = candidates[1].Item;
            var session = app.Import.Session! with { Items = [app.Import.Session!.Items[0], second, candidates[2].Item] };
            await app.Demo.Media.Sessions.SaveAsync(session, Token);
            var work = app.Demo.Media.CreateWorkFile(".flac");
            var converted = await new AudioConverter(MediaFixture.Runner).ConvertAsync(second.SourcePath, work, cancellationToken: Token);
            if (step is "commit-audio" or "save-library")
            {
                app.Demo.Media.Commit(work, second.MediaId, ArchiveFormat.ExtensionOf(converted.Archive));
            }

            if (step == "save-library")
            {
                Assert.True((await app.Library.ImportSongAsync(new ImportedSong
                {
                    SongId = second.SongId,
                    Fields = second.Fields,
                    AdditionalMetadata = second.AdditionalMetadata,
                    Duration = new SongDuration(2),
                    AddedAt = session.StartedAt.AddMilliseconds(-1),
                    AlbumId = session.Albums.Values.Single(),
                    Media = new MediaAsset
                    {
                        Id = second.MediaId, SongId = second.SongId, Source = converted.Source, Archive = converted.Archive,
                        Sha256 = converted.Sha256, IsBitExact = converted.IsBitExact, LastModifiedAt = _clock.Now,
                    },
                })).Succeeded);
            }
        }

        using var reopened = await OpenAsync();
        Assert.Equal(ImportState.Paused, reopened.Import.State);
        Assert.Equal(step == "save-library" ? 2 : 1, reopened.Import.Session!.Count(ImportItemStatus.Completed));
        Assert.Empty(await reopened.Demo.InspectAllAsync(Token));

        reopened.Import.Resume();
        await reopened.WaitAsync(ImportState.Finished);
        Assert.Equal(["Parça 1", "Parça 2", "Parça 3"], reopened.Library.Titles());
        Assert.Single(reopened.Library.Current.Albums);
        Assert.Empty(await reopened.Demo.InspectAllAsync(Token));
        Assert.Empty(Directory.GetFiles(Path.Combine(_paths.DemoImportDirectory, "work")));
    }

    [Fact]
    public async Task Closing_the_app_during_conversion_keeps_the_session()
    {
        CreateAlbum("A", 4);
        using (var app = await OpenAsync(new SlowConverter()))
        {
            Assert.Null(await app.Import.StartAsync(await app.ScanAsync(_music)));
            await app.WaitAsync(() => app.Library.Current.Songs.Count >= 1);
        }

        using var reopened = await OpenAsync();
        Assert.Equal(ImportState.Paused, reopened.Import.State);
        reopened.Import.Resume();
        await reopened.WaitAsync(ImportState.Finished);
        Assert.Equal(4, reopened.Library.Current.Songs.Count);
    }

    [Fact]
    public async Task Change_from_another_window_is_kept_while_importing()
    {
        CreateAlbum("A", 2);
        using var app = await OpenAsync();
        using var other = await OpenAsync();
        await other.Library.AddAsync("Diğer pencereden");

        await app.ImportAsync(_music);

        Assert.Equal(["Diğer pencereden", "Parça 1", "Parça 2"], app.Library.Titles().Order());
        Assert.Equal(0, app.Import.Session!.Count(ImportItemStatus.Failed));
    }

    [Fact]
    public async Task Import_does_not_start_without_enough_space()
    {
        CreateAlbum("A", 1);
        using var app = await OpenAsync();
        var candidates = await app.ScanAsync(_music);

        Assert.Equal(ImportError.NotEnoughSpace, await app.Import.StartAsync([candidates[0] with { EstimatedBytes = long.MaxValue / 2 }]));

        Assert.Equal(ImportState.Idle, app.Import.State);
        Assert.Empty(app.Library.Current.Songs);
    }

    [Fact]
    public async Task Music_file_follows_the_song_through_trash_and_is_deleted_only_permanently()
    {
        CreateAlbum("A", 2);
        using var app = await OpenAsync();
        await app.ImportAsync(_music);
        var song = app.Library.Current.Songs[0].Id;
        var file = app.Demo.Media.PathOf(app.Library.Current.Media.Single(media => media.SongId == song).Id);

        await app.Library.MoveToTrashAsync(song);
        Assert.True(File.Exists(file));
        Assert.Empty(await app.Demo.InspectAllAsync(Token));

        await app.Library.RestoreAsync(song);
        Assert.Contains(app.Library.Current.Media, media => media.SongId == song);
        Assert.Contains(app.Library.Current.AlbumTracks, track => track.SongId == song);
        Assert.Contains(app.Library.Current.SongGenres, relation => relation.SongId == song);

        await app.Library.MoveToTrashAsync(song);
        await app.Library.DeletePermanentlyAsync(song);
        Assert.False(File.Exists(file));
        Assert.Empty(await app.Demo.InspectAllAsync(Token));
        Assert.Equal(2, Directory.GetFiles(_music).Length);
    }

    [Fact]
    public async Task Missing_and_ownerless_files_are_reported_but_not_deleted()
    {
        CreateAlbum("A", 2);
        using var app = await OpenAsync();
        await app.ImportAsync(_music);
        File.Delete(app.Demo.Media.PathOf(app.Library.Current.Media[0].Id));
        var orphan = app.Demo.Media.PathOf(Guid.NewGuid());
        File.WriteAllText(orphan, "x");

        var findings = await app.Demo.InspectAllAsync(Token);

        Assert.Equal([IntegrityProblem.MissingMedia, IntegrityProblem.OrphanedMedia], findings.Select(finding => finding.Problem));
        Assert.True(findings[0].NeedsAttention());
        Assert.False(findings[1].NeedsAttention());
        Assert.True(File.Exists(orphan));
    }

    [Fact]
    public async Task Same_album_title_of_another_artist_is_a_separate_album()
    {
        CreateAlbum("En İyiler", 2, "Birinci");
        Directory.Move(_music, _music + "1");
        CreateAlbum("En İyiler", 2, "İkinci");
        using var app = await OpenAsync();
        await app.ImportAsync(_music + "1");
        await app.Import.CloseAsync();
        await app.ImportAsync(_music);
        await app.Import.CloseAsync();
        Assert.Equal(2, app.Library.Current.Albums.Count);

        // Aynı sanatçının aynı albümüne sonradan eklenen şarkı var olan albüme gider; dolu numara ezilmez.
        await app.ImportAsync(_music);
        Assert.Equal(2, app.Library.Current.Albums.Count);
        Assert.Contains(app.Library.Current.AlbumTracks.GroupBy(track => track.AlbumId),
            group => group.Select(track => track.TrackNumber).Order().SequenceEqual([1, 2, 3, 4]));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Older_library_is_upgraded_only_when_saved_and_a_copy_is_kept(int version)
    {
        using (var app = await OpenAsync())
        {
            await app.Library.AddAsync("Eski Şarkı", "Eski Sanatçı");
            await app.Library.MoveToTrashAsync(await app.Library.AddAsync("Çöpteki"));
        }

        var json = JsonNode.Parse(await File.ReadAllTextAsync(_paths.DemoLibraryFile, Token))!.AsObject();
        json["schemaVersion"] = version;
        string[] addedInVersion3 =
        [
            "artistGenres", "artistImages", "playlists", "playlistTracks", "favorites", "orders",
            "trashedArtists", "trashedAlbums", "trashedPlaylists", "trashedImages",
        ];
        string[] addedInVersion4 =
            ["lyrics", "videos", "songVideos", "canvases", "trashedVideos", "trashedCanvases", "trashedLyrics"];
        string[] removed = version switch
        {
            1 => [.. addedInVersion4, .. addedInVersion3, "media", "albums", "albumTracks", "genres", "songGenres"],
            2 => [.. addedInVersion4, .. addedInVersion3],
            3 => addedInVersion4,
            _ => [],
        };
        foreach (var name in removed)
        {
            Assert.True(json.Remove(name));
        }

        // Aşama 7'nin yazdığı dosyada yerleşik türler ve çöpteki şarkının yeni alanları da yoktur.
        if (version == 2)
        {
            json["genres"] = new JsonArray();
        }

        string[] trashFields = version switch { 4 => [], 3 => ["lyrics", "videos", "canvases"], _ => ["playlists", "favorite", "lyrics", "videos", "canvases"] };
        foreach (var name in trashFields)
        {
            Assert.True(json["trash"]![0]!.AsObject().Remove(name));
        }

        var old = json.ToJsonString();
        await File.WriteAllTextAsync(_paths.DemoLibraryFile, old, Token);
        using (var app = await OpenAsync())
        {
            Assert.Equal(["Eski Şarkı"], app.Library.Titles());
            Assert.Single(app.Library.Current.Trash);
            Assert.Equal(GenreCatalog.All.Count, app.Library.Current.Genres.Count);
            Assert.Equal(old, await File.ReadAllTextAsync(_paths.DemoLibraryFile, Token));
            await app.Library.AddAsync("Yeni Şarkı");
            await app.Library.AddPlaylistAsync(new("Liste"), [app.Library.Current.Songs[0].Id]);
        }

        Assert.Equal(old, await File.ReadAllTextAsync(_paths.DemoOldLibraryFile(version), Token));
        using var upgraded = await OpenAsync();
        Assert.Equal(["Eski Şarkı", "Yeni Şarkı"], upgraded.Library.Titles().Order());
        Assert.Single(upgraded.Library.Current.PlaylistTracks);
        Assert.Equal(5, (int)JsonNode.Parse(await File.ReadAllTextAsync(_paths.DemoLibraryFile, Token))!["schemaVersion"]!);

        if (version == 4)
        {
            return;
        }

        // Sürümünde bulunması gereken bir bölüm eksikse bu eski sürüm değil, bozulmadır.
        json["schemaVersion"] = version + 1;
        await File.WriteAllTextAsync(_paths.DemoLibraryFile, json.ToJsonString(), Token);
        Assert.Equal(LibraryState.Corrupt, (await OpenAsync()).Library.State);
    }

    [Fact]
    public async Task Album_gain_is_measured_again_when_songs_leave_or_join()
    {
        CreateAlbum("Gece", 2);
        using var app = await OpenAsync();
        var gains = new AlbumGainService(app.Demo, app.Library, app.Import, new LoudnessAnalyzer(MediaFixture.Runner));
        await app.ImportAsync(_music);
        var album = Assert.Single(app.Library.Current.Albums);
        Assert.NotNull(album.AlbumGain);
        Assert.True(gains.Completion.IsCompleted);

        // Bütün şarkılar çıkınca ölçüm boşalır, biri dönünce yeniden hesaplanır.
        var songs = app.Library.Current.Songs.Select(song => song.Id).ToList();
        await app.Library.RemoveFromAlbumAsync(songs);
        await gains.Completion;
        Assert.Null(Assert.Single(app.Library.Current.Albums).AlbumGain);
        await app.Library.AddToAlbumAsync(album.Id, [songs[0]]);
        await gains.Completion;
        Assert.NotNull(Assert.Single(app.Library.Current.Albums).AlbumGain);

        // Arka plandaki ölçüm geri alma adımı oluşturmaz.
        Assert.Equal(LibraryOperation.AlbumTracks, app.Library.NextUndo);
        await gains.DisposeAsync();
    }

    private void CreateAlbum(string title, int count, string artist = "Ana Sanatçı")
    {
        var picture = Path.Combine(_root, "kapak.png");
        MediaFixture.Run("-f", "lavfi", "-i", "color=c=teal:s=64x64", "-frames:v", "1", picture);
        for (var index = 1; index <= count; index++)
        {
            var file = MediaFixture.CreateAudio(_music, $"{index:00}.flac", "flac", 1, 300 + (index * 50));
            MediaFixture.Tag(file, track =>
            {
                track.Title = $"Parça {index}";
                track.Artist = $"{artist}{Settings.DisplayValueSeparator}Konuk";
                track.Album = title;
                track.TrackNumber = index;
                track.Year = 2020;
                track.Genre = $"Rock{Settings.DisplayValueSeparator}Pop";
                track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(File.ReadAllBytes(picture), PictureInfo.PIC_TYPE.Front));
            });
        }
    }

    /// <summary>Kapak yazılamazsa şarkı eklenmez ve müzik dosyası sahipsiz kalmaz.</summary>
    [Fact]
    public async Task Music_is_removed_when_its_cover_cannot_be_saved()
    {
        CreateAlbum("Albüm", 1);
        using var app = await OpenAsync();
        var before = app.Demo.Media.List().Count;
        var covers = _paths.DemoArtworkDirectory;
        if (Directory.Exists(covers))
        {
            Directory.Delete(covers, recursive: true);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(covers)!);
        await File.WriteAllTextAsync(covers, "klasör değil", Token);
        await app.ImportAsync(_music);

        Assert.Equal(ImportItemStatus.Failed, Assert.Single(app.Import.Session!.Items).Status);
        Assert.Empty(app.Library.Current.Songs);
        Assert.Equal(before, app.Demo.Media.List().Count);
    }

    /// <summary>Hesap daha yüklenirken kapatılabilir. Bu bir iptaldir; hata olarak arayüze çıkarsa uygulamayı kapatır.</summary>
    [Fact]
    public async Task Closing_while_loading_is_not_an_error()
    {
        using var app = new TestApp(_paths, _clock, new AudioConverter(MediaFixture.Runner));
        await app.Library.LoadAsync(Token);
        app.Import.Dispose();

        await app.Import.LoadAsync();

        Assert.Equal(ImportState.Idle, app.Import.State);
    }

    private async Task<TestApp> OpenAsync(IAudioConverter? converter = null)
    {
        var app = new TestApp(_paths, _clock, converter ?? new AudioConverter(MediaFixture.Runner));
        await app.Library.LoadAsync(Token);
        await app.Import.LoadAsync();
        return app;
    }

    private static Dictionary<string, string> Fingerprint(string folder) =>
        Directory.GetFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(
            file => file,
            file => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))) + File.GetLastWriteTimeUtc(file).Ticks);

    /// <summary>Uygulamanın içe aktarmayla ilgili parçaları; <c>Dispose</c> uygulamanın kapanmasıdır.</summary>
    private sealed class TestApp : IDisposable
    {
        private readonly ImportScanner _scanner = new(new MediaReader(MediaFixture.Runner));

        public TestApp(MulipDataPaths paths, TimeProvider clock, IAudioConverter converter)
        {
            Demo = new DemoWorkspace(paths);
            Library = new LibraryService(Demo.Library, clock, Demo.Media, Demo.Artwork, retentionDays: null, Demo.Lyrics, Demo.Videos);
            Import = new ImportService(
                Demo, Library, converter, new LoudnessAnalyzer(MediaFixture.Runner), new ArtworkProcessor(),
                new MediaReader(MediaFixture.Runner), MediaFixture.Location, clock);
        }

        public DemoWorkspace Demo { get; }

        public LibraryService Library { get; }

        public ImportService Import { get; }

        public async Task<IReadOnlyList<ImportCandidate>> ScanAsync(string folder) =>
            (await _scanner.ScanAsync([folder], [], cancellationToken: Token)).Candidates;

        public async Task ImportAsync(string folder) => await RunAsync(await ScanAsync(folder));

        public async Task RunAsync(IReadOnlyList<ImportCandidate> candidates)
        {
            Assert.Null(await Import.StartAsync(candidates));
            await WaitAsync(ImportState.Finished);
        }

        public async Task StopAfterAsync(string folder, int count)
        {
            Assert.Null(await Import.StartAsync(await ScanAsync(folder)));
            await WaitAsync(() => Library.Current.Media.Count >= count);
            Import.Stop();
            await WaitAsync(ImportState.Paused);
        }

        public Task WaitAsync(ImportState state) => WaitAsync(() => Import.State == state);

        public async Task WaitAsync(Func<bool> condition)
        {
            for (var attempt = 0; !condition(); attempt++)
            {
                Assert.True(attempt < 3000, $"Beklenen durum oluşmadı. Şu an: {Import.State}");
                await Task.Delay(10, Token);
            }
        }

        public void Dispose() => Import.DisposeAsync().AsTask().Wait(Token);
    }

    private sealed class SlowConverter : IAudioConverter
    {
        private readonly AudioConverter _inner = new(MediaFixture.Runner);
        private int _running;

        public int MostParallel { get; private set; }

        public async Task<ConvertedAudio> ConvertAsync(
            string source, IMediaWork target, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
        {
            MostParallel = Math.Max(MostParallel, Interlocked.Increment(ref _running));
            try
            {
                await Task.Delay(150, cancellationToken);
                return await _inner.ConvertAsync(source, target, progress, cancellationToken);
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        }
    }
}
