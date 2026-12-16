using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Demo;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary><paramref name="ArtistId"/> boşsa "Tüm sanatçılar" seçeneğidir.</summary>
public sealed record ArtistFilter(Guid? ArtistId, string Label);

/// <summary>Şarkı listesi: ekleme, ayrıntı, güncelleme, silme, arama ve filtre.</summary>
public sealed partial class LibraryViewModel : PageViewModel, IDisposable
{
    /// <summary>Her tuşta değil, yazma durunca aranır (Belge 01 §13).</summary>
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(250);

    private readonly IWorkspace _workspace;
    private readonly LibraryService _library;
    private readonly PlaybackService _playback;
    private readonly IntegrityService _integrity;
    private readonly ImportService _import;
    private readonly DemoWorkspaceService _demo;
    private readonly DemoResetFlow _demoReset;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private CancellationTokenSource? _pendingSearch;
    private string _appliedSearch = "";
    private Guid? _selectedSongId;
    private Guid? _artistFilterId;
    private bool _isRefreshing;

    public LibraryViewModel(
        IWorkspace workspace,
        LibraryService library,
        PlaybackService playback,
        IntegrityService integrity,
        ImportService import,
        DemoWorkspaceService demo,
        DemoResetFlow demoReset,
        DialogService dialogs,
        NotificationService notifications,
        LocalizationService localization)
    {
        _workspace = workspace;
        _library = library;
        _playback = playback;
        _integrity = integrity;
        _import = import;
        _demo = demo;
        _demoReset = demoReset;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;

        _library.Changed += (_, _) => Refresh();
        _playback.Changed += OnPlaybackChanged;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public void Dispose()
    {
        _pendingSearch?.Cancel();
        _playback.Changed -= OnPlaybackChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    private void OnPlaybackChanged(object? sender, EventArgs e) => CurrentSongId = _playback.Queue.Current()?.SongId;

    [ObservableProperty]
    public partial IReadOnlyList<SongRow> Songs { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ArtistFilter> ArtistFilters { get; private set; } = [];

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsLoading { get; private set; } = true;

    /// <summary>
    /// Seçim satır numarasıyla değil UUID ile saklanır. Liste arama veya filtreyle değişse de aynı
    /// şarkı seçili kalır; şarkı artık görünmüyorsa seçim kalkar ve yanlış kayıt silinemez.
    /// </summary>
    public SongRow? SelectedSong
    {
        get => Songs.FirstOrDefault(row => row.Id == _selectedSongId);
        set
        {
            if (!_isRefreshing && value?.Id != _selectedSongId)
            {
                _selectedSongId = value?.Id;
                NotifySelectionChanged();
            }
        }
    }

    public bool HasSelection => SelectedSong is not null;

    /// <summary>Oynatıcıdaki şarkı; listede işaretlenir.</summary>
    [ObservableProperty]
    public partial Guid? CurrentSongId { get; private set; }

    public bool CanPlaySelected => SelectedSong?.CanPlay == true;

    public string? PlayHint => SelectionHint ?? SelectedSong?.Hint;

    public string? SelectionHint => HasSelection ? null : _localization["Library_SelectFirst"];

    public ArtistFilter? SelectedArtistFilter
    {
        get => ArtistFilters.FirstOrDefault(filter => filter.ArtistId == _artistFilterId);
        set
        {
            if (!_isRefreshing && value is not null && value.ArtistId != _artistFilterId)
            {
                _artistFilterId = value.ArtistId;
                Refresh();
            }
        }
    }

    public bool HasActiveFilter => _appliedSearch.Length > 0 || _artistFilterId is not null;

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
        await _playback.LoadAsync();
        await _import.LoadAsync();

        var messages = new List<string>();
        if (report.ExpiredSongs > 0)
        {
            messages.Add(_localization.Format("Message_Expired", report.ExpiredSongs));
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

        var findings = await _integrity.StartAsync(report);
        var repaired = findings.Count(finding => finding.ChangedData() && finding.Problem != IntegrityProblem.MissingArtist);
        if (_integrity.History.OpenProblems.Count > 0)
        {
            _notifications.ShowError(_localization["Integrity_Attention"]);
        }
        else if (repaired > 0)
        {
            _notifications.ShowInfo(string.Join(" ", messages.Append(_localization.Format("Integrity_Repaired", repaired))));
        }
    }

    /// <summary>Seçili şarkıdan başlar; kuyruk, ekranda görünen listenin sırasıyla kurulur.</summary>
    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void Play() => PlayRow(SelectedSong);

    [RelayCommand]
    private void PlayRow(SongRow? row)
    {
        if (row is not null)
        {
            _playback.PlayFrom([.. Songs.Select(song => song.Id)], row.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void PlayNext()
    {
        if (SelectedSong is { } song && _playback.PlayNext(song.Id))
        {
            _notifications.ShowInfo(_localization.Format("Message_PlayNext", song.Title));
        }
    }

    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void Enqueue()
    {
        if (SelectedSong is { } song && _playback.Enqueue(song.Id))
        {
            _notifications.ShowInfo(_localization.Format("Message_Enqueued", song.Title));
        }
    }

    [RelayCommand(CanExecute = nameof(IsReady))]
    private async Task AddAsync()
    {
        Guid? addedId = null;
        var form = new SongFormViewModel(_library.Current, edited: null, _localization, async draft =>
        {
            var result = await SaveAsync(() => _library.AddSongAsync(draft));
            addedId = result.SongId;
            return result;
        });

        if (await _dialogs.ShowAsync(form) && addedId is { } id)
        {
            Select(id);
            ShowResult("Message_Added", id);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task UpdateAsync()
    {
        if (SelectedSong is not { Id: var id } || LibraryQueries.FindSong(_library.Current, id) is not { } edited)
        {
            return;
        }

        var form = new SongFormViewModel(_library.Current, edited, _localization,
            draft => SaveAsync(() => _library.UpdateSongAsync(id, draft)));
        if (await _dialogs.ShowAsync(form))
        {
            ShowResult("Message_Updated", id);
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private async Task DeleteAsync()
    {
        // Onaylanan ve silinen kayıt aynı olsun diye satır, onaydan önce UUID'siyle birlikte alınır.
        if (SelectedSong is not { } song)
        {
            return;
        }

        var confirmed = await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_TrashTitle"],
            _localization.Format("Confirm_TrashText", song.Title, song.Artist),
            _localization["Library_Delete"]));
        if (!confirmed)
        {
            return;
        }

        var result = await SaveAsync(() => _library.MoveToTrashAsync(song.Id));
        if (result.Succeeded)
        {
            _notifications.ShowInfo(_localization.Format("Message_Trashed", song.Title));
        }
        else
        {
            _notifications.ShowError(_localization[$"Error_{result.Error}"]);
        }
    }

    [RelayCommand]
    private void ClearFilters()
    {
        _artistFilterId = null;
        SearchText = "";
        ApplySearch();
    }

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
            _notifications.ShowError(_localization[$"Error_{result.Error}"]);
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
            _notifications.ShowError(_localization[$"Error_{result.Error}"]);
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

    /// <summary>Dosya dışarıda değiştiyse güncel hâli yüklenir; işlem tekrarlanmaz, kullanıcıya bildirilir.</summary>
    private async Task<LibraryResult> SaveAsync(Func<Task<LibraryResult>> change)
    {
        var result = await change();
        if (result.Error == LibraryError.ChangedOutside)
        {
            await _library.LoadAsync();
        }

        return result;
    }

    private void Select(Guid songId)
    {
        _selectedSongId = songId;
        // Yeni şarkı etkin filtreye uymuyorsa kaybolmuş gibi görünmesin.
        if (SelectedSong is null)
        {
            ClearFilters();
            _selectedSongId = songId;
        }

        NotifySelectionChanged();
    }

    private void ShowResult(string messageKey, Guid songId)
    {
        if (LibraryQueries.FindSong(_library.Current, songId) is { } saved)
        {
            _notifications.ShowInfo(_localization.Format(messageKey, saved.Song.Title));
        }
    }

    private void Refresh()
    {
        // Liste yenilenirken denetimler seçimi geçici olarak boşaltır; bu, kullanıcı seçimi sayılmaz.
        _isRefreshing = true;
        try
        {
            var artists = LibraryQueries.ArtistsWithSongs(_library.Current);
            if (artists.All(summary => summary.Artist.Id != _artistFilterId))
            {
                _artistFilterId = null;
            }

            ArtistFilters =
            [
                new ArtistFilter(null, _localization["Library_AllArtists"]),
                .. artists.Select(summary => new ArtistFilter(
                    summary.Artist.Id, $"{_localization.NameOf(summary.Artist)} ({summary.SongCount})")),
            ];
            var details = new SongDetails(_library.Current, _workspace.Media, _localization);
            Songs = [.. LibraryQueries
                .FindSongs(_library.Current, new SongQuery(_appliedSearch, _artistFilterId))
                .Select(details.ToRow)];

            if (SelectedSong is null)
            {
                _selectedSongId = null;
            }
        }
        finally
        {
            _isRefreshing = false;
        }

        // Boş ad, bütün hesaplanan özelliklerin yeniden okunmasını ister.
        OnPropertyChanged(string.Empty);
        AddCommand.NotifyCanExecuteChanged();
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(SelectedSong));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionHint));
        OnPropertyChanged(nameof(CanPlaySelected));
        OnPropertyChanged(nameof(PlayHint));
        PlayCommand.NotifyCanExecuteChanged();
        PlayNextCommand.NotifyCanExecuteChanged();
        EnqueueCommand.NotifyCanExecuteChanged();
        UpdateCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }
}
