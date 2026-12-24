using System.Globalization;
using System.Text.RegularExpressions;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public enum VideoMode
{
    /// <summary>Sayfanın yerinde, uygulama içinde.</summary>
    Inline,
    FullScreen,

    /// <summary>Diğer pencerelerin üstünde duran küçük pencere (PiP).</summary>
    PictureInPicture,
}

/// <summary>Notun bir parçası. Zaman ise tıklanabilir.</summary>
public sealed record NotePart(string Text, TimeSpan? Time)
{
    public bool IsTime => Time is not null;
}

/// <summary>Şarkıya bağlı video; panelde ve menüde açılır.</summary>
public sealed record SongVideoRow(Guid VideoId, Guid SongId, string Title, string Duration);

/// <summary>
/// Açık video. Açılınca müzik duraklar; kapanınca yalnız önceden çalıyorsa sürer (Belge 01 §12.1). Mod değişince aynı
/// oturum devam eder.
/// </summary>
public sealed partial class VideoPlayerViewModel : ObservableObject, IDisposable
{
    /// <summary>Saklanan dosya tam çözünürlükte kalır; yalnız ekrana verilen kare sınırlanır.</summary>
    private const int MaxFrameWidth = 2560;
    private const int MaxFrameHeight = 1440;

    private readonly LibraryService _library;
    private readonly PlaybackService _playback;
    private readonly PreferencesService _preferences;
    private readonly IWorkspace _workspace;
    private readonly IVideoPlayerFactory _players;
    private readonly NotificationService _notifications;
    private readonly LibraryRunner _runner;
    private readonly LocalizationService _localization;
    private readonly DispatcherTimer _timer;
    private bool _resumesMusic;
    private Guid _videoId;

    public VideoPlayerViewModel(
        LibraryService library, PlaybackService playback, PreferencesService preferences, IWorkspace workspace,
        IVideoPlayerFactory players, NotificationService notifications, LibraryRunner runner, LocalizationService localization)
    {
        _library = library;
        _playback = playback;
        _preferences = preferences;
        _workspace = workspace;
        _players = players;
        _notifications = notifications;
        _runner = runner;
        _localization = localization;
        _library.Changed += OnLibraryChanged;
        _playback.Changed += OnPlaybackChanged;
        _localization.LanguageChanged += OnLibraryChanged;
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) => Tick());
        _timer.Stop();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOpen), nameof(Inline), nameof(FullScreen), nameof(PictureInPicture), nameof(IsFullScreen))]
    public partial VideoSession? Session { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Inline), nameof(FullScreen), nameof(PictureInPicture), nameof(IsFullScreen), nameof(HasNotePanel))]
    public partial VideoMode Mode { get; private set; }

    public bool IsOpen => Session is not null;

    // Her modun görünümü yalnız kendi sırasında oluşturulur.
    public VideoPlayerViewModel? Inline => IsOpen && Mode == VideoMode.Inline ? this : null;

    public VideoPlayerViewModel? FullScreen => IsFullScreen ? this : null;

    public VideoPlayerViewModel? PictureInPicture => IsOpen && Mode == VideoMode.PictureInPicture ? this : null;

    public bool IsFullScreen => IsOpen && Mode == VideoMode.FullScreen;

    public string Title => Index.Videos.GetValueOrDefault(_videoId)?.Title ?? "";

    public string Description => Index.Videos.GetValueOrDefault(_videoId)?.Description ?? "";

    /// <summary>Videonun açıldığı şarkının adı; Videolar sayfasından açıldıysa boş.</summary>
    public string SongTitle => Relation is { } relation ? Index.Songs[relation.SongId].Title : "";

    public bool HasNotePanel => Relation is not null && Mode == VideoMode.Inline;

    public IReadOnlyList<NotePart> NoteParts => field = (field ?? []).Keep(SplitNote(Relation?.Note ?? ""));

    public bool HasNote => Relation?.Note.Length > 0;

    [ObservableProperty]
    public partial bool IsEditingNote { get; private set; }

    [ObservableProperty]
    public partial string? NoteText { get; set; }

    [ObservableProperty]
    public partial double PositionSeconds { get; private set; }

    [ObservableProperty]
    public partial double DurationSeconds { get; private set; } = 1;

    public string PositionText => Format(PositionSeconds);

    public string DurationText => Format(DurationSeconds);

    public bool IsPlaying => Session?.State is VideoPlayerState.Playing or VideoPlayerState.Loading;

    public string PlayText => _localization[IsPlaying ? "Player_Pause" : "Player_Play"];

    public int Volume
    {
        get;
        set
        {
            if (SetProperty(ref field, Math.Clamp(value, 0, 100)))
            {
                IsMuted = false;
                ApplyVolume();
            }
        }
    } = 80;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MuteText))]
    public partial bool IsMuted { get; private set; }

    public string MuteText => _localization[IsMuted ? "Player_Unmute" : "Player_Mute"];

    /// <summary>Oynatıcıdaki şarkıya bağlı videolar.</summary>
    public IReadOnlyList<SongVideoRow> SongVideos => field = (field ?? []).Keep(_playback.CurrentSong is { } song ? VideosOf(song.Song.Id) : []);

    public bool HasSongVideos => SongVideos.Count > 0;

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    private SongVideo? Relation { get; set; }

    public void Dispose()
    {
        _library.Changed -= OnLibraryChanged;
        _playback.Changed -= OnPlaybackChanged;
        _localization.LanguageChanged -= OnLibraryChanged;
        _timer.Stop();
        Session?.Dispose();
        Session = null;
    }

    public IReadOnlyList<SongVideoRow> VideosOf(Guid songId) =>
    [
        .. Index.VideosOfSong(songId).Select(relation => Index.Videos[relation.VideoId])
            .Select(video => new SongVideoRow(video.Id, songId, video.Title, Format(video.Info.Duration.TotalSeconds))),
    ];

    /// <param name="songId">Notu gösterilecek şarkı; Videolar sayfasından açılınca boştur.</param>
    public void Open(Guid videoId, Guid? songId)
    {
        if (_workspace.Videos is not { } store || !Index.Videos.TryGetValue(videoId, out var video))
        {
            return;
        }

        var path = store.PathOf(ManagedFileKind.Video, videoId);
        if (!File.Exists(path))
        {
            _notifications.ShowError(_localization["Video_FileMissing"]);
            return;
        }

        // Başka video açıkken yenisi gelirse müzik ilk duraklatıldığı durumu hatırlar.
        var wasOpen = IsOpen;
        Session?.Dispose();
        if (!wasOpen)
        {
            _resumesMusic = _playback.IsActive;
            (Volume, IsMuted) = (_preferences.Current.VideoVolume, _preferences.Current.IsVideoMuted);
        }

        _playback.Pause();
        _videoId = videoId;
        Relation = Index.VideosOfSong(songId ?? Guid.Empty).FirstOrDefault(relation => relation.VideoId == videoId);
        IsEditingNote = false;
        DurationSeconds = Math.Max(0.1, video.Info.Duration.TotalSeconds);
        PositionSeconds = 0;
        Session = new VideoSession(_players.Open(new VideoRequest(path, video.Info), MaxFrameWidth, MaxFrameHeight));
        if (!wasOpen)
        {
            Mode = VideoMode.Inline;
        }

        ApplyVolume();
        Session.Play();
        _timer.Start();
        Refresh();
    }

    /// <summary>Medya tuşları, video açıkken videoyu yönetir.</summary>
    public void Handle(MediaCommand command)
    {
        if (command == MediaCommand.Pause || (command == MediaCommand.Play && IsPlaying))
        {
            Pause();
        }
        else if (command == MediaCommand.Play)
        {
            Session?.Play();
            Refresh();
        }
    }

    public void Pause()
    {
        Session?.Pause();
        Refresh();
    }

    /// <summary>Başka sayfaya geçilince video küçük pencerede sürer; sayfayı örtmez.</summary>
    public void OnPageChanged()
    {
        if (Inline is not null)
        {
            Mode = VideoMode.PictureInPicture;
        }
    }

    public void Tick()
    {
        if (Session is not { } session)
        {
            return;
        }

        if (!session.Update())
        {
            _notifications.ShowError(_localization["Playback_DeviceLost"]);
        }

        if (session.State == VideoPlayerState.Failed)
        {
            Close();
            _notifications.ShowError(_localization["Video_CannotPlay"]);
            return;
        }

        PositionSeconds = session.Position.TotalSeconds;
        Refresh();
    }

    [RelayCommand]
    private void TogglePlay()
    {
        if (IsPlaying)
        {
            Pause();
            return;
        }

        _playback.Pause();
        Session?.Play();
        Refresh();
    }

    [RelayCommand]
    private void Seek(double seconds)
    {
        Session?.Seek(TimeSpan.FromSeconds(seconds));
        PositionSeconds = seconds;
        Refresh();
    }

    /// <summary>Klavyeyle ileri veya geri sarar.</summary>
    public void SeekBy(double seconds) => Seek(Math.Clamp(PositionSeconds + seconds, 0, DurationSeconds));

    /// <summary>Nottaki zamana gider ve oynatır; bitiş sınırı oluşturmaz.</summary>
    [RelayCommand]
    private void OpenTime(NotePart part)
    {
        if (part.Time is { } time)
        {
            Seek(Math.Min(time.TotalSeconds, DurationSeconds));
            _playback.Pause();
            Session?.Play();
            Refresh();
        }
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
        ApplyVolume();
    }

    [RelayCommand]
    private void ToggleFullScreen() => Mode = Mode == VideoMode.FullScreen ? VideoMode.Inline : VideoMode.FullScreen;

    [RelayCommand]
    private void TogglePictureInPicture() =>
        Mode = Mode == VideoMode.PictureInPicture ? VideoMode.Inline : VideoMode.PictureInPicture;

    [RelayCommand]
    private void OpenSongVideo(SongVideoRow row) => Open(row.VideoId, row.SongId);

    [RelayCommand]
    private void EditNote()
    {
        NoteText = Relation?.Note ?? "";
        IsEditingNote = true;
    }

    [RelayCommand]
    private void CancelNote() => IsEditingNote = false;

    /// <summary>Videonun o anki zamanını nota ekler.</summary>
    [RelayCommand]
    private void InsertTime() => NoteText = $"{NoteText?.TrimEnd()}\n{Format(PositionSeconds)} ".TrimStart('\n');

    [RelayCommand]
    private async Task SaveNoteAsync()
    {
        if (Relation is { } relation && await _runner.RunAsync(
            () => _library.SetVideoNoteAsync(relation.Id, NoteText ?? ""), _ => _localization["Message_VideoNoteSaved"]))
        {
            IsEditingNote = false;
        }
    }

    [RelayCommand]
    private void Close()
    {
        if (Session is not { } session)
        {
            return;
        }

        _timer.Stop();
        session.Dispose();
        Session = null;
        Mode = VideoMode.Inline;
        Relation = null;
        if ((_preferences.Current.VideoVolume, _preferences.Current.IsVideoMuted) != (Volume, IsMuted))
        {
            _ = _preferences.UpdateAsync(current => current with { VideoVolume = Volume, IsVideoMuted = IsMuted });
        }

        if (_resumesMusic)
        {
            _resumesMusic = false;
            _playback.Resume();
        }

        Refresh();
    }

    /// <summary>Nottaki <c>1:23</c> biçimindeki zamanları ayırır.</summary>
    public static IReadOnlyList<NotePart> SplitNote(string note)
    {
        var parts = new List<NotePart>();
        var position = 0;
        foreach (Match match in NoteTime().Matches(note))
        {
            if (!LrcFormat.TryParseTime(match.Value, out var time))
            {
                continue;
            }

            if (match.Index > position)
            {
                parts.Add(new NotePart(note[position..match.Index], null));
            }

            parts.Add(new NotePart(match.Value, time));
            position = match.Index + match.Length;
        }

        if (position < note.Length)
        {
            parts.Add(new NotePart(note[position..], null));
        }

        return parts;
    }

    private static string Format(double seconds)
    {
        var time = TimeSpan.FromSeconds(Math.Floor(seconds));
        return time.ToString(time.TotalHours >= 1 ? @"h\:mm\:ss" : @"m\:ss", CultureInfo.InvariantCulture);
    }

    private void ApplyVolume() => Session?.SetVolume(Volume, IsMuted);

    private void OnPlaybackChanged(object? sender, EventArgs e)
    {
        // Kullanıcı video oynarken müziği başlattıysa iki ses üst üste gelmez; seçim onundur.
        if (IsPlaying && _playback.IsActive)
        {
            _resumesMusic = false;
            Session?.Pause();
        }

        Refresh();
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        if (IsOpen)
        {
            if (!Index.Videos.ContainsKey(_videoId))
            {
                Close();
                return;
            }

            Relation = Index.SongsOfVideo(_videoId).FirstOrDefault(relation => relation.Id == Relation?.Id);
        }

        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(NoteParts));
        OnPropertyChanged(nameof(HasNote));
        Refresh();
    }

    private void Refresh()
    {
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(PlayText));
        OnPropertyChanged(nameof(MuteText));
        OnPropertyChanged(nameof(PositionText));
        OnPropertyChanged(nameof(DurationText));
        OnPropertyChanged(nameof(SongVideos));
        OnPropertyChanged(nameof(HasSongVideos));
        OnPropertyChanged(nameof(HasNotePanel));
        OnPropertyChanged(nameof(SongTitle));
    }

    partial void OnSessionChanged(VideoSession? value)
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Description));
        OnPropertyChanged(nameof(NoteParts));
        OnPropertyChanged(nameof(HasNote));
    }

    [GeneratedRegex(@"(?<![\d:])(?:\d{1,2}:)?\d{1,3}:[0-5]\d(?:\.\d{1,3})?(?![\d:])")]
    private static partial Regex NoteTime();
}
