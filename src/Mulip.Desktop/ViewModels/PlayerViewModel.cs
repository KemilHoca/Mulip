using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Mix;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Kuyruk listesindeki satır. Aynı şarkı iki kez bulunabildiği için sıranın kendi kimliğini taşır.</summary>
public sealed partial class QueueRow(Guid id, string title, string artist, string duration, string? reason = null) : ObservableObject
{
    public Guid Id { get; } = id;

    public string Title { get; } = title;

    public string Artist { get; } = artist;

    public string Duration { get; } = duration;

    /// <summary>Smart Mix'in bu şarkıyı seçme nedeni.</summary>
    public string? Reason { get; } = reason;

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }
}

/// <summary>Alt oynatıcı, sağ panel ve tam ekranın ortak durumu. Kuralları <see cref="PlaybackService"/> uygular.</summary>
public sealed partial class PlayerViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromMilliseconds(250);

    private readonly PlaybackService _playback;
    private readonly LibraryService _library;
    private readonly IWorkspace _workspace;
    private readonly SongActions _songs;
    private readonly PreferencesService _preferences;
    private readonly NotificationService _notifications;
    private readonly DialogService _dialogs;
    private readonly LocalizationService _localization;
    private readonly TimeProvider _clock;
    private readonly DispatcherTimer _timer;
    private (LibraryData Library, Guid? SongId, string Language) _shownSong;
    private readonly MixService _mix;
    private (LibraryData Library, string Language, object? Reasons) _shownQueue;

    public PlayerViewModel(
        PlaybackService playback,
        LibraryService library,
        IWorkspace workspace,
        SongActions songs,
        PreferencesService preferences,
        NotificationService notifications,
        DialogService dialogs,
        LocalizationService localization,
        TimeProvider clock,
        LyricsViewModel lyrics,
        VideoPlayerViewModel video,
        CanvasViewModel canvas,
        MixService mix)
    {
        _mix = mix;
        Lyrics = lyrics;
        Video = video;
        Canvas = canvas;
        _playback = playback;
        _library = library;
        _workspace = workspace;
        _songs = songs;
        _preferences = preferences;
        _notifications = notifications;
        _dialogs = dialogs;
        _localization = localization;
        _clock = clock;

        _playback.Changed += OnPlaybackChanged;
        _playback.ProblemOccurred += OnProblemOccurred;
        _preferences.Changed += OnPreferencesChanged;
        _localization.LanguageChanged += OnPlaybackChanged;
        _timer = new DispatcherTimer(RefreshInterval, DispatcherPriority.Normal, (_, _) => Tick());
        _timer.Start();
    }

    /// <summary>Çalan veya çalınmayı bekleyen şarkı.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSong))]
    public partial SongRow? Song { get; private set; }

    public bool HasSong => Song is not null;

    /// <summary>
    /// Çalan şarkı en başta, ardından sıradakiler. Çalınan ve atlanan şarkılar burada görünmez ama kuyrukta durur; "önceki"
    /// ile geri gelirler (özellik turu 2, 7. madde).
    /// </summary>
    [ObservableProperty]
    public partial ObservableCollection<QueueRow> Queue { get; private set; } = [];

    /// <summary>"Hepsini tekrarla" açıkken, bu turda çalınıp listeden çıkan şarkıların yeniden geleceği söylenir.</summary>
    public string? QueueRepeatText => _playback.Queue.Repeat == RepeatMode.All && PlayedCount > 0
        ? _localization.Format("Player_QueueRepeats", PlayedCount)
        : null;

    /// <summary>Kuyrukta çalan şarkıdan önce duranlar.</summary>
    private int PlayedCount => Math.Max(0, _playback.Queue.Items.ToList().FindIndex(item => item.Id == _playback.Queue.CurrentId));

    public bool HasQueue => Queue.Count > 0;

    public string QueueCountText => _localization.Format("Player_QueueCount", Queue.Count);

    /// <summary>Çalan şarkının geldiği yerin adı (özellik turu 2, 6. madde); bilinmiyorsa veya silindiyse boştur.</summary>
    public string? SourceName => _playback.Queue is not { Source: { } source } queue || queue.Current()?.IsAdded == true
        ? null
        : source.NameIn(LibraryIndex.Of(_library.Current), _localization);

    public bool HasSource => HasSong && SourceName is not null;

    /// <summary>Kuyruğun kurulduğu liste; o listenin kartında hoparlör görünür.</summary>
    public QueueSource? PlayingSource => _playback.Queue.Source;

    /// <summary>Şarkı bir listeden gelmedi, kuyruğa elle eklendi.</summary>
    public bool IsAddedByHand => _playback.Queue.Current()?.IsAdded == true;

    /// <summary>Kaynağın sayfası açılmalı; sayfaları kabuk bilir.</summary>
    public event EventHandler? SourceRequested;

    [RelayCommand]
    private void OpenSource() => SourceRequested?.Invoke(this, EventArgs.Empty);

    public bool IsPlaying => _playback.IsActive;

    public string PlayText => _localization[IsPlaying ? "Player_Pause" : "Player_Play"];

    [ObservableProperty]
    public partial double PositionSeconds { get; private set; }

    [ObservableProperty]
    public partial double DurationSeconds { get; private set; } = 1;

    [ObservableProperty]
    public partial string PositionText { get; private set; } = "0:00";

    [ObservableProperty]
    public partial string DurationText { get; private set; } = "0:00";

    public int Volume
    {
        get => _playback.IsMuted ? 0 : _playback.Volume;
        set
        {
            if (value != Volume)
            {
                _playback.SetVolume(value);
            }
        }
    }

    public bool IsMuted => Volume == 0;

    public string MuteText => _localization[_playback.IsMuted ? "Player_Unmute" : "Player_Mute"];

    public bool IsShuffled => _playback.Queue.IsShuffled;

    public bool IsSmart => _playback.Queue.Mode == ShuffleMode.Smart;

    /// <summary>Rastgele karıştırma açık; kuyrukta "Yeniden karıştır" görünür.</summary>
    public bool IsRandom => _playback.Queue.Mode == ShuffleMode.Random;

    public string ShuffleText => _localization[$"Player_Shuffle{_playback.Queue.Mode}"];

    public bool IsRepeating => _playback.Queue.Repeat != RepeatMode.Off;

    public bool IsRepeatingOne => _playback.Queue.Repeat == RepeatMode.One;

    public string RepeatText => _localization[$"Player_Repeat{_playback.Queue.Repeat}"];

    public bool HasSleepTimer => _playback.SleepTimer is not null;

    public string SleepText => _playback.SleepTimer switch
    {
        null => _localization["Player_Sleep"],
        { EndsAt: { } endsAt } => _localization.Format("Player_SleepAt", endsAt.ToLocalTime().ToString("t")),
        _ => _localization["Player_SleepAtEnd"],
    };

    public string FavoriteText => _localization[Song?.IsFavorite == true ? "Favorite_Remove" : "Favorite_Add"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullScreen))]
    public partial bool IsFullScreen { get; private set; }

    /// <summary>Tam ekran görünümünün içeriği; kapalıyken görünüm hiç oluşturulmaz.</summary>
    public PlayerViewModel? FullScreen => IsFullScreen ? this : null;

    /// <summary>Tam ekranda kuyruk (solda) ve sözler (sağda) ayrı ayrı veya birlikte açılır (karar: 18.12.2026).</summary>
    [ObservableProperty]
    public partial bool IsFullScreenQueueOpen { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullScreenLyrics))]
    public partial bool IsFullScreenLyricsOpen { get; private set; }

    public LyricsViewModel Lyrics { get; }

    public VideoPlayerViewModel Video { get; }

    public CanvasViewModel Canvas { get; }

    /// <summary>Kapalıyken görünüm oluşturulmaz; zaman boşuna izlenmez.</summary>
    public LyricsViewModel? FullScreenLyrics => IsFullScreenLyricsOpen ? Lyrics : null;

    public NotificationService Notifications => _notifications;

    public ArtworkSource? BackgroundArtwork => _preferences.Current.UsesArtworkBackground ? Song?.Artwork : null;

    public bool ReducesMotion => _preferences.Current.ReduceMotion;

    /// <summary>Tam ekran oynatıcı bütün ekranı mı, yalnız pencereyi mi kaplar.</summary>
    public bool UsesWholeScreen => _preferences.Current.UsesWholeScreen;

    public bool HidesPointer => _preferences.Current.HidesPointer;

    public void Dispose()
    {
        _timer.Stop();
        _playback.Changed -= OnPlaybackChanged;
        _playback.ProblemOccurred -= OnProblemOccurred;
        _preferences.Changed -= OnPreferencesChanged;
        _localization.LanguageChanged -= OnPlaybackChanged;
    }

    /// <summary>Testler zamanlayıcıyı beklemeden ilerletir.</summary>
    public void Tick()
    {
        _playback.Tick();
        RefreshPosition();
    }

    /// <summary>Medya tuşları ve sistemin medya kutusu.</summary>
    public void Handle(MediaCommand command)
    {
        switch (command)
        {
            case MediaCommand.Play:
                _playback.Resume();
                break;
            case MediaCommand.Pause:
                _playback.Pause();
                break;
            case MediaCommand.Next:
                _playback.Next();
                break;
            case MediaCommand.Previous when HasSong:
                _playback.Previous();
                break;
        }
    }

    public void ChangeVolume(int change) => _playback.SetVolume(Volume + change);

    [RelayCommand(CanExecute = nameof(HasSong))]
    private void TogglePlay() => _playback.TogglePlay();

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private void Next() => _playback.Next();

    [RelayCommand(CanExecute = nameof(HasSong))]
    private void Previous() => _playback.Previous();

    [RelayCommand]
    private void ToggleMute() => _playback.ToggleMute();

    [RelayCommand]
    private void CycleShuffle() => _playback.CycleShuffle();

    /// <summary>Çalan şarkı ve elle eklenenler yerinde kalır, gerisi yeniden seçilir.</summary>
    [RelayCommand]
    private void RebuildMix() => _playback.RebuildMix();

    [RelayCommand]
    private void Reshuffle() => _playback.Reshuffle();

    [RelayCommand]
    private void CycleRepeat() => _playback.CycleRepeat();

    [RelayCommand]
    private void Seek(double seconds)
    {
        _playback.Seek(TimeSpan.FromSeconds(seconds));
        RefreshPosition();
    }

    /// <summary>Klavyeyle ileri veya geri sarar.</summary>
    public void SeekBy(double seconds)
    {
        if (HasSong)
        {
            Seek(Math.Clamp(_playback.Position.TotalSeconds + seconds, 0, DurationSeconds));
        }
    }

    partial void OnIsFullScreenChanged(bool value) => Canvas.Show(value);

    [RelayCommand]
    private Task AddVideoAsync() => Song is { } song ? _songs.Videos.AddAsync([song.Id]) : Task.CompletedTask;

    [RelayCommand]
    private void PlayQueueItem(QueueRow row) => _playback.PlayItem(row.Id);

    [RelayCommand]
    private void RemoveQueueItem(QueueRow row)
    {
        Queue.Remove(row);
        _playback.RemoveFromQueue(row.Id);
    }

    [RelayCommand]
    private void ClearQueue() => _playback.ClearQueue();

    /// <summary>
    /// Satır önce ekranda yerinde kaydırılır; liste yeniden kurulsaydı sürüklenen satır elden kaçardı. Çalan şarkı hep en
    /// başta kalır: kendisi taşınmaz, önüne de şarkı konmaz.
    /// </summary>
    /// <returns>Satırın yeni yeri.</returns>
    public int MoveQueueItem(int index, int targetIndex)
    {
        var row = Queue[index];
        var target = Queue[0].IsCurrent ? Math.Max(1, targetIndex) : targetIndex;
        if (row.IsCurrent || target == index)
        {
            return index;
        }

        var played = PlayedCount;
        Queue.Move(index, target);
        _playback.MoveInQueue(row.Id, played + target);
        return target;
    }

    [RelayCommand]
    private void SleepAfter(string minutes) => _playback.SetSleepTimer(
        new SleepTimer(_clock.GetUtcNow().AddMinutes(int.Parse(minutes, CultureInfo.InvariantCulture))));

    [RelayCommand]
    private void SleepAtEndOfTrack() => _playback.SetSleepTimer(SleepTimer.AtEndOfTrack);

    [RelayCommand]
    private void CancelSleep() => _playback.SetSleepTimer(null);

    [RelayCommand]
    private async Task SleepCustomAsync()
    {
        var dialog = new SleepTimerViewModel(_localization, _clock);
        if (await _dialogs.ShowAsync(dialog))
        {
            _playback.SetSleepTimer(new SleepTimer(dialog.EndsAt));
        }
    }

    [RelayCommand(CanExecute = nameof(HasSong))]
    private Task ToggleFavoriteAsync() => _songs.SetFavoriteAsync(LibraryEntity.Song, [Song!.Id], !Song.IsFavorite);

    [RelayCommand(CanExecute = nameof(HasSong))]
    private void OpenArtist()
    {
        IsFullScreen = false;
        _songs.OpenArtist(Song!.Id);
    }

    /// <summary>Çalan şarkının sayfasını açar.</summary>
    [RelayCommand(CanExecute = nameof(HasSong))]
    private void OpenSong()
    {
        IsFullScreen = false;
        _songs.OpenSong(Song!.Id);
    }

    [RelayCommand(CanExecute = nameof(HasSong))]
    private void EnterFullScreen() => IsFullScreen = true;

    [RelayCommand]
    private void LeaveFullScreen() => IsFullScreen = false;

    [RelayCommand]
    private void ToggleFullScreenQueue() => IsFullScreenQueueOpen = !IsFullScreenQueueOpen;

    [RelayCommand]
    private void ToggleFullScreenLyrics() => IsFullScreenLyricsOpen = !IsFullScreenLyricsOpen;

    private bool CanGoNext() => _playback.HasNext;

    private void OnPlaybackChanged(object? sender, EventArgs e)
    {
        var library = _library.Current;
        var current = _playback.CurrentSong;
        var language = _localization.Language.ToString();
        if (!ReferenceEquals(_shownSong.Library, library) || (_shownSong.SongId, _shownSong.Language) != (current?.Song.Id, language))
        {
            _shownSong = (library, current?.Song.Id, language);
            Song = current is null ? null : new SongDetails(library, _workspace.Artwork, _localization).ToRow(current);
        }

        RefreshQueue(library, language);
        RefreshPosition();

        // Boş ad, hesaplanan bütün özelliklerin yeniden okunmasını ister.
        OnPropertyChanged(string.Empty);
        TogglePlayCommand.NotifyCanExecuteChanged();
        NextCommand.NotifyCanExecuteChanged();
        PreviousCommand.NotifyCanExecuteChanged();
        EnterFullScreenCommand.NotifyCanExecuteChanged();
        ToggleFavoriteCommand.NotifyCanExecuteChanged();
        OpenArtistCommand.NotifyCanExecuteChanged();
        OpenSongCommand.NotifyCanExecuteChanged();
        if (!HasSong)
        {
            IsFullScreen = false;
        }
    }

    private void RefreshQueue(LibraryData library, string language)
    {
        var queue = _playback.Queue;
        var reasons = IsSmart ? _mix.Reasons : null;
        if (!ReferenceEquals(_shownQueue.Library, library) || !ReferenceEquals(_shownQueue.Reasons, reasons) || _shownQueue.Language != language || !Queue.Select(row => row.Id).SequenceEqual(queue.Items.Skip(PlayedCount).Select(item => item.Id)))
        {
            _shownQueue = (library, language, reasons);
            var index = LibraryIndex.Of(library);
            var songs = LibraryQueries.FindSongs(library, new SongQuery()).ToDictionary(summary => summary.Song.Id);
            List<QueueRow> rows = [.. queue.Items.Skip(PlayedCount).Where(item => songs.ContainsKey(item.SongId)).Select(item => new QueueRow(
                item.Id,
                songs[item.SongId].Song.Title,
                _localization.NameOf(songs[item.SongId].Artist),
                songs[item.SongId].Song.Duration.ToString(),
                IsSmart && !item.IsManual ? _mix.ReasonOf(item.SongId).Describe(_localization, index) : null))];

            // Arka plandaki kayıtlar (ör. albüm ses ölçümü) görünen bilgiyi değiştirmez; liste boşuna kurulursa süren sürükleme bozulur.
            if (!rows.Select(TextsOf).SequenceEqual(Queue.Select(TextsOf)))
            {
                // Bilgisi değişmeyen satır aynı nesne kalır; görünüm yalnız gidenleri ve gelenleri hareket ettirir.
                var known = Queue.ToDictionary(row => row.Id);
                Queue = [.. rows.Select(row => known.TryGetValue(row.Id, out var old) && TextsOf(old) == TextsOf(row) ? old : row)];
            }
        }

        foreach (var row in Queue)
        {
            row.IsCurrent = row.Id == queue.CurrentId;
        }
    }

    private static (Guid, string, string, string, string?) TextsOf(QueueRow row) => (row.Id, row.Title, row.Artist, row.Duration, row.Reason);

    private void RefreshPosition()
    {
        var (position, duration) = (_playback.Position, _playback.Duration);
        DurationSeconds = Math.Max(1, duration.TotalSeconds);
        PositionSeconds = position.TotalSeconds;
        PositionText = Format(position);
        DurationText = Format(duration);
    }

    private static string Format(TimeSpan time) => time.TotalHours >= 1
        ? time.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture)
        : time.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(BackgroundArtwork));
        OnPropertyChanged(nameof(ReducesMotion));
    }

    private void OnProblemOccurred(object? sender, PlaybackProblem problem) =>
        _notifications.ShowError(_localization[$"Playback_{problem}"]);
}
