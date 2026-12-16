using Mulip.Application.Import;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo alanının şifresiz müzik klasörü.</summary>
public sealed class DemoMediaStore(MulipDataPaths paths) : IMediaStore
{
    private readonly ManagedFolder _music = new(paths.DemoMusicDirectory, ".flac");
    private readonly WorkFolder _work = new(Path.Combine(paths.DemoImportDirectory, "work"));

    public IImportSessionStore Sessions { get; } =
        new JsonImportSessionStore(Path.Combine(paths.DemoImportDirectory, "import-session.json"));

    public long AvailableBytes => new DriveInfo(Path.GetPathRoot(paths.DemoDirectory)!).AvailableFreeSpace;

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
