using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Playback;
using Mulip.Application.Workspaces;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Nedeniyle birlikte önerilen şarkı.</summary>
public sealed record SuggestionRow(SongRow Song, string Reason);

public sealed record GenreNode(Guid Id, string Name, bool IsExcluded);

/// <summary>Halkadaki iki tür arasındaki bağ; uçlar düğüm sırasıdır.</summary>
public sealed record GenreLine(int From, int To, double Strength, bool IsManual);

public sealed record GenreGraph(IReadOnlyList<GenreNode> Nodes, IReadOnlyList<GenreLine> Lines, Guid? SelectedId);

/// <summary>Seçili türün başka bir türe bağı.</summary>
public sealed partial class GenreLinkRow(Guid genreId, string name, MixViewModel owner) : ObservableObject
{
    private bool _isShowing;

    public Guid GenreId { get; } = genreId;

    public string Name { get; } = name;

    /// <summary>0–100.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PercentText))]
    public partial double Strength { get; set; }

    /// <summary>Kullanıcı değiştirdi; yerleşik değere döndürülebilir.</summary>
    [ObservableProperty]
    public partial bool IsManual { get; private set; }

    public string PercentText => owner.Percent(Strength / 100);

    /// <summary>Kayıtlı değeri gösterir; yeniden kaydetmez.</summary>
    public void Show(double strength, bool isManual)
    {
        _isShowing = true;
        (Strength, IsManual) = (Math.Round(strength * 100), isManual);
        _isShowing = false;
    }

    partial void OnStrengthChanged(double value)
    {
        if (!_isShowing)
        {
            IsManual = true;
            owner.ChangeLink(this);
        }
    }

    [RelayCommand]
    private Task ResetAsync() => owner.ResetLinkAsync(this);
}

/// <summary>Smart Mix: başlatma, Kişisel Keşif ve tür ilişkileri (Belge 01 §10).</summary>
public sealed partial class MixViewModel : LibraryPageViewModel
{
    /// <summary>Bir seferde kuyruğa giren şarkı.</summary>
    public const int MixLength = 100;
    private const int SuggestionCount = 12;

    /// <summary>Halkada okunabilir kalan en çok tür; gerisi yalnız listeden seçilir.</summary>
    private const int MaxNodes = 32;

    /// <summary>Daha zayıf bağlar çizilmez.</summary>
    private const double MinLine = 0.25;
    private static readonly TimeSpan SaveDelay = TimeSpan.FromMilliseconds(300);

    private readonly MixService _mix;
    private readonly ListeningHistory _history;
    private readonly PlaybackService _playback;
    private readonly IWorkspace _workspace;
    private readonly SongActions _songs;
    private readonly NotificationService _notifications;
    private CancellationTokenSource? _pendingLink;
    private CancellationTokenSource? _pendingDiscovery;
    private GenreLinkRow? _editing;
    private Guid? _selectedId;
    private Guid? _linksOf;

    public MixViewModel(
        LibraryService library, LocalizationService localization, MixService mix, ListeningHistory history, PlaybackService playback,
        IWorkspace workspace, SongActions songs, NotificationService notifications)
        : base(library, localization)
    {
        _mix = mix;
        _history = history;
        _playback = playback;
        _workspace = workspace;
        _songs = songs;
        _notifications = notifications;
        _mix.Changed += OnMixChanged;
        _history.Changed += OnMixChanged;
    }

    [ObservableProperty]
    public partial IReadOnlyList<SuggestionRow> Suggestions { get; private set; } = [];

    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>Neden öneri olmadığı: henüz dinleme yok veya hepsi zaten dinlendi.</summary>
    public string NoSuggestionsText => Localization[_mix.Profile.HasTaste ? "Mix_NothingNew" : "Mix_NoTaste"];

    /// <summary>Keşif payı (0–50).</summary>
    public double Discovery
    {
        get;
        set
        {
            var rounded = Math.Round(value);
            if (rounded == field)
            {
                return;
            }

            field = rounded;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DiscoveryText));
            if (!IsRefreshing)
            {
                _ = LaterAsync(ref _pendingDiscovery, () => _mix.SetDiscoveryAsync((int)rounded));
            }
        }
    }

    public string DiscoveryText => Percent(Discovery / 100);

    /// <summary>Kütüphanede kullanılan türler.</summary>
    public IReadOnlyList<Choice<Guid>> Genres { get; private set; } = [];

    public bool HasGenres => Genres.Count > 1;

    public Choice<Guid>? SelectedGenre
    {
        get => Genres.FirstOrDefault(choice => choice.Value == _selectedId);
        set
        {
            if (value is not null && !IsRefreshing)
            {
                Select(value.Value);
            }
        }
    }

    public bool IsSelectedExcluded
    {
        get => _selectedId is { } id && _mix.Settings.Excluded.Any(item => item.GenreId == id);
        set
        {
            if (_selectedId is { } id && !IsRefreshing && value != IsSelectedExcluded)
            {
                _ = SaveAsync(() => _mix.SetExcludedAsync(id, value));
            }
        }
    }

    [ObservableProperty]
    public partial GenreGraph? Graph { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<GenreLinkRow> Links { get; private set; } = [];

    public override void Dispose()
    {
        _mix.Changed -= OnMixChanged;
        _history.Changed -= OnMixChanged;
        base.Dispose();
    }

    public string Percent(double share) => share.ToString("P0", Localization.Culture);

    /// <summary>Kaydırıcı sürüklenirken her adım değil, durduğu yer kaydedilir.</summary>
    public void ChangeLink(GenreLinkRow row)
    {
        if (_selectedId is not { } genre)
        {
            return;
        }

        if (_editing is { } previous && previous != row)
        {
            // Başka bağa geçildi; öncekinin bekleyen kaydı kaybolmasın.
            _pendingLink?.Cancel();
            _ = SaveAsync(() => _mix.SetLinkAsync(genre, previous.GenreId, previous.Strength / 100));
        }

        _editing = row;
        _ = LaterAsync(ref _pendingLink, () =>
        {
            _editing = null;
            return _mix.SetLinkAsync(genre, row.GenreId, row.Strength / 100);
        });
    }

    public Task ResetLinkAsync(GenreLinkRow row)
    {
        _pendingLink?.Cancel();
        _editing = null;
        return _selectedId is { } genre ? SaveAsync(() => _mix.ResetLinkAsync(genre, row.GenreId)) : Task.CompletedTask;
    }

    protected override void Update()
    {
        Discovery = _mix.Settings.DiscoveryPercent;
        var details = new SongDetails(Library.Current, _workspace.Artwork, Localization);
        Suggestions = Suggestions.Keep([.. _mix.Profile.Discover(Index.Songs.Keys.Where(_playback.HasFile), SuggestionCount).Select(choice =>
            new SuggestionRow(details.ToRow(LibraryQueries.FindSong(Library.Current, choice.SongId)!), choice.Reason.Describe(Localization, Index)))]);
        UpdateGenres();
    }

    [RelayCommand]
    private void Select(Guid genreId)
    {
        _selectedId = genreId;
        Refresh();
    }

    [RelayCommand]
    private void Start()
    {
        if (_playback.StartMix([.. Index.Songs.Keys], MixLength))
        {
            _notifications.ShowInfo(Localization.Format("Mix_Started", _playback.Queue.Items.Count));
        }
        else
        {
            _notifications.ShowWarning(Localization["Mix_NothingToPlay"]);
        }
    }

    [RelayCommand]
    private void PlaySuggestion(SuggestionRow row) => _songs.Play([.. Suggestions.Select(item => item.Song.Id)], row.Song.Id, new(Core.Playback.QueueSourceKind.Mix));

    [RelayCommand]
    private void EnqueueSuggestion(SuggestionRow row) => _songs.Enqueue([row.Song]);

    [RelayCommand]
    private async Task HideSuggestionAsync(SuggestionRow row)
    {
        if (await SaveAsync(() => _mix.HideAsync(row.Song.Id)))
        {
            var id = row.Song.Id;
            await Library.AddOutsideStepAsync(LibraryOperation.HideSuggestion, 1, () => _mix.UnhideAsync(id), () => _mix.HideAsync(id));
            _notifications.ShowUndo(Localization.Format("Mix_Hidden", row.Song.Title));
        }
    }

    [RelayCommand]
    private async Task ResetAsync()
    {
        var before = _mix.Settings;
        if (await SaveAsync(_mix.ResetAsync))
        {
            await Library.AddOutsideStepAsync(LibraryOperation.ResetMix, 1, () => _mix.UndoResetAsync(before), () =>
            {
                before = _mix.Settings;
                return _mix.ResetAsync();
            });
            _notifications.ShowUndo(Localization["Mix_ResetDone"]);
        }
    }

    private void UpdateGenres()
    {
        var counts = Library.Current.SongGenres.Where(relation => Index.Songs.ContainsKey(relation.SongId) && Index.Genres.ContainsKey(relation.GenreId))
            .GroupBy(relation => relation.GenreId).ToDictionary(group => group.Key, group => group.Count());
        foreach (var chosen in _mix.Settings.Links.SelectMany(link => new[] { link.GenreA, link.GenreB })
            .Concat(_mix.Settings.Excluded.Select(item => item.GenreId)).Where(Index.Genres.ContainsKey))
        {
            counts.TryAdd(chosen, 0);
        }

        IReadOnlyList<Choice<Guid>> genres = [.. counts.Keys.Select(id => new Choice<Guid>(id, Localization.NameOf(Index.Genres[id])))
            .OrderBy(choice => choice.Label, StringComparer.CurrentCultureIgnoreCase)];

        Genres = Genres.Keep(genres);

        if (_selectedId is not { } selected || !counts.ContainsKey(selected))
        {
            _selectedId = counts.Count == 0 ? null : counts.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).First().Key;
        }

        var profile = _mix.Profile;
        var excluded = _mix.Settings.Excluded.Select(item => item.GenreId).ToHashSet();
        var manual = _mix.Settings.Links.Select(link => GenreMap.Key(link.GenreA, link.GenreB)).ToHashSet();
        var shown = counts.OrderByDescending(pair => pair.Key == _selectedId).ThenByDescending(pair => pair.Value)
            .Take(MaxNodes).Select(pair => pair.Key).ToHashSet();
        var nodes = Genres.Where(choice => shown.Contains(choice.Value))
            .Select(choice => new GenreNode(choice.Value, choice.Label, excluded.Contains(choice.Value))).ToList();
        var lines = new List<GenreLine>();
        for (var from = 0; from < nodes.Count; from++)
        {
            for (var to = from + 1; to < nodes.Count; to++)
            {
                var isManual = manual.Contains(GenreMap.Key(nodes[from].Id, nodes[to].Id));
                var strength = profile.Similarity(nodes[from].Id, nodes[to].Id);
                if (strength >= MinLine || (isManual && strength > 0))
                {
                    lines.Add(new GenreLine(from, to, strength, isManual));
                }
            }
        }

        Graph = new GenreGraph(nodes, lines, _selectedId);
        ShowLinks(profile, manual);
    }

    /// <summary>Aynı tür seçiliyken satırlar yeniden kurulmaz; sürüklenen kaydırıcı elden kaçmaz.</summary>
    private void ShowLinks(MixProfile profile, HashSet<(Guid, Guid)> manual)
    {
        if (_selectedId is not { } selected)
        {
            Links = [];
            return;
        }

        var others = Genres.Where(choice => choice.Value != selected).ToList();
        if (_linksOf != selected || !others.Select(choice => (choice.Value, choice.Label)).ToHashSet().SetEquals(Links.Select(row => (row.GenreId, row.Name))))
        {
            _linksOf = selected;
            _editing = null;
            Links = [.. others.OrderByDescending(choice => profile.Similarity(selected, choice.Value))
                .Select(choice => new GenreLinkRow(choice.Value, choice.Label, this))];
        }

        foreach (var row in Links.Where(row => row != _editing))
        {
            row.Show(profile.Similarity(selected, row.GenreId), manual.Contains(GenreMap.Key(selected, row.GenreId)));
        }
    }

    private Task LaterAsync(ref CancellationTokenSource? pending, Func<Task<bool>> save)
    {
        pending?.Cancel();
        pending = new CancellationTokenSource();
        return RunLaterAsync(save, pending.Token);
    }

    private async Task RunLaterAsync(Func<Task<bool>> save, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(SaveDelay, cancellationToken);
            await SaveAsync(save);
        }
        catch (OperationCanceledException)
        {
            // Yerine daha yeni bir değer geldi.
        }
    }

    private async Task<bool> SaveAsync(Func<Task<bool>> change)
    {
        var isSaved = await change();
        if (!isSaved)
        {
            _notifications.ShowError(Localization["Error_SaveFailed"], isImportant: true);
            RefreshIfActive();
        }

        return isSaved;
    }

    private void OnMixChanged(object? sender, EventArgs e) => RefreshIfActive();
}
