using Mulip.Application.Import;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo alanının şifresiz medya klasörleri. Yalnız Mulip'in UUID ile adlandırdığı dosyalara dokunur.</summary>
public sealed class DemoMediaStore(MulipDataPaths paths) : IMediaStore
{
    public IImportSessionStore Sessions { get; } =
        new JsonImportSessionStore(Path.Combine(paths.DemoImportDirectory, "import-session.json"));

    public long AvailableBytes => new DriveInfo(Path.GetPathRoot(paths.DemoDirectory)!).AvailableFreeSpace;

    private string WorkDirectory => Path.Combine(paths.DemoImportDirectory, "work");

    public string CreateWorkFile(string extension)
    {
        Directory.CreateDirectory(WorkDirectory);
        return Path.Combine(WorkDirectory, $"{Guid.NewGuid():N}{extension}");
    }

    public void Commit(string workFile, MediaKind kind, Guid id)
    {
        var target = PathOf(kind, id);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        // Dönüştürülen veri önce diske iner, sonra kütüphanede görünür.
        using (var stream = new FileStream(workFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            stream.Flush(flushToDisk: true);
        }

        File.Move(workFile, target, overwrite: true);
    }

    public string PathOf(MediaKind kind, Guid id) => kind == MediaKind.Audio
        ? Path.Combine(paths.DemoMusicDirectory, $"{id:D}.flac")
        : Path.Combine(paths.DemoArtworkDirectory, $"{id:D}.jpg");

    // Paylaşım izni sayesinde çalan bir şarkı da kalıcı olarak silinebilir.
    public Stream OpenAudio(Guid id) => new FileStream(
        PathOf(MediaKind.Audio, id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024);

    public bool Delete(MediaKind kind, Guid id)
    {
        try
        {
            File.Delete(PathOf(kind, id));
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<Guid> List(MediaKind kind)
    {
        var folder = Path.GetDirectoryName(PathOf(kind, Guid.Empty))!;
        return Directory.Exists(folder)
            ? [.. Directory.EnumerateFiles(folder, kind == MediaKind.Audio ? "*.flac" : "*.jpg")
                .Select(file => Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "D", out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)]
            : [];
    }

    public void ClearWorkFiles()
    {
        if (!Directory.Exists(WorkDirectory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(WorkDirectory))
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "N", out _))
            {
                continue;
            }

            try
            {
                File.Delete(file);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Önceki çalışmadan kalan bir süreç tutuyor olabilir; sonraki açılışta yeniden denenir.
            }
        }
    }
}
