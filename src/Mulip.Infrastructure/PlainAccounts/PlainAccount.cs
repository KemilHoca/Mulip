using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Playback;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>
/// Açık şifresiz hesap (Belge 01 §3.1, Aşama 13). Dosyaları Demo ile aynı düzende ve şifresizdir; bu yüzden müzik,
/// video, dışa aktarma ve içe aktarma tam çalışır. Klasör kaybolursa yazma durur.
/// </summary>
internal sealed class PlainAccount : IPlainAccount, IWorkspaceInspector
{
    private readonly FolderGuard _guard;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly TimeProvider _clock;
    private readonly FileStream _lock;
    private PlainAccountDocument _document;

    private PlainAccount(string folder, PlainAccountDocument document, FileStream lockFile, TimeProvider clock)
    {
        Folder = folder;
        Layout = new PlainFolderLayout(folder);
        _document = document;
        _lock = lockFile;
        _clock = clock;
        _guard = new FolderGuard(folder);
        _guard.Lost += (_, _) => StorageLost?.Invoke(this, EventArgs.Empty);
        MediaFolder = new DemoMediaStore(Layout);
        VideoFolder = new DemoVideoStore(Layout);
        ArtworkFolder = ArtworkIn(Layout);
        LyricsFolder = new DemoFileStore(Layout.LyricsDirectory, ".json");
        Library = new GuardedLibrary(new JsonLibraryRepository(Layout), _guard);
        Preferences = new GuardedPreferences(new JsonPreferencesStore(Layout.SettingsFile), _guard);
        PlaybackState = new GuardedPlayback(new JsonPlaybackStateStore(Layout.PlaybackFile), _guard);
        Documents = new GuardedDocuments(new JsonDocumentStore(folder), _guard);
        Media = new GuardedMedia(MediaFolder, _guard);
        Videos = new GuardedVideos(VideoFolder, _guard);
        Artwork = new GuardedFiles(ArtworkFolder, _guard);
        Lyrics = new GuardedFiles(LyricsFolder, _guard);
        IntegrityHistory = new GuardedIntegrity(new JsonIntegrityStore(Layout.IntegrityFile), _guard);
    }

    public event EventHandler? StorageLost;

    internal PlainFolderLayout Layout { get; }

    internal DemoMediaStore MediaFolder { get; }

    internal DemoVideoStore VideoFolder { get; }

    internal DemoFileStore ArtworkFolder { get; }

    internal static DemoFileStore ArtworkIn(PlainFolderLayout layout) => new(layout.ArtworkDirectory, ".jpg");

    internal DemoFileStore LyricsFolder { get; }

    internal PlainAccountDocument Document => _document;

    /// <summary>Testler her adımda çökmeyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    public Guid Id => _document.AccountId;

    public string Folder { get; }

    public AccountProfile Profile => _document.Profile;

    public bool IsDemo => false;

    public bool IsEncrypted => false;

    public bool HasPassword => _document.Lock is not null;

    public string? SecurityQuestion => _document.Lock?.Question;

    public ILibraryRepository Library { get; }

    public IPreferencesStore Preferences { get; }

    public IMediaStore Media { get; }

    public IFileStore Artwork { get; }

    public IFileStore Lyrics { get; }

    public IVideoStore Videos { get; }

    public IPlaybackStateStore PlaybackState { get; }

    public IDocumentStore Documents { get; }

    public IWorkspaceInspector Inspector => this;

    public IIntegrityStore IntegrityHistory { get; }

    /// <summary>Klasörü kilitler ve yarım kalan birleştirmeyi tamamlar veya geri alır. Parolayı çağıran sınar.</summary>
    /// <exception cref="VaultAlreadyOpenException">Hesap başka bir Mulip penceresinde açık.</exception>
    public static async Task<PlainAccount> OpenAsync(string folder, PlainAccountDocument document, TimeProvider clock)
    {
        var lockFile = AcquireLock(folder);
        try
        {
            var account = new PlainAccount(folder, document, lockFile, clock);
            await PlainMergeTransaction.RecoverAsync(account).ConfigureAwait(false);
            return account;
        }
        catch
        {
            lockFile.Dispose();
            throw;
        }
    }

    /// <exception cref="VaultAlreadyOpenException">Hesap başka bir Mulip penceresinde açık.</exception>
    public static FileStream AcquireLock(string folder)
    {
        var path = Path.Combine(folder, PlainAccountFiles.LockFile);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        try
        {
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException) when (File.Exists(path))
        {
            throw new VaultAlreadyOpenException();
        }
    }

    public Task<AccountError> UpdateProfileAsync(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Task.FromResult(AccountError.NameRequired);
        }

        return ChangeAsync(document => document with
        {
            Profile = document.Profile with { Name = name.Trim(), Description = description.Trim(), LastModifiedAt = _clock.GetUtcNow() },
        });
    }

    public async Task<AccountError> SetPhotoAsync(Guid? photoId)
    {
        var previous = Profile.PhotoId;
        var error = await ChangeAsync(document => document with
        {
            Profile = document.Profile with { PhotoId = photoId, LastModifiedAt = _clock.GetUtcNow() },
        }).ConfigureAwait(false);

        // Önce profil yazılır; yarıda kalırsa eski fotoğraf kaybolmaz.
        if (error == AccountError.None && previous is { } old && old != photoId)
        {
            ArtworkFolder.Delete(old);
        }

        return error;
    }

    public async Task<AccountError> SetPasswordAsync(string? current, PlainLock newLock)
    {
        if (newLock.Check() is var policy and not AccountError.None)
        {
            return policy;
        }

        if (!newLock.HasPassword)
        {
            return AccountError.PasswordTooShort;
        }

        if (await VerifyAsync(current).ConfigureAwait(false) is var error and not AccountError.None)
        {
            return error;
        }

        var sealedLock = await Task.Run(() => PlainLockDocument.Seal(Id, newLock)).ConfigureAwait(false);
        return await ChangeAsync(document => document with { Lock = sealedLock }).ConfigureAwait(false);
    }

    /// <summary>Parolasız hesapta <c>null</c>.</summary>
    internal byte[]? LockFingerprint => _document.Lock?.Fingerprint();

    public async Task<AccountError> RemovePasswordAsync(string current) =>
        await VerifyAsync(current).ConfigureAwait(false) is var error and not AccountError.None
            ? error
            : await ChangeAsync(document => document with { Lock = null }).ConfigureAwait(false);

    public Task<AccountError> VerifyAsync(string? password) => Task.Run(() =>
        _document.Lock is not { } current ? AccountError.None
        : string.IsNullOrEmpty(password) || !current.Unlocks(Id, password) ? AccountError.WrongCredential
        : AccountError.None);

    /// <summary>Şifresiz hesapta parola sormadan devam belirteci yoktur; parolalı hesap her açılışta parola ister.</summary>
    public bool RememberForNextStart() => false;

    public IReadOnlyList<IntegrityFinding> TakeStartupFindings() => [];

    public Task<IReadOnlyList<IntegrityFinding>> InspectAllAsync(CancellationToken cancellationToken = default) =>
        PlainFolderInspector.InspectAsync(Layout, MediaFolder, VideoFolder, ArtworkFolder, LyricsFolder, Profile.PhotoId, cancellationToken);

    public Task<StorageUsage> MeasureAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => StorageMeter.Measure(Folder, PlainAccountFiles.List(Folder).Own), cancellationToken);

    /// <summary>Birleştirme <c>account.json</c> dosyasını değiştirdikten sonra profil yeniden okunur.</summary>
    internal async Task ReloadDocumentAsync()
    {
        if (await PlainAccountDocument.ReadAsync(Folder).ConfigureAwait(false) is (AccountError.None, { } document) && document.AccountId == Id)
        {
            _document = document;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        _guard.IsClosed = true;
        await _lock.DisposeAsync().ConfigureAwait(false);
        _gate.Release();
    }

    private async Task<AccountError> ChangeAsync(Func<PlainAccountDocument, PlainAccountDocument> change)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _guard.Check();
            var updated = change(_document);
            await updated.WriteAsync(Folder).ConfigureAwait(false);
            _document = updated;
            return AccountError.None;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountError.StorageFailed;
        }
        finally
        {
            _gate.Release();
        }
    }
}

/// <summary>Bütünlük raporlarının geçmişi; şifresiz alanda tek JSON dosyasıdır.</summary>
internal sealed class JsonIntegrityStore(string file) : IIntegrityStore
{
    public async Task<IntegrityHistory> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<IntegrityHistory>(content, MulipJson.Options) ?? IntegrityHistory.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return IntegrityHistory.Empty;
        }
    }

    public Task SaveAsync(IntegrityHistory history, CancellationToken cancellationToken = default) =>
        AtomicFileWriter.WriteAsync(file, JsonSerializer.SerializeToUtf8Bytes(history, MulipJson.Options), cancellationToken);
}
