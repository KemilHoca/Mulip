using Mulip.Application.Import;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo alanının şifresiz küçük dosyaları (görseller ve sözler).</summary>
public sealed class DemoFileStore(string folder, string extension) : IFileStore
{
    private readonly ManagedFolder _files = new(folder, extension);

    public void Save(Guid id, byte[] content) => _files.Save(id, content);

    public Stream Open(Guid id) =>
        new FileStream(_files.PathOf(id), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public bool Delete(Guid id) => _files.Delete(id);

    public IReadOnlyList<Guid> List() => _files.List();

    public string? PublicPathOf(Guid id) => _files.PathOf(id);
}
