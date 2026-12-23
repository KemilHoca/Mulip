using Mulip.Application.Import;
using Mulip.Core.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Şifresiz müzik klasörü: Demo ve şifresiz hesaplar.</summary>
public sealed class DemoMediaStore(PlainFolderLayout folder) : IMediaStore
{
    public DemoMediaStore(MulipDataPaths paths)
        : this(paths.Demo)
    {
    }

    private readonly IReadOnlyDictionary<string, ManagedFolder> _music =
        ArchiveFormat.Extensions.ToDictionary(extension => extension, extension => new ManagedFolder(folder.MusicDirectory, extension));
    private readonly WorkFolder _work = new(Path.Combine(folder.ImportDirectory, "work"));

    public IImportSessionStore Sessions { get; } =
        new JsonImportSessionStore(Path.Combine(folder.ImportDirectory, "import-session.json"));

    public long AvailableBytes => new DriveInfo(Path.GetPathRoot(folder.Directory)!).AvailableFreeSpace;

    public string CreateWorkFile(string extension) => _work.Create(extension);

    public void Commit(string workFile, Guid id, string extension)
    {
        _music[extension].Commit(workFile, id);

        // Bir kimliğin tek dosyası vardır; yarıda kalan bir içe aktarmadan başka biçimde dosya kalmış olabilir.
        foreach (var other in _music.Where(pair => pair.Key != extension))
        {
            other.Value.Delete(id);
        }
    }

    public string PathOf(Guid id) =>
        _music.Values.Select(files => files.PathOf(id)).FirstOrDefault(File.Exists) ?? _music[ArchiveFormat.Flac].PathOf(id);

    // Paylaşım izni sayesinde çalan bir şarkı da kalıcı olarak silinebilir.
    public Stream OpenAudio(Guid id) => new FileStream(
        PathOf(id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024);

    // Biri silinemese de ötekiler denenir.
    public bool Delete(Guid id) => _music.Values.Count(files => !files.Delete(id)) == 0;

    public IReadOnlyList<Guid> List() => [.. _music.Values.SelectMany(files => files.List()).Distinct()];

    public void ClearWorkFiles() => _work.Clear();
}
