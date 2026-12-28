#if WINDOWS
using System.Runtime.InteropServices;
using Mulip.Application.Playback;
using Windows.Media;
using Windows.Storage;
using Windows.Storage.Streams;

namespace Mulip.Platform;

/// <summary>Windows'un medya kutusu (System Media Transport Controls).</summary>
internal sealed partial class WindowsMediaControls : ISystemMediaControls
{
    /// <summary>Windows konumu kendisi ilerletir; bundan küçük farklar yeniden bildirilmez.</summary>
    private static readonly TimeSpan PositionTolerance = TimeSpan.FromSeconds(2);

    private SystemMediaTransportControls? _controls;
    private MediaDisplay? _shown;
    private DateTimeOffset _shownAt;
    private int _artworkVersion;

    public event EventHandler<MediaCommand>? CommandReceived;

    public event EventHandler<TimeSpan>? SeekRequested;

    public void Attach(nint window)
    {
        // Kutudaki ad ve simge, verilen pencerenin kimliğinden bulunur. Asıl pencerenin kimliği görev çubuğu için ayrıdır
        // (WindowsTaskbar) ve kutuda "Bilinmeyen uygulama" yazdırır; görünmeyen ayrı pencerede kısayolun adı ve simgesi çıkar.
        var own = CreateWindow(0, "STATIC", "Mulip", 0, 0, 0, 0, 0, 0, 0, 0, 0);
        _controls = SystemMediaTransportControlsInterop.GetForWindow(own != 0 ? own : window);
        _controls.IsEnabled = false;
        _controls.IsPlayEnabled = _controls.IsPauseEnabled = _controls.IsPreviousEnabled = true;
        _controls.ButtonPressed += (_, e) =>
        {
            MediaCommand? command = e.Button switch
            {
                SystemMediaTransportControlsButton.Play => MediaCommand.Play,
                SystemMediaTransportControlsButton.Pause => MediaCommand.Pause,
                SystemMediaTransportControlsButton.Next => MediaCommand.Next,
                SystemMediaTransportControlsButton.Previous => MediaCommand.Previous,
                _ => null,
            };
            if (command is { } known)
            {
                CommandReceived?.Invoke(this, known);
            }
        };
        _controls.PlaybackPositionChangeRequested += (_, e) => SeekRequested?.Invoke(this, e.RequestedPlaybackPosition);
    }

    /// <summary>Pencere hiç gösterilmez; Mulip kapanınca Windows onu da kaldırır.</summary>
    [LibraryImport("user32.dll", EntryPoint = "CreateWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindow(
        uint extendedStyle, string type, string name, uint style, int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    public void Show(MediaDisplay? display)
    {
        if (_controls is not { } controls)
        {
            return;
        }

        var before = _shown;
        _shown = display;
        if (display is null)
        {
            if (before is not null)
            {
                _artworkVersion++;
                controls.DisplayUpdater.ClearAll();
                controls.DisplayUpdater.Update();
                controls.PlaybackStatus = MediaPlaybackStatus.Closed;
                controls.IsEnabled = false;
            }

            return;
        }

        if (before is null || (before.Title, before.Artist, before.ArtworkPath) != (display.Title, display.Artist, display.ArtworkPath))
        {
            controls.IsEnabled = true;
            _ = ShowSongAsync(controls.DisplayUpdater, display, ++_artworkVersion);
        }

        if (before?.IsPlaying != display.IsPlaying)
        {
            controls.PlaybackStatus = display.IsPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
        }

        if (before?.HasNext != display.HasNext)
        {
            controls.IsNextEnabled = display.HasNext;
        }

        ShowPosition(controls, before, display);
    }

    private void ShowPosition(SystemMediaTransportControls controls, MediaDisplay? before, MediaDisplay display)
    {
        var now = DateTimeOffset.UtcNow;
        var expected = before is null ? TimeSpan.Zero : before.Position + (before.IsPlaying ? now - _shownAt : TimeSpan.Zero);
        if (before is not null
            && (before.Title, before.Duration, before.IsPlaying) == (display.Title, display.Duration, display.IsPlaying)
            && (expected - display.Position).Duration() < PositionTolerance)
        {
            // Karşılaştırma son bildirilen konumdan sürer; küçük sapmalar birikmez.
            _shown = display with { Position = before.Position };
            return;
        }

        _shownAt = now;
        controls.UpdateTimelineProperties(new SystemMediaTransportControlsTimelineProperties
        {
            StartTime = TimeSpan.Zero,
            MinSeekTime = TimeSpan.Zero,
            Position = display.Position,
            MaxSeekTime = display.Duration,
            EndTime = display.Duration,
        });
    }

    private async Task ShowSongAsync(SystemMediaTransportControlsDisplayUpdater updater, MediaDisplay display, int version)
    {
        updater.ClearAll();
        updater.Type = MediaPlaybackType.Music;
        updater.MusicProperties.Title = display.Title;
        updater.MusicProperties.Artist = display.Artist;
        updater.Update();
        if (display.ArtworkPath is null)
        {
            return;
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(display.ArtworkPath);
            if (version == _artworkVersion)
            {
                updater.Thumbnail = RandomAccessStreamReference.CreateFromFile(file);
                updater.Update();
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            // Kapak okunamadıysa kutu kapaksız görünür.
        }
    }
}
#endif
