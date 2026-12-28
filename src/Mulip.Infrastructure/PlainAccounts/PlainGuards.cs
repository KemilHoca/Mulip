using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Core.Preferences;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>
/// Şifresiz hesap klasörü kaybolursa (ör. harici disk çıkarıldı) yazmayı durdurur ve bildirir. Böylece boş bir hesap
/// klasörü yeniden oluşturulmaz ve boş kütüphane gösterilmez (Belge 03 §18).
/// </summary>
internal sealed class FolderGuard(string folder)
{
    public event EventHandler? Lost;

    public bool IsClosed { get; set; }

    /// <exception cref="IOException">Hesap kapatıldı veya klasöre erişilemiyor.</exception>
    public void Check()
    {
        if (IsClosed)
        {
            throw new IOException("Hesap kapatıldı.");
        }

        if (!File.Exists(PlainAccountDocument.PathIn(folder)))
        {
            Lost?.Invoke(this, EventArgs.Empty);
            throw new IOException("Hesap klasörüne erişilemiyor.");
        }
    }
}

internal sealed class GuardedLibrary(ILibraryRepository inner, FolderGuard guard) : ILibraryRepository
{
    public Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            guard.Check();
        }
        catch (IOException)
        {
            return Task.FromResult(new LibraryLoadResult(LibraryLoadStatus.Unavailable, LibraryData.Empty));
        }

        return inner.LoadAsync(cancellationToken);
    }

    public Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        guard.Check();
        return inner.SaveAsync(data, cancellationToken);
    }

    public Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default) => inner.LoadPreviousAsync(cancellationToken);

    public Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        guard.Check();
        return inner.ReplaceCorruptAsync(data, cancellationToken);
    }
}

internal sealed class GuardedPreferences(IPreferencesStore inner, FolderGuard guard) : IPreferencesStore
{
    public Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default) => inner.LoadAsync(cancellationToken);

    public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default)
    {
        guard.Check();
        return inner.SaveAsync(preferences, cancellationToken);
    }
}

internal sealed class GuardedPlayback(IPlaybackStateStore inner, FolderGuard guard) : IPlaybackStateStore
{
    public Task<PlaybackState> LoadAsync(CancellationToken cancellationToken = default) => inner.LoadAsync(cancellationToken);

    public Task SaveAsync(PlaybackState state, CancellationToken cancellationToken = default)
    {
        guard.Check();
        return inner.SaveAsync(state, cancellationToken);
    }
}

internal sealed class GuardedDocuments(IDocumentStore inner, FolderGuard guard) : IDocumentStore
{
    public Task<T?> ReadAsync<T>(string name, CancellationToken cancellationToken = default)
        where T : class => inner.ReadAsync<T>(name, cancellationToken);

    public Task SaveAsync<T>(string name, T value, CancellationToken cancellationToken = default)
        where T : class
    {
        guard.Check();
        return inner.SaveAsync(name, value, cancellationToken);
    }

    public Task PreserveAsync(string name)
    {
        guard.Check();
        return inner.PreserveAsync(name);
    }

    public IReadOnlyList<string> List(string prefix) => inner.List(prefix);
}

internal sealed class GuardedFiles(IFileStore inner, FolderGuard guard) : IFileStore
{
    public void Save(Guid id, byte[] content)
    {
        guard.Check();
        inner.Save(id, content);
    }

    public Stream Open(Guid id) => inner.Open(id);

    public bool Delete(Guid id) => inner.Delete(id);

    public IReadOnlyList<Guid> List() => inner.List();

    public string? PublicPathOf(Guid id) => inner.PublicPathOf(id);
}

internal sealed class GuardedMedia(IMediaStore inner, FolderGuard guard) : IMediaStore
{
    public IImportSessionStore Sessions => inner.Sessions;

    public long AvailableBytes => inner.AvailableBytes;

    public IMediaWork CreateWork(string extension)
    {
        guard.Check();
        return inner.CreateWork(extension);
    }

    public void Commit(IMediaWork work, Guid id, string extension)
    {
        guard.Check();
        inner.Commit(work, id, extension);
    }

    public MediaInput? Find(Guid id) => inner.Find(id);

    public Stream OpenAudio(Guid id) => inner.OpenAudio(id);

    public bool Delete(Guid id) => inner.Delete(id);

    public IReadOnlyList<Guid> List() => inner.List();

    public void ClearWorkFiles() => inner.ClearWorkFiles();
}

internal sealed class GuardedVideos(IVideoStore inner, FolderGuard guard) : IVideoStore
{
    public long AvailableBytes => inner.AvailableBytes;

    public IMediaWork CreateWork()
    {
        guard.Check();
        return inner.CreateWork();
    }

    public void Commit(IMediaWork work, ManagedFileKind kind, Guid id)
    {
        guard.Check();
        inner.Commit(work, kind, id);
    }

    public MediaInput? Find(ManagedFileKind kind, Guid id) => inner.Find(kind, id);

    public bool Delete(ManagedFileKind kind, Guid id) => inner.Delete(kind, id);

    public IReadOnlyList<Guid> List(ManagedFileKind kind) => inner.List(kind);

    public void ClearWorkFiles() => inner.ClearWorkFiles();
}

internal sealed class GuardedIntegrity(IIntegrityStore inner, FolderGuard guard) : IIntegrityStore
{
    public Task<IntegrityHistory> LoadAsync(CancellationToken cancellationToken = default) => inner.LoadAsync(cancellationToken);

    public Task SaveAsync(IntegrityHistory history, CancellationToken cancellationToken = default)
    {
        guard.Check();
        return inner.SaveAsync(history, cancellationToken);
    }
}
