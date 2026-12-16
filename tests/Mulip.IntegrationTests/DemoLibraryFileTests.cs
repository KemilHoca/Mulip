using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Application.Demo;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Demo;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>Gerçek JSON dosyalarıyla, her test için ayrı geçici klasörde çalışır.</summary>
public sealed class DemoLibraryFileTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new();
    private readonly MulipDataPaths _paths;

    public DemoLibraryFileTests() => _paths = new MulipDataPaths(_root);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task Sample_data_is_written_only_the_first_time()
    {
        var (library, report) = await OpenAsync();
        Assert.False(report.FileFound);
        Assert.Equal(12, library.Current.Songs.Count);
        Assert.Equal(2, library.Titles("Gece Yolu").Length);
        Assert.True(library.Current.IsConsistent());

        foreach (var song in library.Current.Songs)
        {
            await library.MoveToTrashAsync(song.Id);
        }

        await library.EmptyTrashAsync();

        // Kullanıcı bütün örnekleri sildiyse sonraki açılışta geri gelmezler.
        Assert.Empty((await OpenAsync()).Library.Current.Songs);
    }

    [Fact]
    public async Task Missing_library_file_opens_as_an_empty_list()
    {
        await OpenAsync();
        File.Delete(_paths.DemoLibraryFile);

        var (library, _) = await OpenAsync();

        Assert.Equal(LibraryState.Ready, library.State);
        Assert.Empty(library.Current.Songs);
        await library.AddAsync("Yeni Şarkı");
        Assert.Equal(["Yeni Şarkı"], (await OpenAsync()).Library.Titles());
    }

    [Fact]
    public async Task Existing_library_without_marker_is_not_replaced_by_sample_data()
    {
        var (library, _) = await OpenAsync();
        await library.AddAsync("Benim Şarkım");
        File.Delete(_paths.DemoMarkerFile);

        Assert.Contains("Benim Şarkım", (await OpenAsync()).Library.Titles());
        Assert.True(File.Exists(_paths.DemoMarkerFile));
    }

    [Fact]
    public async Task Add_update_and_delete_are_written_and_survive_reopening()
    {
        var (library, _) = await OpenAsync();

        var id = await library.AddAsync("İğde Çiçeği", "Şule & Öz", "2:10");
        Assert.Contains("İğde Çiçeği", await ReadLibraryTextAsync());
        Assert.Equal(id, (await OpenAsync()).Library.Current.Songs.Single(song => song.Title == "İğde Çiçeği").Id);

        (library, _) = await OpenAsync();
        await library.UpdateSongAsync(id, new SongDraft("Ihlamur", "Şule & Öz", "1:02:10"));
        var reopened = (await OpenAsync()).Library;
        Assert.Equal(("Ihlamur", "1:02:10"),
            (reopened.Current.Songs.Single(song => song.Id == id).Title,
             reopened.Current.Songs.Single(song => song.Id == id).Duration.ToString()));
        Assert.Equal("Şule & Öz", reopened.ArtistOf(id).Name);

        await reopened.MoveToTrashAsync(id);
        var afterDelete = (await OpenAsync()).Library;
        Assert.DoesNotContain(afterDelete.Current.Songs, song => song.Id == id);
        Assert.Equal(id, Assert.Single(afterDelete.Current.Trash).Song.Id);

        using var json = JsonDocument.Parse(await ReadLibraryTextAsync());
        Assert.DoesNotContain(json.RootElement.GetProperty("songs").EnumerateArray(),
            song => song.GetProperty("id").GetGuid() == id);
    }

    [Theory]
    [InlineData("{ yarım")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{"schemaVersion":1,"songs":[null],"artists":[],"songArtists":[],"trash":[],"tombstones":[]}""")]
    [InlineData("""{"schemaVersion":1,"songs":[{"id":"b7c5f1e2-0000-4000-8000-000000000001","title":"A","duration":"-1:00","addedAt":"2026-12-16T00:00:00Z","lastModifiedAt":"2026-12-16T00:00:00Z"}],"artists":[],"songArtists":[],"trash":[],"tombstones":[]}""")]
    public async Task Corrupt_file_is_never_overwritten_without_a_decision(string content)
    {
        var (library, _) = await OpenAsync();
        var savedId = await library.AddAsync("Son eklenen");
        await library.AddAsync("Önceki sürümde yok");
        await File.WriteAllTextAsync(_paths.DemoLibraryFile, content, Token);

        (library, var report) = await OpenAsync();

        Assert.Equal(LibraryState.Corrupt, report.State);
        Assert.Equal(LibraryError.NotReady, (await library.AddSongAsync(new SongDraft("X", "", "1:00"))).Error);
        Assert.Equal(content, await ReadLibraryTextAsync());

        // Kurtarma: önceki sağlam sürüm açılır, bozuk dosyanın kopyası kalır.
        Assert.True((await library.RestorePreviousVersionAsync()).Succeeded);
        Assert.Contains((await OpenAsync()).Library.Current.Songs, song => song.Id == savedId);
        var copy = Assert.Single(Directory.GetFiles(_paths.DemoDirectory, "library.corrupt-*.json"));
        Assert.Equal(content, await File.ReadAllTextAsync(copy, Token));
    }

    [Fact]
    public async Task Duplicate_ids_are_reported_as_corrupt_instead_of_being_merged()
    {
        var (library, _) = await OpenAsync();
        var data = library.Current with { Songs = [.. library.Current.Songs, library.Current.Songs[0]] };
        await library.ReplaceAllAsync(data);

        Assert.Equal(LibraryState.Corrupt, (await OpenAsync()).Report.State);
    }

    [Fact]
    public async Task File_from_a_newer_version_is_left_untouched()
    {
        const string content = """{ "schemaVersion": 99, "unknown": true }""";
        Directory.CreateDirectory(_paths.DemoDirectory);
        await File.WriteAllTextAsync(_paths.DemoLibraryFile, content, Token);

        var (library, report) = await OpenAsync();

        Assert.Equal(LibraryState.NewerVersion, report.State);
        Assert.Equal(LibraryError.NotReady, (await Demo(library).ResetAsync()).Error);
        Assert.Equal(content, await ReadLibraryTextAsync());
    }

    [Fact]
    public async Task Locked_file_is_reported_and_can_be_retried()
    {
        var (library, _) = await OpenAsync();
        await using (new FileStream(_paths.DemoLibraryFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(LibraryState.Unavailable, (await library.LoadAsync(Token)).State);
        }

        Assert.Equal(LibraryState.Ready, (await library.LoadAsync(Token)).State);
        Assert.Equal(12, library.Current.Songs.Count);
    }

    [Fact]
    public async Task Change_made_by_another_window_is_not_overwritten()
    {
        var first = (await OpenAsync()).Library;
        var second = (await OpenAsync()).Library;
        await second.AddAsync("Diğer pencereden");

        Assert.Equal(LibraryError.ChangedOutside, (await first.AddSongAsync(new SongDraft("Bu pencereden", "", "1:00"))).Error);

        await first.LoadAsync(Token);
        await first.AddAsync("Bu pencereden");
        var titles = (await OpenAsync()).Library.Titles();
        Assert.Contains("Diğer pencereden", titles);
        Assert.Contains("Bu pencereden", titles);
    }

    [Fact]
    public async Task Broken_artist_link_is_repaired_without_losing_the_song()
    {
        var (library, _) = await OpenAsync();
        var id = await library.AddAsync("Sahipsiz", "Silinecek Sanatçı");
        var artist = library.ArtistOf(id);
        await library.ReplaceAllAsync(library.Current with
        {
            Artists = [.. library.Current.Artists.Where(other => other.Id != artist.Id)],
        });

        (library, var report) = await OpenAsync();

        Assert.Equal(1, report.ReassignedSongs);
        Assert.Equal(Artist.Unknown, library.ArtistOf(id));
    }

    [Fact]
    public async Task Reset_restores_sample_data_only_on_request()
    {
        var (library, _) = await OpenAsync();
        await library.AddAsync("Geçici");
        Assert.Contains("Geçici", (await OpenAsync()).Library.Titles());

        (library, _) = await OpenAsync();
        Assert.True((await Demo(library).ResetAsync()).Succeeded);

        var titles = (await OpenAsync()).Library.Titles();
        Assert.Equal(12, titles.Length);
        Assert.DoesNotContain("Geçici", titles);
    }

    [Fact]
    public async Task Demo_writes_only_inside_its_own_folder()
    {
        // Gelecekteki gerçek hesap klasörünün yerine geçen örnek.
        var accountFile = Path.Combine(_root, "Accounts", "hesap", "account.json.enc");
        Directory.CreateDirectory(Path.GetDirectoryName(accountFile)!);
        await File.WriteAllTextAsync(accountFile, "dokunma", Token);

        var (library, _) = await OpenAsync();
        var id = await library.AddAsync("A");
        await library.MoveToTrashAsync(id);
        await library.DeletePermanentlyAsync(id);
        await Demo(library).ResetAsync();

        Assert.Equal("dokunma", await File.ReadAllTextAsync(accountFile, Token));
        var outside = Directory.GetFiles(_root, "*", SearchOption.AllDirectories)
            .Where(file => !file.StartsWith(_paths.DemoDirectory, StringComparison.Ordinal));
        Assert.Equal([accountFile], outside);
        Assert.Equal(["demo.json", "library.json", "library.previous.json"],
            Directory.GetFiles(_paths.DemoDirectory).Select(Path.GetFileName).Order());
    }

    [Fact]
    public async Task Demo_melodies_are_installed_complete_and_replaced_on_reset()
    {
        var (library, _) = await OpenAsync();
        using var audio = new SoundFlowAudio();
        var store = new DemoMediaStore(_paths);
        var artwork = new DemoFileStore(_paths.DemoArtworkDirectory, ".jpg");
        Assert.Equal(4, library.Current.Media.Count);
        foreach (var media in library.Current.Media)
        {
            var path = store.PathOf(media.Id);
            Assert.Equal(media.Sha256, Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(path, Token))));
            Assert.Equal(media.Archive.SizeBytes, new FileInfo(path).Length);
            using var stream = store.OpenAudio(media.Id);
            using var decoder = audio.Open(stream);
            var song = library.Current.Songs.Single(song => song.Id == media.SongId);
            Assert.Equal(song.Duration.TotalSeconds, decoder.LengthFrames / (double)decoder.SampleRate, 0.5);
            using var cover = artwork.Open(song.ArtworkId!.Value);
            Assert.True(cover.Length > 1000);
        }

        // Sıfırlama, çalan (açık) dosyaya rağmen eskileri kaldırır; artık dosya birikmez.
        using (store.OpenAudio(library.Current.Media[0].Id))
        {
            var reset = new LibraryService(new JsonLibraryRepository(_paths), _clock, store, artwork);
            await reset.LoadAsync(Token);
            Assert.True((await Demo(reset).ResetAsync()).Succeeded);
            library = reset;
        }

        Assert.Equal(library.Current.Media.Select(media => media.Id).Order(), store.List().Order());
        Assert.Equal(library.Current.AllArtworkIds().Order(), artwork.List().Order());
    }

    /// <summary>Uygulamanın kapatılıp yeniden açılmasına karşılık gelir: bütün nesneler baştan kurulur.</summary>
    private async Task<(LibraryService Library, LibraryOpenReport Report)> OpenAsync()
    {
        var library = new LibraryService(new JsonLibraryRepository(_paths), _clock);
        return (library, await Demo(library).OpenAsync(Token));
    }

    private DemoWorkspaceService Demo(LibraryService library) =>
        new(new DemoWorkspace(_paths), library, new DemoWorkspaceMarker(_paths, _clock), new EmbeddedDemoMedia(), _clock);

    private Task<string> ReadLibraryTextAsync() => File.ReadAllTextAsync(_paths.DemoLibraryFile, Token);
}
