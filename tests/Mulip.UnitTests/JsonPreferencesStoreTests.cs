using Mulip.Application.Preferences;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.UnitTests;

public sealed class JsonPreferencesStoreTests : IDisposable
{
    private readonly TemporaryDirectory _directory = new();
    private readonly MulipDataPaths _paths;
    private readonly JsonPreferencesStore _store;

    public JsonPreferencesStoreTests()
    {
        _paths = new MulipDataPaths(_directory.Path);
        _store = new JsonPreferencesStore(_paths.DemoSettingsFile);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => _directory.Dispose();

    [Fact]
    public async Task Missing_file_gives_defaults_and_creates_nothing()
    {
        var result = await _store.LoadAsync(Token);

        Assert.Equal(new(AppPreferences.Default, PreferencesLoadStatus.NotFound), result);
        Assert.False(Directory.Exists(_paths.DemoDirectory));
    }

    [Fact]
    public async Task Saved_preferences_are_loaded_back()
    {
        var saved = new AppPreferences
        {
            Theme = ThemeMode.Light,
            Language = UiLanguage.English,
            IsNavigationExpanded = false,
            IsSidePanelOpen = false,
            SidePanelWidth = 350,
            SidePanelTabs = [SidePanelTab.Lyrics, SidePanelTab.NowPlaying],
            SavedAccents = ["#c04080", "yanlış", "#C04080", AccentColors.Default],
            IsCanvasInFront = false,
            VideoVolume = 35,
            RecentSearches = ["gece yolu"],
            Statistics = new() { Panels = [new(Guid.NewGuid(), "Songs", "Plays", ChartKind.Donut)], ComparesPrevious = true },
            Home = new() { Sections = [HomeSection.Discovery, HomeSection.Welcome], ItemsPerShelf = 20, LastPlaylistId = Guid.NewGuid() },
        };

        await _store.SaveAsync(saved, Token);

        var loaded = await _store.LoadAsync(Token);
        Assert.Equal(PreferencesLoadStatus.Loaded, loaded.Status);
        Assert.Equivalent(saved, loaded.Preferences, strict: true);

        // Kaydedilen renklerde hazır renk, yanlış yazım ve tekrar kalmaz.
        Assert.Equal(["#C04080"], loaded.Preferences.SavedAccents);
    }

    [Fact]
    public async Task Older_home_layout_gets_the_new_section_but_a_hidden_one_stays_hidden()
    {
        // 18.12.2026 öncesi dosya: bölüm listesi var, "knownSections" yok.
        await WriteSettings("""{ "schemaVersion": 1, "preferences": { "home": { "sections": ["Welcome", "RecentlyPlayed", "MostPlayed"] } } }""");
        var home = (await _store.LoadAsync(Token)).Preferences.Home;
        Assert.Equal([HomeSection.Welcome, HomeSection.RecentlyPlayed, HomeSection.RecentPlaylists, HomeSection.MostPlayed], home.Sections);

        // Kullanıcı yeni bölümü gizlerse sonraki açılışta geri gelmez.
        await _store.SaveAsync(AppPreferences.Default with { Home = home with { Sections = [HomeSection.Welcome] } }, Token);
        Assert.Equal([HomeSection.Welcome], (await _store.LoadAsync(Token)).Preferences.Home.Sections);
        Assert.Contains(HomeSection.RecentPlaylists, AppPreferences.Default.Home.Sections);
    }

    [Fact]
    public void Played_playlist_moves_to_the_front_once()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        var layout = HomeLayout.Default.WithPlayedPlaylist(a).WithPlayedPlaylist(b).WithPlayedPlaylist(a);
        Assert.Equal([a, b], layout.RecentPlaylists);

        foreach (var _ in Enumerable.Range(0, 40))
        {
            layout = layout.WithPlayedPlaylist(Guid.NewGuid());
        }

        Assert.Equal(HomeLayout.MaxItems, layout.RecentPlaylists.Count);
    }

    [Theory]
    [InlineData("{ bozuk")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("""{ "schemaVersion": 1, "preferences": { "theme": "Mor" } }""")]
    public async Task Corrupt_file_is_preserved_as_a_copy(string content)
    {
        await WriteSettings(content);

        var result = await _store.LoadAsync(Token);
        await _store.SaveAsync(AppPreferences.Default, Token);

        Assert.Equal(PreferencesLoadStatus.CorruptFilePreserved, result.Status);
        var copy = Assert.Single(Directory.GetFiles(_paths.DemoDirectory, "settings.corrupt-*.json"));
        Assert.Equal(content, await File.ReadAllTextAsync(copy, Token));
    }

    [Fact]
    public async Task File_from_a_newer_version_is_never_overwritten()
    {
        const string content = """{ "schemaVersion": 99, "preferences": {} }""";
        await WriteSettings(content);
        var service = new PreferencesService(_store, TimeProvider.System);

        await service.LoadAsync(Token);
        await service.UpdateAsync(current => current with { Theme = ThemeMode.Light });

        Assert.Equal(PreferencesProblem.Unavailable, service.Problem);
        Assert.Equal(ThemeMode.Light, service.Current.Theme);
        Assert.Equal(content, await File.ReadAllTextAsync(_paths.DemoSettingsFile, Token));
    }

    [Fact]
    public async Task Save_failure_is_reported_and_cleared_after_a_successful_save()
    {
        var service = new PreferencesService(_store, TimeProvider.System);
        await service.LoadAsync(Token);

        // "Demo" adında bir dosya, klasörün oluşturulmasını engeller.
        await File.WriteAllTextAsync(_paths.DemoDirectory, "", Token);
        await service.UpdateAsync(current => current with { Theme = ThemeMode.Light });
        Assert.Equal(PreferencesProblem.SaveFailed, service.Problem);

        File.Delete(_paths.DemoDirectory);
        await service.UpdateAsync(current => current with { Theme = ThemeMode.System });
        Assert.Equal(PreferencesProblem.None, service.Problem);
        Assert.Equal(ThemeMode.System, (await _store.LoadAsync(Token)).Preferences.Theme);
    }

    /// <summary>Eski sürümün kendi yazdığı "kapalı" yeni varsayılana döner; kullanıcının kapattığı kapalı kalır (22.12.2026).</summary>
    [Fact]
    public async Task Close_to_tray_starts_on_and_stays_off_once_turned_off()
    {
        await WriteSettings("""{ "schemaVersion": 1, "preferences": { "closesToTray": false } }""");
        var service = new PreferencesService(_store, TimeProvider.System);
        await service.LoadAsync(Token);
        Assert.True(service.Current.ClosesToTray);

        await service.UpdateAsync(current => current with { ClosesToTray = false });
        var reopened = new PreferencesService(_store, TimeProvider.System);
        await reopened.LoadAsync(Token);
        Assert.False(reopened.Current.ClosesToTray);
    }

    /// <summary>Eşitleme 1.1.1'de kapalı başlar; eski sürümün kendi yazdığı "açık" kapanır, kullanıcının seçtiği kalır.</summary>
    [Fact]
    public async Task Loudness_starts_off_unless_the_user_chose_it()
    {
        await WriteSettings("""{ "schemaVersion": 1, "preferences": { "audio": { "crossfadeSeconds": 4, "normalization": "Track" }, "changedAt": { "Audio.CrossfadeSeconds": "2026-12-20T10:00:00+00:00" } } }""");
        var service = new PreferencesService(_store, TimeProvider.System);
        await service.LoadAsync(Token);
        Assert.Equal((NormalizationMode.Off, 4), (service.Current.Audio.Normalization, service.Current.Audio.CrossfadeSeconds));

        await service.UpdateAsync(current => current with { Audio = current.Audio with { Normalization = NormalizationMode.Track } });
        var reopened = new PreferencesService(_store, TimeProvider.System);
        await reopened.LoadAsync(Token);
        Assert.Equal(NormalizationMode.Track, reopened.Current.Audio.Normalization);
    }

    private async Task WriteSettings(string content)
    {
        Directory.CreateDirectory(_paths.DemoDirectory);
        await File.WriteAllTextAsync(_paths.DemoSettingsFile, content, Token);
    }
}
