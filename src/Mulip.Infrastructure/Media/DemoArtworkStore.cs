using Mulip.Application.Import;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo alanının şifresiz görselleri. Yalnız Mulip'in UUID ile adlandırdığı dosyalara dokunur.</summary>
public sealed class DemoArtworkStore(MulipDataPaths paths) : IArtworkStore
{
    public void Save(Guid id, byte[] jpeg)
    {
        Directory.CreateDirectory(paths.DemoArtworkDirectory);
        var temporary = $"{PathOf(id)}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(jpeg);
                stream.Flush(flushToDisk: true);
            }

            File.Move(temporary, PathOf(id), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    public Stream Open(Guid id) => new FileStream(PathOf(id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public bool Delete(Guid id)
    {
        try
        {
            File.Delete(PathOf(id));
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

    public IReadOnlyList<Guid> List() => Directory.Exists(paths.DemoArtworkDirectory)
        ? [.. Directory.EnumerateFiles(paths.DemoArtworkDirectory, "*.jpg")
            .Select(file => Guid.TryParseExact(Path.GetFileNameWithoutExtension(file), "D", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)]
        : [];

    public string? PublicPathOf(Guid id) => PathOf(id);

    private string PathOf(Guid id) => Path.Combine(paths.DemoArtworkDirectory, $"{id:D}.jpg");
}
