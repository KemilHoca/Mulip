using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

/// <summary>Demo alanının şifresiz video ve Canvas klasörleri. Geçici dosyaları müzik aktarımından ayrıdır.</summary>
public sealed class DemoVideoStore(PlainFolderLayout folder) : IVideoStore
{
    public DemoVideoStore(MulipDataPaths paths)
        : this(paths.Demo)
    {
    }

    private readonly ManagedFolder _videos = new(folder.VideoDirectory, ".mp4");
    private readonly ManagedFolder _canvases = new(folder.CanvasDirectory, ".mp4");
    private readonly WorkFolder _work = new(Path.Combine(folder.ImportDirectory, "video"));

    public long AvailableBytes => new DriveInfo(Path.GetPathRoot(folder.Directory)!).AvailableFreeSpace;

    public IMediaWork CreateWork() => new FileWork(_work.Create(".mp4"));

    public void Commit(IMediaWork work, ManagedFileKind kind, Guid id) => FolderOf(kind).Commit(((FileWork)work).Path, id);

    public MediaInput? Find(ManagedFileKind kind, Guid id) =>
        PathOf(kind, id) is var path && File.Exists(path) ? MediaInput.File(path) : null;

    public string PathOf(ManagedFileKind kind, Guid id) => FolderOf(kind).PathOf(id);

    public bool Delete(ManagedFileKind kind, Guid id) => FolderOf(kind).Delete(id);

    public IReadOnlyList<Guid> List(ManagedFileKind kind) => FolderOf(kind).List();

    public void ClearWorkFiles() => _work.Clear();

    private ManagedFolder FolderOf(ManagedFileKind kind) => kind == ManagedFileKind.Canvas ? _canvases : _videos;
}
