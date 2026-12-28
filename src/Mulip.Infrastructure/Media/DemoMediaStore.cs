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

    public IMediaWork CreateWork(string extension) => new FileWork(_work.Create(extension));

    public void Commit(IMediaWork work, Guid id, string extension)
    {
        _music[extension].Commit(((FileWork)work).Path, id);

        // Bir kimliğin tek dosyası vardır; yarıda kalan bir içe aktarmadan başka biçimde dosya kalmış olabilir.
        foreach (var other in _music.Where(pair => pair.Key != extension))
        {
            other.Value.Delete(id);
        }
    }

    public MediaInput? Find(Guid id) => PathOf(id) is var path && File.Exists(path) ? MediaInput.File(path) : null;

    /// <returns>Dosyanın yolu; dosya yoksa FLAC olsaydı bulunacağı yol.</returns>
    public string PathOf(Guid id) =>
        _music.Values.Select(files => files.PathOf(id)).FirstOrDefault(File.Exists) ?? _music[ArchiveFormat.Flac].PathOf(id);

    public Stream OpenAudio(Guid id) => MediaInput.File(PathOf(id)).Open();

    // Biri silinemese de ötekiler denenir.
    public bool Delete(Guid id) => _music.Values.Count(files => !files.Delete(id)) == 0;

    public IReadOnlyList<Guid> List() => [.. _music.Values.SelectMany(files => files.List()).Distinct()];

    public void ClearWorkFiles() => _work.Clear();
}
