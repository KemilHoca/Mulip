using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;

namespace Mulip.Application.Videos;

public enum VideoImportStatus
{
    Waiting,
    Converting,
    Done,
    Failed,
    Canceled,
}

/// <param name="SongIds">Video hazır olunca bağlanacağı şarkılar; boş olabilir.</param>
public sealed record VideoImportItem(Guid Id, string SourcePath, IReadOnlyList<Guid> SongIds)
{
    public string FileName => Path.GetFileName(SourcePath);

    public VideoImportStatus Status { get; init; }

    /// <summary>0 ile 1 arası.</summary>
    public double Progress { get; init; }

    public ImportError? Error { get; init; }

    public bool IsActive => Status is VideoImportStatus.Waiting or VideoImportStatus.Converting;
}

/// <summary>
/// Videoları sırayla MP4'e dönüştürüp çalışma alanına ekler. Biri başarısız olursa diğerleri sürer; yarım dosya
/// kalmaz. Üyeleri arayüz iş parçacığından çağrılır.
/// </summary>
public sealed class VideoImportService(IWorkspace workspace, LibraryService library, IVideoConverter converter) : IDisposable
{
    private const long SafetyBytes = 200L * 1024 * 1024;

    private readonly IVideoStore? _store = workspace.Videos;
    private readonly IFileStore _artwork = workspace.Artwork;
    private readonly CancellationTokenSource _shutdown = new();
    private CancellationTokenSource? _current;
    private bool _isRunning;
    private bool _isCleaned;

    /// <summary>Gerçek hesaplarda şifreli medya biçimi gelene kadar <c>false</c>.</summary>
    public bool IsSupported => _store is not null;

    public IReadOnlyList<VideoImportItem> Items { get; private set; } = [];

    public Task Completion { get; private set; } = Task.CompletedTask;

    public event EventHandler? Changed;

    public void Enqueue(IReadOnlyList<string> paths, IReadOnlyList<Guid> songIds)
    {
        if (_store is null || paths.Count == 0)
        {
            return;
        }

        // Yeni seçim, biten eski aktarımların listesini temizler.
        Items = [.. Items.Where(item => item.IsActive), .. paths.Select(path => new VideoImportItem(Guid.NewGuid(), path, songIds))];
        Changed?.Invoke(this, EventArgs.Empty);
        if (!_isRunning)
        {
            Completion = RunAsync();
        }
    }

    public void Cancel(Guid id)
    {
        if (Items.FirstOrDefault(item => item.Id == id) is not { IsActive: true } item)
        {
            return;
        }

        if (item.Status == VideoImportStatus.Converting)
        {
            _current?.Cancel();
        }
        else
        {
            Update(id, waiting => waiting with { Status = VideoImportStatus.Canceled });
        }
    }

    public void ClearFinished()
    {
        Items = [.. Items.Where(item => item.IsActive)];
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Videonun seçilen bölümünü şarkının Canvas'ı yapar.</summary>
    /// <returns>Kütüphane sonucu; dosya hazırlanamadıysa <paramref name="onError"/> çağrılır ve <c>null</c> döner.</returns>
    /// <exception cref="OperationCanceledException">Vazgeçildi.</exception>
    public async Task<LibraryResult?> AddCanvasAsync(
        Guid songId, string path, VideoClip clip, IProgress<double> progress, Action<ImportError> onError, CancellationToken cancellationToken)
    {
        LibraryResult? result = null;
        var error = await PrepareAsync(
            ManagedFileKind.Canvas, Guid.NewGuid(),
            target => converter.ConvertCanvasAsync(path, target, clip, progress, cancellationToken),
            async (id, info) => result = await library.AddCanvasAsync(id, songId, info));
        if (error is { } problem)
        {
            onError(problem);
            return null;
        }

        return result;
    }

    public void Dispose()
    {
        _shutdown.Cancel();
        _current?.Cancel();
    }

    private async Task RunAsync()
    {
        _isRunning = true;
        try
        {
            while (!_shutdown.IsCancellationRequested && Items.FirstOrDefault(item => item.Status == VideoImportStatus.Waiting) is { } item)
            {
                using var current = CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token);
                _current = current;
                Update(item.Id, waiting => waiting with { Status = VideoImportStatus.Converting });
                try
                {
                    var error = await ImportAsync(item, current.Token);
                    Update(item.Id, converting => converting with
                    {
                        Status = error is null ? VideoImportStatus.Done : VideoImportStatus.Failed, Error = error,
                    });
                }
                catch (OperationCanceledException)
                {
                    Update(item.Id, converting => converting with { Status = VideoImportStatus.Canceled });
                }
                finally
                {
                    _current = null;
                }
            }
        }
        finally
        {
            _isRunning = false;
        }
    }

    private async Task<ImportError?> ImportAsync(VideoImportItem item, CancellationToken cancellationToken)
    {
        var progress = new Progress<double>(value => Update(item.Id, converting =>
            converting.Status == VideoImportStatus.Converting ? converting with { Progress = Math.Max(value, converting.Progress) } : converting));
        LibraryResult? result = null;
        var error = await PrepareAsync(
            ManagedFileKind.Video, item.Id,
            async target =>
            {
                if (_store!.AvailableBytes < await converter.EstimateBytesAsync(item.SourcePath, cancellationToken) + SafetyBytes)
                {
                    throw new MediaException(ImportError.NotEnoughSpace);
                }

                return await converter.ConvertAsync(item.SourcePath, target, progress, cancellationToken);
            },
            async (id, info) =>
            {
                var poster = await SavePosterAsync(id, info, cancellationToken);
                result = await library.AddVideoAsync(id, Path.GetFileNameWithoutExtension(item.SourcePath), info, item.SongIds, poster);
                if (!result.Succeeded && poster is { } unused)
                {
                    _artwork.Delete(unused);
                }

                return result;
            });
        return error ?? (result!.Succeeded ? null : ImportError.StorageFailed);
    }

    /// <summary>Kare alınamazsa video yine eklenir; listede varsayılan görsel görünür.</summary>
    private async Task<Guid?> SavePosterAsync(Guid videoId, VideoInfo info, CancellationToken cancellationToken)
    {
        var work = _store!.CreateWorkFile();
        try
        {
            if (await converter.ReadPosterAsync(_store.PathOf(ManagedFileKind.Video, videoId), info, work, cancellationToken) is { } jpeg)
            {
                var id = Guid.NewGuid();
                _artwork.Save(id, jpeg);
                return id;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("video-import", exception);
            // Aşağıda görselsiz sürer.
        }
        finally
        {
            DeleteWorkFile(work);
        }

        return null;
    }

    /// <summary>Geçici dosyaya dönüştürür, yerine taşır ve kaydeder; herhangi bir adım başarısızsa dosyayı siler.</summary>
    private async Task<ImportError?> PrepareAsync(
        ManagedFileKind kind, Guid id, Func<string, Task<VideoInfo>> convert, Func<Guid, VideoInfo, Task<LibraryResult>> save)
    {
        var store = _store ?? throw new InvalidOperationException("Bu alanda video saklanamaz.");
        if (!_isCleaned)
        {
            _isCleaned = true;
            store.ClearWorkFiles();
        }

        var work = "";
        try
        {
            work = store.CreateWorkFile();
            var info = await convert(work);
            await Task.Run(() => store.Commit(work, kind, id));
            if (!(await save(id, info)).Succeeded)
            {
                store.Delete(kind, id);
            }

            return null;
        }
        catch (MediaException exception)
        {
            return exception.Error;
        }
        catch (OperationCanceledException)
        {
            store.Delete(kind, id);
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("video-import", exception);
            store.Delete(kind, id);
            return ImportError.StorageFailed;
        }
        finally
        {
            DeleteWorkFile(work);
        }
    }

    private static void DeleteWorkFile(string path)
    {
        try
        {
            if (path.Length > 0)
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("video-import", exception);
            // Sonraki açılışta temizlenir.
        }
    }

    private void Update(Guid id, Func<VideoImportItem, VideoImportItem> change)
    {
        Items = [.. Items.Select(item => item.Id == id ? change(item) : item)];
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
