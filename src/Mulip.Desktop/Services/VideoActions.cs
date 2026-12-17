using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Video ve Canvas ekleme, bağlama, düzenleme ve silme. Gerçek hesapta nedenini söyler.</summary>
public sealed class VideoActions : IDisposable
{
    private readonly LibraryService _library;
    private readonly VideoImportService _import;
    private readonly IVideoConverter _converter;
    private readonly IVideoPlayerFactory _players;
    private readonly IMediaToolchain _toolchain;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LibraryRunner _runner;
    private readonly IFilePicker _files;
    private readonly LocalizationService _localization;
    private readonly HashSet<Guid> _reported = [];

    public VideoActions(
        LibraryService library, VideoImportService import, IVideoConverter converter, IVideoPlayerFactory players, IMediaToolchain toolchain,
        DialogService dialogs, NotificationService notifications, LibraryRunner runner, IFilePicker files, LocalizationService localization)
    {
        _library = library;
        _import = import;
        _converter = converter;
        _players = players;
        _toolchain = toolchain;
        _dialogs = dialogs;
        _notifications = notifications;
        _runner = runner;
        _files = files;
        _localization = localization;
        _import.Changed += OnImportChanged;
    }

    public IReadOnlyList<Video> Videos => _library.Current.Videos;

    public void Dispose() => _import.Changed -= OnImportChanged;

    /// <summary>Dosya seçtirir ve dönüştürmeyi arka planda başlatır.</summary>
    /// <param name="songIds">Hazır olunca bağlanacak şarkılar.</param>
    public async Task AddAsync(IReadOnlyList<Guid> songIds)
    {
        if (!await CheckSupportAsync())
        {
            return;
        }

        var paths = await _files.PickVideosAsync(_localization["Video_Choose"], allowsMany: true);
        if (paths.Count > 0)
        {
            _import.Enqueue(paths, songIds);
            _notifications.ShowInfo(_localization.Format("Message_VideoStarted", paths.Count));
        }
    }

    public async Task LinkAsync(Guid videoId, IReadOnlyList<Guid> songIds)
    {
        var result = await _runner.SaveAsync(() => _library.LinkVideoAsync(videoId, songIds));
        if (!result.Succeeded)
        {
            _notifications.ShowError(_localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
        else if (result.Count == 0)
        {
            _notifications.ShowInfo(_localization["Message_VideoAlreadyLinked"]);
        }
        else
        {
            _notifications.ShowUndo(_localization.Format("Message_VideoLinked", result.Count, TitleOf(videoId)));
        }
    }

    public async Task EditAsync(Guid videoId)
    {
        if (_library.Current.Videos.FirstOrDefault(video => video.Id == videoId) is not { } video)
        {
            return;
        }

        var form = new VideoFormViewModel(_library.Current, video, _localization,
            (title, description, songs) => _runner.SaveAsync(() => _library.UpdateVideoAsync(videoId, title, description, songs)));
        if (await _dialogs.ShowAsync(form))
        {
            _notifications.ShowUndo(_localization.Format("Message_Updated", TitleOf(videoId)));
        }
    }

    public async Task DeleteAsync(Guid videoId)
    {
        var title = TitleOf(videoId);
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_TrashVideoTitle"],
            _localization.Format("Confirm_TrashVideoText", title),
            _localization["Library_Delete"])))
        {
            await _runner.RunAsync(() => _library.TrashVideosAsync([videoId]), _ => _localization.Format("Message_Trashed", title));
        }
    }

    /// <summary>Video seçtirir, istenen bölümü ayarlatır ve şarkının Canvas'ı yapar.</summary>
    public async Task AddCanvasAsync(Guid songId)
    {
        if (!await CheckSupportAsync())
        {
            return;
        }

        if (LibraryIndex.Of(_library.Current).CanvasesOf(songId).Count() >= SongCanvas.MaxPerSong)
        {
            _notifications.ShowWarning(_localization["Error_TooManyCanvases"]);
            return;
        }

        if ((await _files.PickVideosAsync(_localization["Canvas_Choose"], allowsMany: false)).FirstOrDefault() is not { } path)
        {
            return;
        }

        VideoInfo info;
        try
        {
            info = await _converter.ProbeAsync(path);
        }
        catch (MediaException exception)
        {
            _notifications.ShowError(_localization.DescribeVideoError(exception.Error));
            return;
        }

        // Saklarken 3 saniyenin biraz altına düşen süreler yuvarlama farkıdır.
        if (info.Duration < SongCanvas.MinLength - TimeSpan.FromMilliseconds(100))
        {
            _notifications.ShowWarning(_localization["Canvas_TooShort"]);
            return;
        }

        if (await _dialogs.ShowAsync(new CanvasFormViewModel(songId, path, info, _import, _players, _localization)))
        {
            _notifications.ShowUndo(_localization["Message_CanvasAdded"]);
        }
    }

    public Task SelectCanvasAsync(Guid canvasId) => _runner.SaveAsync(() => _library.SetActiveCanvasAsync(canvasId));

    public Task DeleteCanvasAsync(Guid canvasId) =>
        _runner.RunAsync(() => _library.TrashCanvasAsync(canvasId), _ => _localization["Message_CanvasTrashed"]);

    private string TitleOf(Guid videoId) => _library.Current.Videos.FirstOrDefault(video => video.Id == videoId)?.Title ?? "";

    public Task<bool> CanEncodeAsync() => _converter.CanEncodeAsync();

    private async Task<bool> CheckSupportAsync()
    {
        if (!_import.IsSupported)
        {
            _notifications.ShowWarning(_localization["Video_AccountClosed"]);
        }
        else if (!_toolchain.IsAvailable)
        {
            _notifications.ShowWarning(_localization["Video_NoTools"]);
        }
        else if (!await _converter.CanEncodeAsync())
        {
            _notifications.ShowWarning(_localization["Video_NoEncoder"]);
        }
        else
        {
            return true;
        }

        return false;
    }

    /// <summary>Kullanıcı başka sayfadayken de sonuç bir kez bildirilir.</summary>
    private void OnImportChanged(object? sender, EventArgs e)
    {
        foreach (var item in _import.Items.Where(item => !item.IsActive && item.Status != VideoImportStatus.Canceled && _reported.Add(item.Id)))
        {
            if (item.Error is { } error)
            {
                _notifications.ShowError(_localization.Format("Message_VideoFailed", item.FileName, _localization.DescribeVideoError(error)));
            }
            else
            {
                _notifications.ShowInfo(_localization.Format("Message_VideoAdded", item.FileName));
            }
        }
    }
}

internal static class VideoTexts
{
    /// <summary>Müzik aktarımıyla aynı hatalar; yalnız "desteklenen ses yok" burada farklı anlama gelir.</summary>
    public static string DescribeVideoError(this LocalizationService localization, ImportError error) =>
        localization[error == ImportError.UnsupportedContent ? "Video_NoVideo" : $"ImportError_{error}"];
}
