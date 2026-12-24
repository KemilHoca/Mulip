using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ana pencere iskeletinin durumu: menü, etkin sayfa, sağ panel ve bildirim satırı.</summary>
public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    /// <summary>Pencere bundan dar olduğunda sağ panel içeriğe yer açmak için gizlenir.</summary>
    public const double SidePanelMinWindowWidth = 1000;

    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;
    private readonly WorkspaceHost _host;
    private readonly PlayingArtistViewModel _playingArtist;
    private readonly LibraryService _service;
    private readonly PlaybackService _playback;
    private object? _undoStep;
    private bool _isNoticeDismissed;

    public ShellViewModel(
        PreferencesService preferences,
        NavigationService navigation,
        LocalizationService localization,
        LibraryViewModel library,
        CollectionPageViewModel collections,
        FavoritesViewModel favorites,
        ArtistViewModel artistPage,
        CollectionViewModel collectionPage,
        SongPageViewModel songPage,
        LibraryService service,
        ImportViewModel import,
        TrashViewModel trash,
        SettingsViewModel settings,
        PlayerViewModel player,
        NotificationService notifications,
        PlayingArtistViewModel playingArtist,
        VideosViewModel videos,
        VideoPlayerViewModel video,
        SearchViewModel search,
        StatisticsViewModel statistics,
        HistoryViewModel history,
        MixViewModel mix,
        HomeViewModel home,
        ShelfPageViewModel shelf,
        HelpViewModel help,
        AboutViewModel about,
        HintsViewModel hints,
        PlaybackService playback,
        WorkspaceHost host)
    {
        _playback = playback;
        (Help, About, Hints) = (help, about, hints);
        _preferences = preferences;
        _navigation = navigation;
        _localization = localization;
        Library = library;
        Collections = collections;
        Favorites = favorites;
        ArtistPage = artistPage;
        CollectionPage = collectionPage;
        SongPage = songPage;
        _service = service;
        Import = import;
        Trash = trash;
        Settings = settings;
        Player = player;
        _host = host;
        _playingArtist = playingArtist;
        Videos = videos;
        Search = search;
        Statistics = statistics;
        History = history;
        Mix = mix;
        Home = home;
        Shelf = shelf;
        Video = video;
        Player.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsCovered));
        Player.SourceRequested += OpenPlayingSource;
        Video.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsCovered));
        Notifications = notifications;

        IsNavigationExpanded = preferences.Current.IsNavigationExpanded;
        IsSidePanelOpen = preferences.Current.IsSidePanelOpen;
        SidePanelWidth = preferences.Current.SidePanelWidth;

        RefreshNavigationItems();
        RefreshTabs();
        _preferences.Changed += (_, _) => RefreshTabs();

        _navigation.CurrentPageChanged += (_, _) =>
        {
            ShowPage();
            Video.OnPageChanged();
            RememberPlaylist();
        };
        _service.Changed += (_, _) => RefreshUndo();
        _service.StepsChanged += (_, _) => RefreshUndo();
        Notifications.UndoRequested += OnUndoRequested;
        ShowPage();
        _localization.LanguageChanged += OnLanguageChanged;
        Settings.Account.ProfileChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(WorkspaceName));
            OnPropertyChanged(nameof(LeaveText));
            Home.RefreshProfile();
        };
        Library.PropertyChanged += (_, e) =>
        {
            // Sorunlu kütüphanenin açıklaması ve çözüm düğmeleri kütüphane sayfasındadır.
            if (e.PropertyName == nameof(LibraryViewModel.IsLoading) && Library.HasProblem && _navigation.CurrentPage == AppPage.Home)
            {
                _navigation.NavigateTo(AppPage.Library);
            }
        };
        Settings.Integrity.PropertyChanged += (_, _) => RefreshNavigationItems();
        _preferences.ProblemChanged += (_, _) =>
        {
            _isNoticeDismissed = false;
            OnPropertyChanged(nameof(Notice));
        };
    }

    public void Dispose()
    {
        _localization.LanguageChanged -= OnLanguageChanged;
        Notifications.UndoRequested -= OnUndoRequested;
    }

    /// <summary>Açık hesabın adı veya demo alanı.</summary>
    public string WorkspaceName => Settings.Account.AccountName ?? _localization["Workspace_Demo"];

    public bool IsDemo => Settings.IsDemo;

    /// <summary>Parolasız şifresiz hesapta kilitlenecek bir şey yoktur; düğme hesabı kapatır (Aşama 13).</summary>
    public string LeaveText => _localization[IsDemo ? "Shell_LeaveDemo" : Settings.Account.HasNoPlainPassword ? "Shell_CloseAccount" : "Shell_Lock"];

    public IReadOnlyList<NavigationItemViewModel> NavigationItems { get; } =
    [
        new(AppPage.Home, "Nav_Home"),
        new(AppPage.Search, "Nav_Search"),
        new(AppPage.Library, "Nav_Library"),
        new(AppPage.Artists, "Nav_Artists"),
        new(AppPage.Albums, "Nav_Albums"),
        new(AppPage.Playlists, "Nav_Playlists"),
        new(AppPage.Favorites, "Nav_Favorites"),
        new(AppPage.Videos, "Nav_Videos"),
        new(AppPage.Mix, "Nav_Mix"),
        new(AppPage.Statistics, "Nav_Statistics"),
        new(AppPage.Import, "Nav_Import"),
        new(AppPage.Trash, "Nav_Trash"),
        new(AppPage.Settings, "Nav_Settings"),
        new(AppPage.Help, "Nav_Help"),
        new(AppPage.About, "Nav_About"),
    ];

    public HelpViewModel Help { get; }

    public AboutViewModel About { get; }

    public HintsViewModel Hints { get; }

    public LibraryViewModel Library { get; }

    public CollectionPageViewModel Collections { get; }

    public FavoritesViewModel Favorites { get; }

    public ArtistViewModel ArtistPage { get; }

    public CollectionViewModel CollectionPage { get; }

    public SongPageViewModel SongPage { get; }

    public VideosViewModel Videos { get; }

    public SearchViewModel Search { get; }

    public StatisticsViewModel Statistics { get; }

    public HistoryViewModel History { get; }

    public MixViewModel Mix { get; }

    public HomeViewModel Home { get; }

    public ShelfPageViewModel Shelf { get; }

    /// <summary>Açık video; hangi sayfada olunursa olunsun sürer.</summary>
    public VideoPlayerViewModel Video { get; }

    /// <summary>Tam ekran müzik veya video, ana pencereyi örtüyor.</summary>
    public bool IsCovered => Player.IsFullScreen || Video.IsFullScreen;

    public ImportViewModel Import { get; }

    public TrashViewModel Trash { get; }

    public SettingsViewModel Settings { get; }

    public PlayerViewModel Player { get; }

    public NotificationService Notifications { get; }

    public NavigationItemViewModel? SelectedNavigationItem
    {
        get => NavigationItems.First(item => item.Page == _navigation.MenuPage);
        set
        {
            if (value is not null)
            {
                _navigation.NavigateTo(value.Page);
            }
        }
    }

    public PageViewModel CurrentPage => _navigation.CurrentPage switch
    {
        AppPage.Artists or AppPage.Albums or AppPage.Playlists => Collections,
        AppPage.Favorites => Favorites,
        AppPage.Videos => Videos,
        AppPage.Search => Search,
        AppPage.Statistics => Statistics,
        AppPage.History => History,
        AppPage.Mix => Mix,
        AppPage.Home => Home,
        AppPage.Shelf => Shelf,
        AppPage.Artist => ArtistPage,
        AppPage.Album or AppPage.Playlist => CollectionPage,
        AppPage.Song => SongPage,
        AppPage.Import => Import,
        AppPage.Trash => Trash,
        AppPage.Settings => Settings,
        AppPage.Help => Help,
        AppPage.About => About,
        _ => Library,
    };

    public bool IsHome => CurrentPage == Home;

    /// <summary>İlk açılıştan sonra ekranda kalan Ana Ekran; başka sayfadayken yalnız gizlenir.</summary>
    [ObservableProperty]
    public partial HomeViewModel? ShownHome { get; private set; }

    /// <summary>Ana Ekran dışındaki açık sayfa.</summary>
    public PageViewModel? OtherPage => IsHome ? null : CurrentPage;

    [ObservableProperty]
    public partial bool IsNavigationExpanded { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible))]
    public partial bool IsSidePanelOpen { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<SidePanelTabItem> Tabs { get; private set; } = [];

    /// <summary>Sağ panelin açık sekmesi.</summary>
    [ObservableProperty]
    public partial SidePanelTabItem? SelectedTab { get; set; }

    [ObservableProperty]
    public partial double SidePanelWidth { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSidePanelVisible), nameof(SidePanelToggleToolTip))]
    [NotifyCanExecuteChangedFor(nameof(ToggleSidePanelCommand))]
    public partial bool HasRoomForSidePanel { get; private set; } = true;

    public bool IsSidePanelVisible => IsSidePanelOpen && HasRoomForSidePanel;

    public string SidePanelToggleToolTip => _localization[HasRoomForSidePanel ? "Panel_Toggle" : "Panel_TooNarrow"];

    public string? Notice => _isNoticeDismissed ? null : _preferences.Problem switch
    {
        PreferencesProblem.CorruptFilePreserved => _localization["Notice_CorruptPreferences"],
        PreferencesProblem.Unavailable => _localization["Notice_PreferencesUnavailable"],
        PreferencesProblem.SaveFailed => _localization["Notice_SaveFailed"],
        _ => null,
    };

    /// <summary>Pencere daraldığında sağ paneli gizler; böylece orta alan okunamayacak kadar daralmaz.</summary>
    public void OnWindowWidthChanged(double width) => HasRoomForSidePanel = width >= SidePanelMinWindowWidth;

    /// <summary>Sağ paneli sürükleyerek genişletir veya daraltır; izin verilen en küçük ve en büyük genişlik aşılmaz.</summary>
    public void ResizeSidePanel(double change) => SidePanelWidth = Math.Clamp(
        SidePanelWidth + change, AppPreferences.MinSidePanelWidth, AppPreferences.MaxSidePanelWidth);

    /// <summary>Sürükleme bitince panel genişliğini hesabın tercihlerine kaydeder.</summary>
    public Task SaveSidePanelWidthAsync() =>
        _preferences.UpdateAsync(current => current with { SidePanelWidth = SidePanelWidth });

    public string UndoText => _service.NextUndo is { } operation
        ? _localization.Format("Undo_UndoTip", _localization[$"Operation_{operation}"])
        : _localization["Undo_NothingToUndo"];

    public string RedoText => _service.NextRedo is { } operation
        ? _localization.Format("Undo_RedoTip", _localization[$"Operation_{operation}"])
        : _localization["Undo_NothingToRedo"];

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private Task UndoAsync() => StepAsync(_service.NextUndo, _service.UndoAsync, "Message_Undone");

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private Task RedoAsync() => StepAsync(_service.NextRedo, _service.RedoAsync, "Message_Redone");

    private bool CanUndo() => _service.NextUndo is not null;

    private bool CanRedo() => _service.NextRedo is not null;

    private async Task StepAsync(LibraryOperation? operation, Func<Task<LibraryResult>> step, string messageKey)
    {
        var result = await step();
        if (result.Succeeded)
        {
            Notifications.ShowInfo(_localization.Format(messageKey, _localization[$"Operation_{operation}"]));
        }
        else
        {
            Notifications.ShowError(_localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
    }

    private void OnUndoRequested(object? sender, EventArgs e) => UndoCommand.Execute(null);

    private void RefreshUndo()
    {
        // Sonradan başka bir işlem yapıldıysa eski mesajın "Geri al" düğmesi yanlış işlemi geri alırdı.
        if (!ReferenceEquals(_service.UndoStep, _undoStep))
        {
            _undoStep = _service.UndoStep;
            if (Notifications.Current is { CanUndo: true })
            {
                Notifications.Dismiss();
            }
        }

        OnPropertyChanged(nameof(UndoText));
        OnPropertyChanged(nameof(RedoText));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    private void ShowPage()
    {
        // Görünmeyen sayfalar kütüphane değişince yeniden hesaplanmaz.
        foreach (var page in (LibraryPageViewModel[])[Collections, Favorites, ArtistPage, CollectionPage, SongPage, Videos, Search, Statistics, History, Mix, Home, Shelf])
        {
            page.SetActive(page == CurrentPage);
        }

        if (CurrentPage is SettingsViewModel settings)
        {
            _ = settings.Storage.RefreshAsync();
        }

        OnPropertyChanged(nameof(SelectedNavigationItem));
        OnPropertyChanged(nameof(CurrentPage));
        if (IsHome)
        {
            ShownHome = Home;
        }

        OnPropertyChanged(nameof(IsHome));
        OnPropertyChanged(nameof(OtherPage));
        OnPropertyChanged(nameof(PageKey));
        GoBackCommand.NotifyCanExecuteChanged();
        GoForwardCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Açık sayfanın kimliği: sayfa türü ve açılan kayıt. Sanatçılar/Albümler/Listeler ve albüm/liste sayfaları aynı sayfa
    /// nesnesini paylaştığı için geçiş animasyonu nesneye değil bu değere bağlıdır.
    /// </summary>
    public string PageKey => $"{_navigation.CurrentPage}/{_navigation.DetailId}";

    /// <summary>Ana ekrandaki "son açılan liste" düğmesi için.</summary>
    private void RememberPlaylist()
    {
        if (_navigation is { CurrentPage: AppPage.Playlist, DetailId: { } id } && _preferences.Current.Home.LastPlaylistId != id)
        {
            _ = _preferences.UpdateAsync(current => current with { Home = current.Home with { LastPlaylistId = id } });
        }
    }

    /// <summary>
    /// Geri veya ileri gider. Tam ekrandayken geri, tarayıcıdaki gibi önce tam ekrandan çıkar; ileri bir şey yapmaz.
    /// </summary>
    public void Go(bool isForward)
    {
        if (IsCovered)
        {
            if (!isForward)
            {
                LeaveFullScreen();
            }
        }
        else if (isForward)
        {
            _navigation.GoForward();
        }
        else
        {
            _navigation.GoBack();
        }
    }

    /// <summary>Sayfanın sol üstündeki ‹ düğmesi.</summary>
    [RelayCommand(CanExecute = nameof(CanGoBack))]
    private void GoBack() => Go(isForward: false);

    /// <summary>Gezilen yol boşken de ayrıntı sayfasından üst sayfasına dönülebilir.</summary>
    private bool CanGoBack() => _navigation.CanGoBack || NavigationService.ParentOf(_navigation.CurrentPage) != _navigation.CurrentPage;

    /// <summary>Sayfanın sol üstündeki › düğmesi.</summary>
    [RelayCommand(CanExecute = nameof(CanGoForward))]
    private void GoForward() => Go(isForward: true);

    private bool CanGoForward() => _navigation.CanGoForward;

    /// <summary>Yazıdaki şarkı, sanatçı, albüm veya liste adına tıklandı (özellik turu 2, 12. madde).</summary>
    public void OpenLink(TextLink link)
    {
        // Silinmiş kaydın adı dinleme geçmişinde kalır ama sayfası yoktur.
        var index = LibraryIndex.Of(_service.Current);
        var exists = link.Page switch
        {
            AppPage.Artist => index.Artists.ContainsKey(link.Id),
            AppPage.Album => index.Albums.ContainsKey(link.Id),
            AppPage.Playlist => index.Playlists.ContainsKey(link.Id),
            _ => index.Songs.ContainsKey(link.Id),
        };
        if (!exists)
        {
            return;
        }

        LeaveFullScreen();
        _navigation.OpenDetail(link.Page, link.Id);
    }

    /// <summary>
    /// "Nereden çalınıyor" adına tıklandı: o listeyi açar ve çalan şarkının satırına gider (özellik turu 2, 6. madde).
    /// </summary>
    private void OpenPlayingSource(object? sender, EventArgs e)
    {
        if (_playback.Queue is not { Source: { } source } queue || queue.Current()?.SongId is not { } songId)
        {
            return;
        }

        LeaveFullScreen();
        if (source.Id is { } id)
        {
            _navigation.OpenDetail(source.Page(), id);
        }
        else
        {
            _navigation.NavigateTo(source.Page());
        }

        switch (source.Kind)
        {
            case QueueSourceKind.Library:
                Library.Reveal(songId);
                break;
            case QueueSourceKind.Favorites:
                Favorites.Tab = (int)LibraryEntity.Song;
                Favorites.List.Reveal(songId);
                break;
            case QueueSourceKind.Artist:
                ArtistPage.Reveal(songId);
                break;
            case QueueSourceKind.Album or QueueSourceKind.Playlist:
                CollectionPage.List.Reveal(songId);
                break;
            case QueueSourceKind.Search:
                Search.List.Reveal(songId);
                break;
            case QueueSourceKind.Shelf:
                Shelf.List.Reveal(songId);
                break;
        }
    }

    private void LeaveFullScreen()
    {
        if (Video.IsFullScreen)
        {
            Video.ToggleFullScreenCommand.Execute(null);
        }

        if (Player.IsFullScreen)
        {
            Player.LeaveFullScreenCommand.Execute(null);
        }
    }

    /// <summary>Alt + Yukarı/Aşağı: sol menüdeki önceki veya sonraki sayfa.</summary>
    public void StepPage(int step)
    {
        var index = NavigationItems.ToList().IndexOf(SelectedNavigationItem!) + step;
        if (index >= 0 && index < NavigationItems.Count)
        {
            SelectedNavigationItem = NavigationItems[index];
        }
    }

    /// <summary>Ctrl + Tab: sağ panelin sonraki sekmesi; panel kapalıysa önce onu açar.</summary>
    public void StepTab(int step)
    {
        if (!IsSidePanelVisible)
        {
            if (ToggleSidePanelCommand.CanExecute(null))
            {
                ToggleSidePanelCommand.Execute(null);
            }

            return;
        }

        var index = Tabs.ToList().FindIndex(tab => tab == SelectedTab) + step;
        SelectedTab = Tabs[(index + Tabs.Count) % Tabs.Count];
    }

    /// <summary>Ctrl+F: arama sayfasını açar.</summary>
    [RelayCommand]
    private void OpenSearch() => _navigation.NavigateTo(AppPage.Search);

    /// <summary>F1: yardım sayfasını açar.</summary>
    [RelayCommand]
    private void OpenHelp() => _navigation.NavigateTo(AppPage.Help);

    /// <summary>Hesabı kilitler veya demo'dan çıkar; ikisi de karşılama ekranına döner.</summary>
    [RelayCommand]
    private Task LeaveAsync() => _host.CloseAsync();

    [RelayCommand]
    private Task ToggleNavigationAsync()
    {
        IsNavigationExpanded = !IsNavigationExpanded;
        RefreshNavigationItems();
        return _preferences.UpdateAsync(current => current with { IsNavigationExpanded = IsNavigationExpanded });
    }

    [RelayCommand(CanExecute = nameof(HasRoomForSidePanel))]
    private Task ToggleSidePanelAsync()
    {
        IsSidePanelOpen = !IsSidePanelOpen;
        return _preferences.UpdateAsync(current => current with { IsSidePanelOpen = IsSidePanelOpen });
    }

    private void RefreshTabs()
    {
        IReadOnlyList<SidePanelTabItem> tabs =
        [
            .. _preferences.Current.SidePanelTabs.Select(tab => new SidePanelTabItem(tab, _localization[$"Panel_{tab}"], tab switch
            {
                SidePanelTab.Lyrics => Player.Lyrics,
                SidePanelTab.Artist => _playingArtist,
                _ => Player,
            })),
        ];
        if (!tabs.SequenceEqual(Tabs))
        {
            var selected = SelectedTab?.Kind;
            Tabs = tabs;
            SelectedTab = tabs.FirstOrDefault(tab => tab.Kind == selected) ?? tabs[0];
        }
    }

    [RelayCommand]
    private void DismissNotice()
    {
        _isNoticeDismissed = true;
        OnPropertyChanged(nameof(Notice));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshTabs();
        RefreshNavigationItems();
        RefreshUndo();
        OnPropertyChanged(nameof(Notice));
        OnPropertyChanged(nameof(SidePanelToggleToolTip));
        OnPropertyChanged(nameof(WorkspaceName));
        OnPropertyChanged(nameof(LeaveText));
    }

    private void RefreshNavigationItems()
    {
        foreach (var item in NavigationItems)
        {
            item.RefreshTitle(_localization);
            item.IsExpanded = IsNavigationExpanded;
            item.Badge = item.Page == AppPage.Settings ? Settings.Integrity.OpenProblemCount : 0;
        }
    }
}
