using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ana ekran bölümlerinin içeriği; ana ekran ve "Tümünü Gör" sayfası aynı kaynağı kullanır.</summary>
public sealed class HomeShelves(
    LibraryService library, ListeningInsights insights, MixService mix, PlaybackService playback, IWorkspace workspace,
    CollectionActions actions, PreferencesService preferences, LocalizationService localization)
{
    private LibraryIndex Index => LibraryIndex.Of(library.Current);

    public static bool HasSongs(HomeSection section) => section is
        HomeSection.RecentlyPlayed or HomeSection.Discovery or HomeSection.FavoriteSongs or HomeSection.RecentlyAdded or HomeSection.MostPlayed;

    public static bool IsShelf(HomeSection section) => section is not (HomeSection.Welcome or HomeSection.QuickAccess);

    /// <summary>"Tümünü Gör" sayfasının adresi; bölümün kimliği yoktur, numarasından üretilir.</summary>
    public static Guid IdOf(HomeSection section) => new((int)section, 0, 0, new byte[8]);

    public static QueueSource SourceOf(HomeSection section) => new(QueueSourceKind.Shelf, IdOf(section));

    public static HomeSection SectionOf(Guid id) => (HomeSection)BitConverter.ToInt32(id.ToByteArray(), 0);

    public IReadOnlyList<SongRow> SongsOf(HomeSection section, int count)
    {
        var details = new SongDetails(library.Current, workspace.Artwork, localization);
        if (section == HomeSection.Discovery)
        {
            return [.. mix.Profile.Discover(Index.Songs.Keys.Where(playback.HasFile), count)
                .Select(choice => Row(choice.SongId) with { Note = choice.Reason.Describe(localization, Index) })];
        }

        var ids = section switch
        {
            HomeSection.RecentlyPlayed => insights.RecentSongs(),
            HomeSection.FavoriteSongs => Favorites(LibraryEntity.Song),
            HomeSection.MostPlayed => insights.Top(StatisticsSubject.Songs, count),
            _ => library.Current.Songs.OrderByDescending(song => song.AddedAt).Select(song => song.Id),
        };
        return [.. ids.Take(count).Select(Row)];

        SongRow Row(Guid id) => details.ToRow(LibraryQueries.FindSong(library.Current, id)!);
    }

    public IReadOnlyList<CollectionCard> CardsOf(HomeSection section, int count) => section switch
    {
        HomeSection.FavoriteArtists => [.. Favorites(LibraryEntity.Artist).Take(count).Select(id => actions.ToCard(Index.Artists[id]))],
        HomeSection.FavoriteAlbums => [.. Favorites(LibraryEntity.Album).Take(count).Select(id => actions.ToCard(Index.Albums[id]))],
        HomeSection.FavoritePlaylists => [.. Favorites(LibraryEntity.Playlist).Take(count).Select(id => actions.ToCard(Index.Playlists[id]))],
        HomeSection.TopArtists => [.. insights.Top(StatisticsSubject.Artists, count).Select(id => actions.ToCard(Index.Artists[id]))],

        // Silinen veya Çöp Kutusu'ndaki listeler atlanır.
        HomeSection.RecentPlaylists => [.. preferences.Current.Home.RecentPlaylists
            .Where(Index.Playlists.ContainsKey).Take(count).Select(id => actions.ToCard(Index.Playlists[id]))],
        _ => [.. insights.RecentSongs().Select(id => Index.AlbumOf(id)).OfType<Album>().DistinctBy(album => album.Id).Take(count).Select(actions.ToCard)],
    };

    private IEnumerable<Guid> Favorites(LibraryEntity kind) =>
        library.Current.Favorites.Where(favorite => favorite.Target == kind).OrderBy(favorite => favorite.Order).Select(favorite => favorite.TargetId);
}

/// <summary>Ana ekranın bir rafı.</summary>
public sealed partial class HomeShelf(HomeSection section, HomeViewModel owner) : ObservableObject
{
    public HomeSection Section { get; } = section;

    [ObservableProperty]
    public partial string Title { get; set; } = "";

    public SongListViewModel? List { get; init; }

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Cards { get; set; } = [];

    public bool IsEmpty => List is null ? Cards.Count == 0 : List.Songs.Count == 0;

    public bool HasSongs => List is not null;

    public CollectionActions Actions => owner.Actions;

    [RelayCommand]
    private void ShowAll() => owner.ShowAll(Section);
}

/// <summary>Hızlı erişim düğmesi.</summary>
public sealed record QuickActionItem(QuickAction Action, string Title, bool IsEnabled);

/// <summary>Ana ekran: karşılama, hızlı erişim ve raflar (Belge 01 §4).</summary>
public sealed partial class HomeViewModel : LibraryPageViewModel
{
    private readonly HomeShelves _shelves;
    private readonly ListeningInsights _insights;
    private readonly ListeningHistory _history;
    private readonly MixService _mix;
    private readonly PlaybackService _playback;
    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly IWorkspace _workspace;
    private readonly IAccount? _account;
    private readonly SongActions _songs;
    private readonly TimeProvider _clock;
    /// <summary>Raflar sayfa boyunca aynı kalır, yalnız içerikleri yenilenir; yatay kaydırma kaybolmaz.</summary>
    private readonly Dictionary<HomeSection, HomeShelf> _all;
    private HomeLayout _shownLayout = HomeLayout.Default;
    private Guid? _backdropSong;

    public HomeViewModel(
        LibraryService library, LocalizationService localization, HomeShelves shelves, ListeningInsights insights, ListeningHistory history,
        MixService mix, PlaybackService playback, PreferencesService preferences, NavigationService navigation, DialogService dialogs,
        NotificationService notifications, IWorkspace workspace, WorkspaceHost host, SongActions songs, CollectionActions actions, TimeProvider clock)
        : base(library, localization)
    {
        _shelves = shelves;
        _insights = insights;
        _history = history;
        _mix = mix;
        _playback = playback;
        _preferences = preferences;
        _navigation = navigation;
        _dialogs = dialogs;
        _notifications = notifications;
        _workspace = workspace;
        _account = host.Account;
        _songs = songs;
        _clock = clock;
        Actions = actions;
        _all = Enum.GetValues<HomeSection>().Where(HomeShelves.IsShelf).ToDictionary(section => section, section => new HomeShelf(section, this)
        {
            List = HomeShelves.HasSongs(section) ? new SongListViewModel(songs, localization) { IsShelf = true, Context = new() { Source = HomeShelves.SourceOf(section) } } : null,
        });
        _history.Changed += OnDataChanged;
        _mix.Changed += OnDataChanged;
        _preferences.Changed += OnPreferencesChanged;
        _playback.Changed += OnPlaybackChanged;
    }

    public CollectionActions Actions { get; }

    private HomeLayout Layout => _preferences.Current.Home;

    /// <summary>Kütüphane okunuyor; bitmeden "boş" denmez.</summary>
    public bool IsLoading => Library.State != LibraryState.Ready;

    public bool IsLibraryEmpty => !IsLoading && Library.Current.Songs.Count == 0;

    public bool ShowsWelcome => Layout.Sections.Contains(HomeSection.Welcome);

    public string Greeting => Localization[_clock.GetLocalNow().Hour switch
    {
        >= 5 and < 12 => "Home_Morning",
        >= 12 and < 18 => "Home_Afternoon",
        >= 18 and < 23 => "Home_Evening",
        _ => "Home_Night",
    }];

    public string Name => _account?.Profile.Name ?? Localization["Workspace_Demo"];

    public ArtworkSource? Photo => ArtworkSource.From(_workspace.Artwork, _account?.Profile.PhotoId);

    public bool HasPhoto => Photo is not null;

    public string CountsText => Localization.Format("Home_Counts", Library.Current.Songs.Count, Library.Current.Albums.Count,
        Library.Current.Artists.Count(artist => artist.Id != Artist.Unknown.Id));

    public IReadOnlyList<QuickActionItem> QuickActions => field = (field ?? []).Keep(Layout.Sections.Contains(HomeSection.QuickAccess)
        ? [.. Layout.QuickActions.Select(action => new QuickActionItem(action, TitleOf(action), CanRun(action)))]
        : []);

    [ObservableProperty]
    public partial IReadOnlyList<HomeShelf> Shelves { get; private set; } = [];

    /// <summary>Bölümler açık ama henüz içi boş.</summary>
    public bool HasNoShelves => !IsLoading && !IsLibraryEmpty && Shelves.Count == 0;

    public bool HasBackdrop => Layout.Backdrop != BackdropStrength.Off && Backdrop is not null;

    /// <summary>Çalan şarkının kapağı; çalan yoksa son dinlenenin.</summary>
    public ArtworkSource? Backdrop => Layout.Backdrop == BackdropStrength.Off ? null : ArtworkSource.From(
        _workspace.Artwork, _backdropSong is { } id ? Index.Songs.GetValueOrDefault(id)?.ArtworkId : null);

    public double BackdropOpacity => Layout.Backdrop == BackdropStrength.Strong ? 1 : 0.55;

    public bool ReducesMotion => _preferences.Current.ReduceMotion;

    public override void Dispose()
    {
        _history.Changed -= OnDataChanged;
        _mix.Changed -= OnDataChanged;
        _preferences.Changed -= OnPreferencesChanged;
        _playback.Changed -= OnPlaybackChanged;
        foreach (var shelf in _all.Values)
        {
            shelf.List?.Dispose();
        }

        base.Dispose();
    }

    public void ShowAll(HomeSection section) => _navigation.OpenDetail(AppPage.Shelf, HomeShelves.IdOf(section));

    /// <summary>Profil fotoğrafı veya adı değişti.</summary>
    public void RefreshProfile() => RefreshIfActive();

    protected override void Update()
    {
        _shownLayout = Layout;
        _backdropSong = _playback.Queue.Current()?.SongId ?? _insights.RecentSongs().Where(id => Index.Songs[id].ArtworkId is not null).Cast<Guid?>().FirstOrDefault();
        var shelves = Layout.Sections.Where(HomeShelves.IsShelf).Select(section => _all[section]).ToList();
        foreach (var shelf in shelves)
        {
            shelf.Title = Localization[$"Home_{shelf.Section}"];
            if (shelf.List is { } list)
            {
                list.Show(IsLoading ? [] : _shelves.SongsOf(shelf.Section, Layout.ItemsPerShelf));
            }
            else
            {
                shelf.Cards = shelf.Cards.Keep(IsLoading ? [] : _shelves.CardsOf(shelf.Section, Layout.ItemsPerShelf));
            }
        }

        Shelves = Shelves.Keep([.. shelves.Where(shelf => !shelf.IsEmpty)]);
    }

    [RelayCommand]
    private Task CustomizeAsync() => _dialogs.ShowAsync(new HomeSettingsViewModel(_preferences, Localization));

    /// <summary>Şifreli hesaplara müzik dosyası henüz eklenemez; orada şarkı kaydı kütüphaneden eklenir.</summary>
    public string AddMusicText => Localization[_workspace.Media is null ? "Home_OpenLibrary" : "Search_Import"];

    [RelayCommand]
    private void AddMusic() => _navigation.NavigateTo(_workspace.Media is null ? AppPage.Library : AppPage.Import);

    [RelayCommand]
    private void Run(QuickActionItem item)
    {
        var playable = Index.Songs.Keys.Where(_playback.HasFile).ToList();
        switch (item.Action)
        {
            case QuickAction.RandomSong when playable.Count > 0:
                var song = playable[Random.Shared.Next(playable.Count)];
                _songs.Play([song], song, new(QueueSourceKind.Library));
                break;
            case QuickAction.Continue when _playback.Queue.Current() is not null:
                if (!_playback.IsActive)
                {
                    _playback.TogglePlay();
                }

                break;
            case QuickAction.Continue:
                _songs.PlayAll([.. _insights.RecentSongs().Take(MixViewModel.MixLength)], isShuffled: false, HomeShelves.SourceOf(HomeSection.RecentlyPlayed));
                break;
            case QuickAction.PlayFavorites:
                _songs.PlayAll([.. _shelves.SongsOf(HomeSection.FavoriteSongs, int.MaxValue).Select(row => row.Id)], isShuffled: false, new(QueueSourceKind.Favorites));
                break;
            case QuickAction.Shuffle:
                _songs.PlayAll(playable, isShuffled: true, new(QueueSourceKind.Library));
                break;
            case QuickAction.SmartMix when !_playback.StartMix(playable, MixViewModel.MixLength):
                _notifications.ShowWarning(Localization["Mix_NothingToPlay"]);
                break;
            case QuickAction.LastPlaylist when Layout.LastPlaylistId is { } id && Index.Playlists.ContainsKey(id):
                _navigation.OpenDetail(AppPage.Playlist, id);
                break;
        }
    }

    private string TitleOf(QuickAction action) =>
        action == QuickAction.LastPlaylist && Layout.LastPlaylistId is { } id && Index.Playlists.TryGetValue(id, out var playlist)
            ? playlist.Name
            : Localization[$"Home_Quick{action}"];

    private bool CanRun(QuickAction action) => !IsLoading && action switch
    {
        QuickAction.Continue => _playback.Queue.Current() is not null || _insights.RecentSongs().Any(_playback.HasFile),
        QuickAction.PlayFavorites => Library.Current.Favorites.Any(favorite => favorite.Target == LibraryEntity.Song && _playback.HasFile(favorite.TargetId)),
        QuickAction.LastPlaylist => Layout.LastPlaylistId is { } id && Index.Playlists.ContainsKey(id),
        _ => Index.Songs.Keys.Any(_playback.HasFile),
    };

    private void OnDataChanged(object? sender, EventArgs e) => RefreshIfActive();

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(_shownLayout, Layout))
        {
            RefreshIfActive();
        }
    }

    /// <summary>Konum ilerledikçe değil, yalnız şarkı değişince arka plan ve düğmeler yenilenir.</summary>
    private void OnPlaybackChanged(object? sender, EventArgs e)
    {
        if (_playback.Queue.Current()?.SongId is { } id && id != _backdropSong)
        {
            _backdropSong = id;
            OnPropertyChanged(nameof(Backdrop));
            OnPropertyChanged(nameof(HasBackdrop));
            OnPropertyChanged(nameof(QuickActions));
        }
    }
}

/// <summary>Bir rafın "Tümünü Gör" sayfası.</summary>
public sealed partial class ShelfPageViewModel : LibraryPageViewModel
{
    private const int MaxItems = 500;

    private readonly HomeShelves _shelves;
    private readonly NavigationService _navigation;
    private readonly SongActions _songs;
    private readonly ListeningHistory _history;

    public ShelfPageViewModel(
        LibraryService library, LocalizationService localization, HomeShelves shelves, NavigationService navigation, SongActions songs,
        CollectionActions actions, ListeningHistory history)
        : base(library, localization)
    {
        _shelves = shelves;
        _navigation = navigation;
        _songs = songs;
        _history = history;
        Actions = actions;
        List = new SongListViewModel(songs, localization);
        _history.Changed += OnHistoryChanged;
    }

    public CollectionActions Actions { get; }

    public SongListViewModel List { get; }

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Cards { get; private set; } = [];

    public string Title => Localization[$"Home_{Section}"];

    public bool ShowsSongs => HomeShelves.HasSongs(Section) && List.Songs.Count > 0;

    public bool ShowsCards => Cards.Count > 0;

    public bool IsEmpty => !ShowsSongs && !ShowsCards;

    private HomeSection Section => HomeShelves.SectionOf(_navigation.DetailId ?? HomeShelves.IdOf(HomeSection.RecentlyAdded));

    public override void Dispose()
    {
        _history.Changed -= OnHistoryChanged;
        List.Dispose();
        base.Dispose();
    }

    protected override void Update()
    {
        var hasSongs = HomeShelves.HasSongs(Section);
        List.Context = new SongListContext { Source = HomeShelves.SourceOf(Section) };
        List.Show(hasSongs ? _shelves.SongsOf(Section, MaxItems) : []);
        Cards = hasSongs ? [] : _shelves.CardsOf(Section, MaxItems);
    }

    [RelayCommand]
    private void PlayAll() => _songs.PlayAll([.. List.Songs.Select(song => song.Id)], isShuffled: false, List.Context.Source);

    private void OnHistoryChanged(object? sender, EventArgs e) => RefreshIfActive();
}

/// <summary>Düzenleme kutusundaki satır: görünürlük ve sıra.</summary>
public sealed partial class HomeSettingRow(string title, bool isVisible, Func<bool, Task> show, Func<int, Task> move) : ObservableObject
{
    public string Title { get; } = title;

    public bool IsVisible
    {
        get => isVisible;
        set => _ = show(value);
    }

    [RelayCommand]
    private Task MoveAsync(string direction) => move(direction == "up" ? -1 : 1);
}

/// <summary>Ana ekranı düzenleme. Değişiklikler hemen uygulanır.</summary>
public sealed partial class HomeSettingsViewModel(PreferencesService preferences, LocalizationService localization) : DialogViewModel(localization["Home_Customize"])
{
    public IReadOnlyList<HomeSettingRow> Sections => Rows(
        Layout.Sections, section => localization[$"Home_{section}"], items => SaveAsync(layout => layout with { Sections = items }));

    public IReadOnlyList<HomeSettingRow> QuickActions => Rows(
        Layout.QuickActions, action => localization[$"Home_Quick{action}"], items => SaveAsync(layout => layout with { QuickActions = items }));

    public double ItemsPerShelf
    {
        get => Layout.ItemsPerShelf;
        set => _ = SaveAsync(layout => layout with { ItemsPerShelf = (int)Math.Round(value) });
    }

    public int BackdropIndex
    {
        get => (int)Layout.Backdrop;
        set
        {
            if (value >= 0)
            {
                _ = SaveAsync(layout => layout with { Backdrop = (BackdropStrength)value });
            }
        }
    }

    public IReadOnlyList<string> Backdrops { get; } = [.. Enum.GetValues<BackdropStrength>().Select(value => localization[$"Home_Backdrop{value}"])];

    private HomeLayout Layout => preferences.Current.Home;

    [RelayCommand]
    private Task ResetAsync() => SaveAsync(layout => HomeLayout.Default with { LastPlaylistId = layout.LastPlaylistId });

    /// <summary>Önce görünenler kendi sırasıyla, sonra gizlenenler.</summary>
    private static IReadOnlyList<HomeSettingRow> Rows<T>(IReadOnlyList<T> visible, Func<T, string> title, Func<IReadOnlyList<T>, Task> save)
        where T : struct, Enum =>
    [
        .. visible.Concat(Enum.GetValues<T>().Except(visible)).Select(item => new HomeSettingRow(
            title(item),
            visible.Contains(item),
            isVisible => save([.. visible.Where(other => !other.Equals(item)), .. isVisible ? [item] : Array.Empty<T>()]),
            step => save(Moved(visible, item, step)))),
    ];

    private static List<T> Moved<T>(IReadOnlyList<T> items, T item, int step)
    {
        var moved = items.ToList();
        var from = moved.IndexOf(item);
        var to = from + step;
        if (from >= 0 && to >= 0 && to < moved.Count)
        {
            (moved[from], moved[to]) = (moved[to], moved[from]);
        }

        return moved;
    }

    private async Task SaveAsync(Func<HomeLayout, HomeLayout> change)
    {
        await preferences.UpdateAsync(current => change(current.Home) is var home && home == current.Home ? current : current with { Home = home });
        OnPropertyChanged(string.Empty);
    }
}
