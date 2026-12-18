using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Söz satırı. Aktif satır büyük beyaz, komşuları gri-beyaz, diğerleri siyahtır (Belge 04 §11).</summary>
public sealed partial class LyricsRow(LyricsLine line) : ObservableObject
{
    public TimeSpan? Start { get; } = line.Start;

    public string Text { get; } = line.DisplayText;

    public bool CanSeek => Start is not null;

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>Çalan satırdan önce gelen, söylenmiş satır; gri yazılır (karar: 18.12.2026).</summary>
    [ObservableProperty]
    public partial bool IsSung { get; set; }

    /// <summary>Zamanı eşlenmemiş söz: etkin satır olmadığı için bütün satırlar aynı, açık renkte okunur.</summary>
    [ObservableProperty]
    public partial bool IsPlain { get; set; }

    /// <summary>
    /// Satırın görünürlüğü: aktif satıra uzaklaştıkça azalır (karar: 18.12.2026). Aktif ve komşu satırlar tamdır.
    /// </summary>
    [ObservableProperty]
    public partial double Fade { get; set; } = 1;
}

/// <summary>Oynatıcıdaki şarkının sözleri; sağ panel ve tam ekran aynı durumu gösterir.</summary>
public sealed partial class LyricsViewModel : ObservableObject, IDisposable
{
    private readonly LibraryService _library;
    private readonly LyricsService _lyrics;
    private readonly LyricsActions _actions;
    private readonly PlaybackService _playback;
    private readonly PreferencesService _preferences;
    private readonly IWorkspace _workspace;
    private readonly LocalizationService _localization;
    private readonly DispatcherTimer _timer;
    private (Guid? SongId, Guid? TextId) _shown;
    private LyricsText _text = LyricsText.Empty;
    private int _watchers;
    private bool _isRefreshing;

    public LyricsViewModel(
        LibraryService library, LyricsService lyrics, LyricsActions actions, PlaybackService playback,
        PreferencesService preferences, IWorkspace workspace, LocalizationService localization)
    {
        _library = library;
        _lyrics = lyrics;
        _actions = actions;
        _playback = playback;
        _preferences = preferences;
        _workspace = workspace;
        _localization = localization;
        _library.Changed += OnChanged;
        _playback.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
        _preferences.Changed += OnPreferencesChanged;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => Follow());
        _timer.Stop();
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<LyricsRow> Lines { get; private set; } = [];

    /// <summary>Söylenen satır; yoksa -1.</summary>
    [ObservableProperty]
    public partial int ActiveIndex { get; private set; } = -1;

    /// <summary>Kullanıcı elle kaydırınca durur.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReturn))]
    public partial bool IsFollowing { get; private set; } = true;

    public bool CanReturn => !IsFollowing && _text.IsSynced;

    public bool HasSong => SongId is not null;

    public bool HasLyrics => Version is not null && !IsUnreadable;

    public bool IsEmpty => HasSong && Version is null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLyrics))]
    public partial bool IsUnreadable { get; private set; }

    public bool ReducesMotion => _preferences.Current.ReduceMotion;

    public ArtworkSource? Artwork => SongId is { } id ? ArtworkSource.From(_workspace.Artwork, Index.Songs[id].ArtworkId) : null;

    /// <summary>
    /// Sürüm kutusunun seçenekleri. Liste yalnız içeriği değişince yenilenir: oynatıcı her ilerlediğinde yeni liste
    /// verilseydi kutu seçimi kaybeder, kullanıcının seçtiği sürüm uygulanmazdı (hata: 18.12.2026).
    /// </summary>
    public IReadOnlyList<Choice<Guid>> Versions { get; private set; } = [];

    public bool HasManyVersions => Versions.Count > 1;

    public string Description => Version?.Description ?? "";

    public Choice<Guid>? SelectedVersion
    {
        get => Versions.FirstOrDefault(choice => choice.Value == Version?.Id);
        set
        {
            if (value is not null && !_isRefreshing && value.Value != Version?.Id)
            {
                _ = _actions.SelectAsync(value.Value);
            }
        }
    }

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    private Guid? SongId => _playback.CurrentSong?.Song.Id;

    private LyricsVersion? Version => SongId is { } id ? Index.ActiveLyricsOf(id) : null;

    public void Dispose()
    {
        _timer.Stop();
        _library.Changed -= OnChanged;
        _playback.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
        _preferences.Changed -= OnPreferencesChanged;
    }

    /// <summary>"Hareketi azalt" değişince söz geçişleri hemen açılır veya kapanır.</summary>
    private void OnPreferencesChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(ReducesMotion));

    /// <summary>Görünmeyen sözler için zaman izlenmez.</summary>
    public void Watch(bool isVisible)
    {
        _watchers += isVisible ? 1 : -1;
        UpdateTimer();
        Follow();
    }

    public void StopFollowing() => IsFollowing = !_text.IsSynced;

    /// <summary>Testler zamanlayıcıyı beklemeden ilerletir.</summary>
    public void Follow()
    {
        var active = _text.ActiveLineAt(_playback.Position);
        if (active == ActiveIndex)
        {
            return;
        }

        for (var i = 0; i < Lines.Count; i++)
        {
            Lines[i].IsActive = i == active;
            Lines[i].IsPlain = !_text.IsSynced;
            Lines[i].IsSung = _text.IsSynced && i < active;
            Lines[i].Fade = _text.IsSynced ? FadeAt(Distance(i, active)) : 1;
        }

        ActiveIndex = active;
    }

    [RelayCommand]
    private void ReturnToActive()
    {
        IsFollowing = true;
        OnPropertyChanged(nameof(ActiveIndex));
    }

    [RelayCommand]
    private void Seek(LyricsRow row)
    {
        if (row.Start is { } start)
        {
            _playback.Seek(start);
            IsFollowing = true;
            Follow();
        }
    }

    [RelayCommand]
    private Task AddAsync() => SongId is { } id ? _actions.EditAsync(id, version: null) : Task.CompletedTask;

    [RelayCommand]
    private Task EditAsync() => SongId is { } id ? _actions.EditAsync(id, Version) : Task.CompletedTask;

    [RelayCommand]
    private Task DeleteAsync() => Version is { } version ? _actions.DeleteAsync(version) : Task.CompletedTask;

    [RelayCommand]
    private Task ExportAsync() => Version is { } version ? _actions.ExportAsync(version) : Task.CompletedTask;

    /// <summary>Aktif satırdan uzaklığa göre görünürlük; en uzak satırlar bile okunur kalır.</summary>
    private static double FadeAt(int distance) => distance switch
    {
        <= 1 => 1,
        2 => 0.8,
        3 => 0.62,
        _ => 0.45,
    };

    /// <summary>Aktif satırla arasındaki dolu satır sayısı (satırın kendisi dahil); boş kıta satırları sayılmaz.</summary>
    private int Distance(int index, int active)
    {
        var (from, to) = index > active ? (Math.Max(active, -1) + 1, index) : (index, active - 1);
        var count = 0;
        for (var i = from; i <= to; i++)
        {
            count += Lines[i].Text.Length > 0 ? 1 : 0;
        }

        return Math.Max(count, index == active ? 0 : 1);
    }

    private string Describe(LyricsVersion version) =>
        version.Language.Length > 0 ? $"{_actions.NameOf(version)} · {version.Language}" : _actions.NameOf(version);

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        UpdateTimer();
        var wanted = (SongId, Version?.TextId);
        if (wanted != _shown)
        {
            // Aynı şarkının sürümü değişince kullanıcının kaydırdığı yer korunmaz; metin farklıdır.
            _shown = wanted;
            _ = LoadAsync(Version);
        }

        _isRefreshing = true;
        IReadOnlyList<Choice<Guid>> versions = SongId is { } id
            ? [.. Index.LyricsOf(id).Select(version => new Choice<Guid>(version.Id, Describe(version)))]
            : [];
        if (!versions.SequenceEqual(Versions))
        {
            Versions = versions;
        }

        OnPropertyChanged(string.Empty);
        _isRefreshing = false;
    }

    private async Task LoadAsync(LyricsVersion? version)
    {
        var text = version is null ? LyricsText.Empty : await _lyrics.ReadAsync(version);
        if (version?.TextId != _shown.TextId)
        {
            return;
        }

        IsUnreadable = text is null;
        _text = text ?? LyricsText.Empty;
        ActiveIndex = -2;
        IsFollowing = true;
        Lines = [.. _text.Lines.Select(line => new LyricsRow(line))];
        Follow();
    }

    private void UpdateTimer()
    {
        var isNeeded = _watchers > 0 && _playback.IsActive && Version?.IsSynced == true;
        if (isNeeded != _timer.IsEnabled)
        {
            _timer.IsEnabled = isNeeded;
        }
    }
}
