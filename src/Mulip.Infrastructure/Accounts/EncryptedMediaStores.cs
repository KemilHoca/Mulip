using Mulip.Application.Import;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Bir hesap klasörünün şifreli müzik, video ve Canvas dosyaları.</summary>
internal sealed class AccountMedia
{
    public const string MusicDirectory = "Music";
    public const string VideoDirectory = "Videos";
    public const string CanvasDirectory = "Canvas";

    private static readonly string[] VideoExtensions = [".mp4"];

    private readonly MediaGate _gate;

    public AccountMedia(string folder, Guid accountId, MasterKey key)
    {
        _gate = new MediaGate();
        Music = new(folder, MusicDirectory, ArchiveFormat.Extensions, EncryptedMediaKind.Music, accountId, key, _gate);
        Videos = new(folder, VideoDirectory, VideoExtensions, EncryptedMediaKind.Video, accountId, key, _gate);
        Canvases = new(folder, CanvasDirectory, VideoExtensions, EncryptedMediaKind.Canvas, accountId, key, _gate);
        Work = new(folder, _gate);
    }

    public EncryptedMediaFolder Music { get; }

    public EncryptedMediaFolder Videos { get; }

    public EncryptedMediaFolder Canvases { get; }

    public EncryptedWorkFolder Work { get; }

    public static EncryptedMediaKind KindOf(BackupFileKind kind) => kind switch
    {
        BackupFileKind.Music => EncryptedMediaKind.Music,
        BackupFileKind.Video => EncryptedMediaKind.Video,
        BackupFileKind.Canvas => EncryptedMediaKind.Canvas,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static IReadOnlyList<string> ExtensionsOf(BackupFileKind kind) =>
        kind == BackupFileKind.Music ? ArchiveFormat.Extensions : VideoExtensions;

    /// <summary>Anahtar silinmeden önce çağrılır: açık akışlar kapanır, süren iş biter, yenisi başlamaz.</summary>
    public void Close() => _gate.Close();
}

/// <summary>Şifreli hesabın müzik deposu.</summary>
/// <param name="supportsMedia">Hesap medya tanıyan biçime geçti mi?</param>
/// <param name="ensureFormat">İlk medya yazılmadan önce hesabı o biçime geçirir.</param>
internal sealed class EncryptedMediaStore(AccountMedia media, IDocumentStore documents, Func<bool> supportsMedia, Action ensureFormat) : IMediaStore
{
    public bool ChangesAccountFormat => !supportsMedia();

    public IImportSessionStore Sessions { get; } = new EncryptedImportSessionStore(documents);

    public long AvailableBytes => media.Work.AvailableBytes;

    public IMediaWork CreateWork(string extension) => media.Work.Create(extension);

    public void Commit(IMediaWork work, Guid id, string extension)
    {
        ensureFormat();
        media.Music.Save(id, extension, work.Content.Open);
    }

    public MediaInput? Find(Guid id) => media.Music.Find(id);

    public Stream OpenAudio(Guid id) => media.Music.Open(id);

    public bool Delete(Guid id) => media.Music.Delete(id);

    public IReadOnlyList<Guid> List() => media.Music.List();

    public void ClearWorkFiles() => media.Work.Clear();
}

/// <summary>Şifreli hesabın video ve Canvas deposu.</summary>
internal sealed class EncryptedVideoStore(AccountMedia media, Action ensureFormat) : IVideoStore
{
    public long AvailableBytes => media.Work.AvailableBytes;

    public int CopiesWhileSaving => 2;

    public IMediaWork CreateWork() => media.Work.Create(".mp4");

    public void Commit(IMediaWork work, ManagedFileKind kind, Guid id)
    {
        ensureFormat();
        FolderOf(kind).Save(id, ".mp4", work.Content.Open);
    }

    public MediaInput? Find(ManagedFileKind kind, Guid id) => FolderOf(kind).Find(id);

    public bool Delete(ManagedFileKind kind, Guid id) => FolderOf(kind).Delete(id);

    public IReadOnlyList<Guid> List(ManagedFileKind kind) => FolderOf(kind).List();

    public void ClearWorkFiles() => media.Work.Clear();

    private EncryptedMediaFolder FolderOf(ManagedFileKind kind) => kind == ManagedFileKind.Canvas ? media.Canvases : media.Videos;
}

/// <summary>
/// Yarım kalan içe aktarma. Kaynak dosyaların yolları ve etiketleri kişisel bilgidir; hesapta şifreli belgede durur. Bu bilgisayara
/// ait olduğu için yedeğe girmez.
/// </summary>
internal sealed class EncryptedImportSessionStore(IDocumentStore documents) : IImportSessionStore
{
    public async Task<ImportSession?> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return (await documents.ReadAsync<StoredSession>(DocumentNames.ImportSession, cancellationToken).ConfigureAwait(false))?.Session;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public Task SaveAsync(ImportSession session, CancellationToken cancellationToken = default) =>
        documents.SaveAsync(DocumentNames.ImportSession, new StoredSession(session), cancellationToken);

    /// <summary>Kasada belge silinmez; içi boşaltılır.</summary>
    public Task DeleteAsync() => documents.SaveAsync(DocumentNames.ImportSession, new StoredSession(null));

    private sealed record StoredSession(ImportSession? Session);
}
