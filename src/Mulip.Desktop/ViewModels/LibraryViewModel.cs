using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Demo;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary><paramref name="ArtistId"/> boşsa "Tüm sanatçılar" seçeneğidir.</summary>
public sealed record ArtistFilter(Guid? ArtistId, string Label)
{
    /// <summary>Ekran okuyucu satırı bu adla okur.</summary>
    public override string ToString() => Label;
}

/// <summary>Kütüphane sayfası: arama, filtreler, sıralama, görünüm ve şarkı ekleme.</summary>
public sealed partial class LibraryViewModel : PageViewModel, IDisposable
{
    /// <summary>Her tuşta değil, yazma durunca aranır (Belge 01 §13).</summary>
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(250);

    /// <summary>"Eklenme tarihi" filtresinin gün seçenekleri; 0 hepsi.</summary>
    private static readonly int[] AddedDays = [0, 7, 30, 365];

    private readonly IWorkspace _workspace;
    private readonly LibraryService _library;
    private readonly PlaybackService _playback;
    private readonly IntegrityService _integrity;
    private readonly ImportService _import;
    private readonly DemoWorkspaceService _demo;
    private readonly WorkspaceData _data;
    private readonly ListeningInsights _insights;
    private readonly DemoResetFlow _demoReset;
    private readonly PreferencesService _preferences;
    private readonly SongActions _actions;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;
    private readonly TimeProvider _clock;
    private CancellationTokenSource? _pendingSearch;
    private string _appliedSearch = "";
    private SongQuery _filters = new();
    private int _addedDays;
    private bool _isRefreshing;

    public LibraryViewModel(
        IWorkspace workspace,
        LibraryService library,
        PlaybackService playback,
        IntegrityService integrity,
        ImportService import,
        DemoWorkspaceService demo,
        WorkspaceData data,
        ListeningInsights insights,
        ListeningHistory history,
        DemoResetFlow demoReset,
        PreferencesService preferences,
        SongActions actions,
        DialogService dialogs,
        NotificationService notifications,
        NavigationService navigation,
        LocalizationService localization,
        TimeProvider clock)
    {
        _workspace = workspace;
        _library = library;
        _playback = playback;
        _integrity = integrity;
        _import = import;
        _demo = demo;
        _data = data;
        _insights = insights;
        _demoReset = demoReset;
        _preferences = preferences;
        _actions = actions;
        _dialogs = dialogs;
        _notifications = notifications;
        _navigation = navigation;
        _localization = localization;
        _clock = clock;
        List = new SongListViewModel(actions, localization) { View = View };
        List.PropertyChanged += (_, _) => NotifySelectionChanged();

        _library.Changed += (_, _) => Refresh();
        history.Changed += (_, _) =>
        {
            if (View.Sort == SongSort.Plays)
            {
                Refresh();
            }
        };
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose()
    {
        _pendingSearch?.Cancel();
        _localization.LanguageChanged -= OnLanguageChanged;
        List.Dispose();
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    public SongListViewModel List { get; }

    public IReadOnlyList<SongRow> Songs => List.Songs;

    [ObservableProperty]
    public partial IReadOnlyList<ArtistFilter> ArtistFilters { get; private set; } = [];

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    public SongRow? SelectedSong => List.SelectedSong;

    public bool HasSelection => List.HasSelection;

    public bool HasOneSelected => HasSelection && !List.HasManySelected;

    public string? SelectionHint => HasSelection ? null : _localization["Library_SelectFirst"];

    public string? PlayHint => SelectionHint ?? (List.CanPlaySelected ? null : SelectedSong?.Hint);

    public ArtistFilter? SelectedArtistFilter
    {
        get => ArtistFilters.FirstOrDefault(filter => filter.ArtistId == _filters.ArtistId);
        set
        {
            if (value is not null)
            {
                SetFilter(_filters with { ArtistId = value.ArtistId });
            }
        }
    }

    public IReadOnlyList<Choice<Guid?>> AlbumFilters { get; private set; } = [];

    public Choice<Guid?>? SelectedAlbum
    {
        get => AlbumFilters.FirstOrDefault(choice => choice.Value == _filters.AlbumId);
        set
        {
            if (value is not null)
            {
                SetFilter(_filters with { AlbumId = value.Value });
            }
        }
    }

    /// <summary>Yalnız en az bir şarkıda kullanılan türler.</summary>
    public IReadOnlyList<Choice<Guid?>> GenreFilters { get; private set; } = [];

    public Choice<Guid?>? SelectedGenre
    {
        get => GenreFilters.FirstOrDefault(choice => choice.Value == _filters.GenreId);
        set
        {
            if (value is not null)
            {
                SetFilter(_filters with { GenreId = value.Value });
            }
        }
    }

    public bool OnlyFavorites
    {
        get => _filters.OnlyFavorites;
        set => SetFilter(_filters with { OnlyFavorites = value });
    }

    public IReadOnlyList<Choice<DurationRange>> DurationFilters => Choices<DurationRange>("Duration");

    public Choice<DurationRange>? SelectedDuration
    {
        get => DurationFilters.First(choice => choice.Value == _filters.Duration);
        set
        {
            if (value is not null)
            {
                SetFilter(_filters with { Duration = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<AlbumMembership>> MembershipFilters => Choices<AlbumMembership>("Membership");

    public Choice<AlbumMembership>? SelectedMembership
    {
        get => MembershipFilters.First(choice => choice.Value == _filters.Membership);
        set
        {
            if (value is not null)
            {
                SetFilter(_filters with { Membership = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<int>> AddedFilters => [.. AddedDays.Select(days => new Choice<int>(days, _localization[$"Added_{days}"]))];

    public Choice<int>? SelectedAdded
    {
        get => AddedFilters.First(choice => choice.Value == _addedDays);
        set
        {
            if (value is not null && !_isRefreshing && value.Value != _addedDays)
            {
                _addedDays = value.Value;
                SetFilter(_filters with { AddedAfter = _addedDays == 0 ? null : _clock.GetUtcNow().AddDays(-_addedDays) });
            }
        }
    }

    /// <summary>Filtreler düğmesinin yanında yazan, etkin filtre sayısı.</summary>
    public int MoreFilterCount => new[]
    {
        _filters.ArtistId is not null, _filters.AlbumId is not null, _filters.GenreId is not null, _filters.OnlyFavorites, _filters.AddedAfter is not null,
        _filters.Duration != DurationRange.All, _filters.Membership != AlbumMembership.All,
    }.Count(isActive => isActive);

    public string FilterText => MoreFilterCount == 0 ? _localization["Library_Filters"] : $"{_localization["Library_Filters"]} ({MoreFilterCount})";

    public bool HasActiveFilter => _appliedSearch.Length > 0 || _filters != new SongQuery();

    public IReadOnlyList<Choice<SongSort>> Sorts => Choices<SongSort>("Sort");

    public Choice<SongSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == View.Sort);
        set
        {
            if (value is not null)
            {
                SetView(View with { Sort = value.Value, IsReversed = value.Value == View.Sort && View.IsReversed });
            }
        }
    }

    public bool IsReversed
    {
        get => View.IsReversed;
        set => SetView(View with { IsReversed = value });
    }

    public bool IsCustomSort => View.Sort == SongSort.Custom;

    public IReadOnlyList<Choice<SongLayout>> Layouts => Choices<SongLayout>("Layout");

    public Choice<SongLayout>? SelectedLayout
    {
        get => Layouts.First(choice => choice.Value == View.Layout);
        set
        {
            if (value is not null)
            {
                SetView(View with { Layout = value.Value });
            }
        }
    }

    public IReadOnlyList<Choice<SongGrouping>> Groupings => Choices<SongGrouping>("Grouping");

    public Choice<SongGrouping>? SelectedGrouping
    {
        get => Groupings.First(choice => choice.Value == View.Grouping);
        set
        {
            if (value is not null)
            {
                SetView(View with { Grouping = value.Value });
            }
        }
    }

    public bool ShowsAlbum
    {
        get => View.ShowsAlbum;
        set => SetView(View with { ShowsAlbum = value });
    }

    public bool ShowsGenres
    {
        get => View.ShowsGenres;
        set => SetView(View with { ShowsGenres = value });
    }

    public bool ShowsReleaseDate
    {
        get => View.ShowsReleaseDate;
        set => SetView(View with { ShowsReleaseDate = value });
    }

    public bool ShowsAddedAt
    {
        get => View.ShowsAddedAt;
        set => SetView(View with { ShowsAddedAt = value });
    }

    public bool IsReady => !IsLoading && _library.State == LibraryState.Ready;

    public bool HasProblem => !IsLoading && _library.State != LibraryState.Ready;

    public bool IsLibraryEmpty => IsReady && _library.Current.Songs.Count == 0;

    public bool HasNoResults => IsReady && !IsLibraryEmpty && Songs.Count == 0;

    public string CountText => HasActiveFilter
        ? _localization.Format("Library_CountFiltered", Songs.Count, _library.Current.Songs.Count)
        : _localization.Format("Library_Count", Songs.Count);

    public string ProblemTitle => _localization[$"Problem_{ProblemName}Title"];

    public string ProblemText => _localization[$"Problem_{ProblemName}Text"];

    public bool CanResetCorruptLibrary => _library.State == LibraryState.Corrupt && _workspace.IsDemo;

    public bool CanStartEmpty => _library.State == LibraryState.Corrupt && !_workspace.IsDemo;

    public bool CanRestorePrevious => _library.PreviousVersion is not null;

    public string RestorePreviousText =>
        _localization.Format("Problem_RestorePrevious", _library.PreviousVersion?.Songs.Count ?? 0);

    private LibraryViewSettings View => _preferences.Current.LibraryView;

    private string ProblemName => _library.State switch
    {
        LibraryState.Corrupt => "Corrupt",
        LibraryState.NewerVersion => "Newer",
        _ => "Unavailable",
    };

    /// <summary>Açılışta bir kez çağrılır: JSON dosyasını okur, gerekirse ilk demo verisini oluşturur.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        Refresh();
        var report = _workspace.IsDemo ? await _demo.OpenAsync() : await _library.LoadAsync();
        IsLoading = false;
        Refresh();
        await _data.LoadAsync();
        await _playback.LoadAsync();
        await _import.LoadAsync();

        var messages = new List<string>();
        if (report.ExpiredItems > 0)
        {
            messages.Add(_localization.Format("Message_Expired", report.ExpiredItems));
        }

        if (report.ReassignedSongs > 0)
        {
            messages.Add(_localization.Format("Message_Reassigned", report.ReassignedSongs));
        }

        if (_import.State == ImportState.Paused)
        {
            messages.Add(_localization["Import_InterruptedNotice"]);
        }

        // Tam kontrol sürerken de kütüphane kullanılabilir.
        if (messages.Count > 0)
        {
            _notifications.ShowInfo(string.Join(" ", messages));
        }

        if (_data.DamagedMonths > 0)
        {
            _notifications.ShowError(_localization.Format("History_Damaged", _data.DamagedMonths), isImportant: true);
        }

        var findings = await _integrity.StartAsync(report);
        var repaired = findings.Count(finding => finding.ChangedData() && finding.Problem != IntegrityProblem.MissingArtist);
        if (_integrity.History.OpenProblems.Count > 0)
        {
            _notifications.ShowError(_localization["Integrity_Attention"], isImportant: true);
        }
        else if (repaired > 0)
        {
            _notifications.ShowInfo(string.Join(" ", messages.Append(_localization.Format("Integrity_Repaired", repaired))));
        }
    }

    /// <summary>
    /// "Şarkı Ekle" İçe Aktar sayfasını açar. Elle, dosyasız kayıt oluşturma kaldırıldı (karar: 18.12.2026); şarkılar
    /// müzik dosyasıyla birlikte içe aktarılır.
    /// </summary>
    [RelayCommand(CanExecute = nameof(IsReady))]
    private void Add() => _navigation.NavigateTo(AppPage.Import);

    [RelayCommand]
    private void ClearFilters()
    {
        _filters = new();
        _addedDays = 0;
        SearchText = "";
        ApplySearch();
    }

    /// <summary>Başka sayfadan gelinince yalnız bu türün şarkılarını gösterir; önceki arama ve filtreler kalkar.</summary>
    public void ShowGenre(Guid genreId)
    {
        (_filters, _addedDays) = (new() { GenreId = genreId }, 0);
        SearchText = "";
        ApplySearch();
    }

    /// <summary>Şarkının satırına gider; arama veya filtre onu gizliyorsa kaldırılır.</summary>
    public void Reveal(Guid songId)
    {
        if (Songs.All(song => song.Id != songId))
        {
            ClearFilters();
        }

        List.Reveal(songId);
    }

    [RelayCommand]
    private Task ResetOrderAsync() => _library.ArrangeAsync(LibraryEntity.Song, []);

    [RelayCommand]
    private Task ResetDemoAsync() => _demoReset.RunAsync();

    /// <summary>Önceki sürüm de yoksa son çare. Okunamayan dosyaların kopyası saklanır.</summary>
    [RelayCommand]
    private async Task StartEmptyAsync()
    {
        if (!await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_StartEmptyTitle"],
            _localization["Confirm_StartEmptyText"],
            _localization["Problem_StartEmpty"])))
        {
            return;
        }

        var result = await _library.ReplaceAllAsync(LibraryData.Empty);
        if (!result.Succeeded)
        {
            _notifications.ShowError(_localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
    }

    [RelayCommand]
    private async Task RestorePreviousAsync()
    {
        var result = await _library.RestorePreviousVersionAsync();
        if (result.Succeeded)
        {
            _notifications.ShowInfo(_localization["Message_PreviousRestored"]);
        }
        else
        {
            _notifications.ShowError(_localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
    }

    partial void OnSearchTextChanged(string? value) => _ = SearchAfterDelayAsync();

    private async Task SearchAfterDelayAsync()
    {
        _pendingSearch?.Cancel();
        var pending = _pendingSearch = new CancellationTokenSource();
        try
        {
            await Task.Delay(SearchDelay, pending.Token);
            ApplySearch();
        }
        catch (OperationCanceledException)
        {
            // Kullanıcı yazmayı sürdürdü; yalnız son metin aranır.
        }
    }

    private void ApplySearch()
    {
        _pendingSearch?.Cancel();
        _appliedSearch = (SearchText ?? "").Trim();
        Refresh();
    }

    private void SetFilter(SongQuery filters)
    {
        if (!_isRefreshing && filters != _filters)
        {
            _filters = filters;
            Refresh();
        }
    }

    private void SetView(LibraryViewSettings view)
    {
        if (!_isRefreshing && view != View)
        {
            var isReordered = (view.Sort, view.IsReversed, view.Grouping) != (View.Sort, View.IsReversed, View.Grouping);
            _ = _preferences.UpdateAsync(current => current with { LibraryView = view });
            Refresh();
            if (isReordered)
            {
                List.ShowFromTop();
            }
        }
    }

    /// <summary>
    /// Özel sıra yalnız bütün şarkılar görünürken değiştirilebilir; filtreli listede "nereye" belirsiz kalırdı.
    /// </summary>
    private async Task ArrangeAsync(IReadOnlyList<SongRow> songs) =>
        await _library.ArrangeAsync(LibraryEntity.Song, [.. songs.Select(song => song.Id)]);

    private IReadOnlyList<Choice<T>> Choices<T>(string prefix)
        where T : struct, Enum =>
        [.. Enum.GetValues<T>().Select(value => new Choice<T>(value, _localization[$"{prefix}_{value}"]))];

    private void Refresh()
    {
        // Liste yenilenirken denetimler seçimi geçici olarak boşaltır; bu, kullanıcı seçimi sayılmaz.
        _isRefreshing = true;
        try
        {
            var library = _library.Current;
            var index = LibraryIndex.Of(library);
            var artists = LibraryQueries.ArtistsWithSongs(library);
            RemoveMissingFilters(index, artists);
            ArtistFilters =
            [
                new ArtistFilter(null, _localization["Library_AllArtists"]),
                .. artists.Select(summary => new ArtistFilter(
                    summary.Artist.Id, $"{_localization.NameOf(summary.Artist)} ({summary.SongCount})")),
            ];
            AlbumFilters =
            [
                new(null, _localization["Library_AllAlbums"]),
                .. library.Albums.OrderBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
                    .Select(album => new Choice<Guid?>(album.Id, album.Title)),
            ];
            GenreFilters =
            [
                new(null, _localization["Library_AllGenres"]),
                .. library.SongGenres.Select(relation => relation.GenreId).Distinct().Select(id => index.Genres[id])
                    .Select(genre => new Choice<Guid?>(genre.Id, _localization.NameOf(genre)))
                    .OrderBy(choice => choice.Label, StringComparer.CurrentCultureIgnoreCase),
            ];

            var details = new SongDetails(library, _workspace.Artwork, _localization);
            var songs = LibraryQueries.FindSongs(library, _filters with { Title = _appliedSearch }, View.Sort, View.IsReversed, _insights.PlaysOf);
            List.View = View;
            List.Context = new SongListContext { Source = new(QueueSourceKind.Library), Arrange = IsCustomSort && !HasActiveFilter && !IsReversed ? ArrangeAsync : null };
            List.Show(songs.Select(details.ToRow), View.Grouping switch
            {
                SongGrouping.Artist => song => song.Artist,
                SongGrouping.Album => song => song.HasAlbum ? song.Album : _localization["Library_Singles"],
                _ => null,
            });

            // Boş ad, bütün hesaplanan özelliklerin yeniden okunmasını ister. Açılır kutular bu sırada eski seçimi
            // geri yazabildiği için bildirim de korumanın içindedir.
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _isRefreshing = false;
        }

        AddCommand.NotifyCanExecuteChanged();
    }

    /// <summary>Silinen sanatçı, albüm veya türün filtresi açık kalıp listeyi boş göstermesin.</summary>
    private void RemoveMissingFilters(LibraryIndex index, IReadOnlyList<ArtistSummary> artists) => _filters = _filters with
    {
        ArtistId = artists.Any(summary => summary.Artist.Id == _filters.ArtistId) ? _filters.ArtistId : null,
        AlbumId = _filters.AlbumId is { } album && index.Albums.ContainsKey(album) ? album : null,
        GenreId = _filters.GenreId is { } genre && index.Genres.ContainsKey(genre) ? genre : null,
    };

    private void NotifySelectionChanged()
    {
        foreach (var name in (string[])
            [nameof(SelectedSong), nameof(HasSelection), nameof(HasOneSelected), nameof(SelectionHint), nameof(PlayHint)])
        {
            OnPropertyChanged(name);
        }
    }
}
