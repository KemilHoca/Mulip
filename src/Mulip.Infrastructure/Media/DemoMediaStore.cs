using Mulip.Application.Import;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Şifresiz müzik klasörü: Demo ve şifresiz hesaplar.</summary>
public sealed class DemoMediaStore(PlainFolderLayout folder) : IMediaStore
{
    public DemoMediaStore(MulipDataPaths paths)
        : this(paths.Demo)
    {
    }

    private readonly ManagedFolder _music = new(folder.MusicDirectory, ".flac");
    private readonly WorkFolder _work = new(Path.Combine(folder.ImportDirectory, "work"));

    public IImportSessionStore Sessions { get; } =
        new JsonImportSessionStore(Path.Combine(folder.ImportDirectory, "import-session.json"));

    public long AvailableBytes => new DriveInfo(Path.GetPathRoot(folder.Directory)!).AvailableFreeSpace;

    public string CreateWorkFile(string extension) => _work.Create(extension);

    public void Commit(string workFile, Guid id) => _music.Commit(workFile, id);

    public string PathOf(Guid id) => _music.PathOf(id);

    // Paylaşım izni sayesinde çalan bir şarkı da kalıcı olarak silinebilir.
    public Stream OpenAudio(Guid id) => new FileStream(
        PathOf(id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 64 * 1024);

    public bool Delete(Guid id) => _music.Delete(id);

    public IReadOnlyList<Guid> List() => _music.List();

    public void ClearWorkFiles() => _work.Clear();
}
