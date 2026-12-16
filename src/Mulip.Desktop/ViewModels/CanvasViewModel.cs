using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record CanvasRow(Guid Id, string Title, bool IsActive);

/// <summary>
/// Tam ekrandaki Canvas. Müzik duraklasa da döner; tam ekrandan çıkınca durur, dönünce aynı kareden sürer (Belge 04 §10.3).
/// </summary>
public sealed partial class CanvasViewModel : ObservableObject, IDisposable
{
    private const int MaxFrameSide = 1920;

    private readonly LibraryService _library;
    private readonly PlaybackService _playback;
    private readonly PreferencesService _preferences;
    private readonly IWorkspace _workspace;
    private readonly IVideoPlayerFactory _players;
    private readonly VideoActions _actions;
    private readonly LocalizationService _localization;
    private Guid? _openId;
    private bool _isVisible;
    private bool _isPlayedByHand;

    public CanvasViewModel(
        LibraryService library, PlaybackService playback, PreferencesService preferences, IWorkspace workspace,
        IVideoPlayerFactory players, VideoActions actions, LocalizationService localization)
    {
        _library = library;
        _playback = playback;
        _preferences = preferences;
        _workspace = workspace;
        _players = players;
        _actions = actions;
        _localization = localization;
        _library.Changed += OnChanged;
        _playback.Changed += OnChanged;
        _preferences.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCanvas), nameof(FrontSession), nameof(BackSession), nameof(IsInFrontNow))]
    public partial VideoSession? Session { get; private set; }

    public bool HasCanvas => Session is not null;

    /// <summary>Canvas önde, kapak arkada.</summary>
    public bool IsInFront
    {
        get => _preferences.Current.IsCanvasInFront;
        set => Update(value != IsInFront, current => current with { IsCanvasInFront = value });
    }

    /// <summary>Kapalıysa Canvas hiç oynatılmaz; kapak gösterilir.</summary>
    public bool IsEnabled
    {
        get => _preferences.Current.UsesCanvas;
        set => Update(value != IsEnabled, current => current with { UsesCanvas = value });
    }

    public bool IsInFrontNow => HasCanvas && IsInFront;

    public VideoSession? FrontSession => IsInFront ? Session : null;

    public VideoSession? BackSession => IsInFront ? null : Session;

    /// <summary>Azaltılmış harekette ilk kare durur; kullanıcı isterse oynatır.</summary>
    public bool CanPlayByHand => HasCanvas && _preferences.Current.ReduceMotion && !_isPlayedByHand;

    public IReadOnlyList<CanvasRow> Canvases => SongId is { } id
        ? [.. Index.CanvasesOf(id).Select((canvas, i) => new CanvasRow(
            canvas.Id, _localization.Format("Canvas_Number", i + 1), canvas.Id == Index.ActiveCanvasOf(id)?.Id))]
        : [];

    public bool HasAny => Canvases.Count > 0;

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    private Guid? SongId => _playback.CurrentSong?.Song.Id;

    public void Dispose()
    {
        _library.Changed -= OnChanged;
        _playback.Changed -= OnChanged;
        _preferences.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
        Session?.Dispose();
        Session = null;
    }

    /// <summary>Tam ekran açıldı veya kapandı.</summary>
    public void Show(bool isVisible)
    {
        _isVisible = isVisible;
        Refresh();
    }

    [RelayCommand]
    private Task AddAsync() => SongId is { } id ? _actions.AddCanvasAsync(id) : Task.CompletedTask;

    [RelayCommand]
    private Task SelectAsync(CanvasRow row) => _actions.SelectCanvasAsync(row.Id);

    [RelayCommand]
    private Task DeleteAsync(CanvasRow row) => _actions.DeleteCanvasAsync(row.Id);

    [RelayCommand]
    private void PlayByHand()
    {
        _isPlayedByHand = true;
        Refresh();
    }

    private void Update(bool isChanged, Func<Core.Preferences.AppPreferences, Core.Preferences.AppPreferences> change)
    {
        if (isChanged)
        {
            _ = _preferences.UpdateAsync(change);
        }
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var canvas = IsEnabled && SongId is { } id ? Index.ActiveCanvasOf(id) : null;
        if (canvas?.Id != _openId)
        {
            // Şarkı veya seçim değişti: eskisi durur, yenisi baştan başlar.
            Session?.Dispose();
            (Session, _openId, _isPlayedByHand) = (null, null, false);
        }

        // Süreç yalnız tam ekran ilk açıldığında başlar.
        if (canvas is not null && _openId is null && _isVisible
            && _workspace.Videos?.PathOf(ManagedFileKind.Canvas, canvas.Id) is { } path && File.Exists(path))
        {
            _openId = canvas.Id;
            Session = new VideoSession(_players.Open(new VideoRequest(path, canvas.Info, IsLoop: true), MaxFrameSide, MaxFrameSide));
        }

        if (Session is { } session)
        {
            var shouldPlay = _isVisible && (!_preferences.Current.ReduceMotion || _isPlayedByHand);
            if (shouldPlay != (session.State is VideoPlayerState.Playing or VideoPlayerState.Loading))
            {
                if (shouldPlay)
                {
                    session.Play();
                }
                else
                {
                    session.Pause();
                }
            }
        }

        OnPropertyChanged(string.Empty);
    }
}

/// <summary>Seçilen videodan 3–10 saniyelik bölüm; ön izleme aynı bölümü döndürür.</summary>
public sealed partial class CanvasFormViewModel : DialogViewModel, IDisposable
{
    private readonly Guid _songId;
    private readonly string _path;
    private readonly VideoInfo _info;
    private readonly VideoImportService _import;
    private readonly LocalizationService _localization;
    private readonly DispatcherTimer _timer;
    private readonly CancellationTokenSource _cancellation = new();

    public CanvasFormViewModel(
        Guid songId, string path, VideoInfo info, VideoImportService import, IVideoPlayerFactory players, LocalizationService localization)
        : base(localization["Canvas_FormTitle"])
    {
        _songId = songId;
        _path = path;
        _info = info;
        _import = import;
        _localization = localization;
        Length = Math.Min(MaxLength, 8);
        Preview = new VideoSession(players.Open(new VideoRequest(path, info with { HasAudio = false }), 640, 360));
        Preview.Play();
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(100), DispatcherPriority.Normal, (_, _) => Loop());
        _timer.Start();
    }

    public VideoSession Preview { get; }

    public double MinLength => Math.Min(SongCanvas.MinLength.TotalSeconds, _info.Duration.TotalSeconds);

    public double MaxLength => Math.Min(SongCanvas.MaxLength.TotalSeconds, _info.Duration.TotalSeconds);

    public double MaxStart => Math.Max(0, _info.Duration.TotalSeconds - Length);

    public bool CanMove => _info.Duration > SongCanvas.MinLength + TimeSpan.FromMilliseconds(100);

    /// <summary>Bölümün başlangıcı (saniye).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeText))]
    public partial double Start { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RangeText), nameof(MaxStart))]
    public partial double Length { get; set; }

    public string RangeText => _localization.Format("Canvas_Range", Start, Start + Length, Length);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsSaving { get; private set; }

    [ObservableProperty]
    public partial double Progress { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public void Dispose()
    {
        _timer.Stop();
        _cancellation.Cancel();
        Preview.Dispose();
    }

    partial void OnStartChanged(double value) => Preview?.Seek(TimeSpan.FromSeconds(value));

    partial void OnLengthChanged(double value)
    {
        if (Start > MaxStart)
        {
            Start = MaxStart;
        }
    }

    private bool CanSave() => !IsSaving;

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        (IsSaving, Error, Progress) = (true, null, 0);
        Preview.Pause();
        try
        {
            var clip = new VideoClip(TimeSpan.FromSeconds(Start), TimeSpan.FromSeconds(Length));
            var result = await _import.AddCanvasAsync(
                _songId, _path, clip, new Progress<double>(value => Progress = value * 100),
                error => Error = _localization.DescribeVideoError(error), _cancellation.Token);
            if (result is { Succeeded: true })
            {
                Close(accepted: true);
            }
            else if (result is not null)
            {
                Error = _localization[$"Error_{result.Error}"];
            }
        }
        catch (OperationCanceledException)
        {
            // Kutu kapatıldı; yarım dosya silindi.
        }
        finally
        {
            IsSaving = false;
        }
    }

    private void Loop()
    {
        if (IsSaving)
        {
            return;
        }

        if (Preview.State == VideoPlayerState.Ended || Preview.Position.TotalSeconds >= Start + Length)
        {
            Preview.Seek(TimeSpan.FromSeconds(Start));
            Preview.Play();
        }
    }
}
