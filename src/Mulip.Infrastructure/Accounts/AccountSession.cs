using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Security;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

internal sealed class AccountSession : IAccountSession, IWorkspaceInspector
{
    private readonly AccountVault _vault;
    private readonly MasterKey _key;
    private readonly HeaderStore _headers;
    private readonly SessionTicket _ticket;
    private readonly ISecureKeyStore _secureStore;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _securityLock = new(1, 1);
    private AccountHeader _header;
    private DeviceIdentity? _device;
    private bool _isClosed;

    private AccountSession(
        string folder, AccountHeader header, MasterKey key, AccountVault vault, HeaderStore headers,
        SessionTicket ticket, ISecureKeyStore secureStore, TimeProvider clock, AccountProfile profile)
    {
        Folder = folder;
        _header = header;
        _key = key;
        _vault = vault;
        _headers = headers;
        _ticket = ticket;
        _secureStore = secureStore;
        _clock = clock;
        Profile = profile;
        Library = new EncryptedLibraryRepository(vault);
        Preferences = new EncryptedPreferencesStore(vault);
        PlaybackState = new EncryptedPlaybackStateStore(vault);
        Documents = new EncryptedDocumentStore(vault);
        Files = new AccountFileStores(folder, header.AccountId, key);
        Media = new EncryptedMediaStore(Files.Media, Documents, () => _header.SupportsMedia, EnsureMediaFormat);
        Videos = new EncryptedVideoStore(Files.Media, EnsureMediaFormat);
        IntegrityHistory = new EncryptedIntegrityStore(vault);
        _vault.StorageLost += (_, _) => StorageLost?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? StorageLost;

    internal AccountVault Vault => _vault;

    internal AccountHeader Header => _header;

    internal AccountFileStores Files { get; }

    internal MasterKey Key => _key;

    /// <summary>Aynı hesabın başka bir klasördeki (ör. birleştirme hazırlığı) dosyaları.</summary>
    internal AccountFileStores OpenStores(string folder) => new(folder, Id, _key);

    internal void ReplaceProfile(AccountProfile profile) => Profile = profile;

    public Guid Id => _header.AccountId;

    public bool IsDemo => false;

    public bool IsEncrypted => true;

    public string Folder { get; }

    public AccountProfile Profile { get; private set; }

    public ILibraryRepository Library { get; }

    public IPreferencesStore Preferences { get; }

    public IMediaStore Media { get; }

    public IFileStore Artwork => Files.Artwork;

    public IFileStore Lyrics => Files.Lyrics;

    public IVideoStore Videos { get; }

    public IPlaybackStateStore PlaybackState { get; }

    public IDocumentStore Documents { get; }

    public IIntegrityStore IntegrityHistory { get; }

    public IWorkspaceInspector Inspector => this;

    public IReadOnlyList<TrustedDevice> Devices { get; private set; } = [];

    public Guid? CurrentDeviceId => _device?.IsTrustedBy(Devices) == true ? _device.Id : null;

    /// <summary>Anahtar oturuma geçer; hata olursa çağıran siler.</summary>
    public static async Task<AccountSession> OpenAsync(
        string folder, AccountHeader header, MasterKey key, HeaderStore headers,
        SessionTicket ticket, ISecureKeyStore secureStore, TimeProvider clock)
    {
        var vault = await AccountVault.OpenAsync(folder, header.AccountId, key, clock).ConfigureAwait(false);
        try
        {
            var profile = await ReadAsync<AccountProfile>(vault, VaultDocuments.Profile).ConfigureAwait(false)
                ?? throw new VaultDamagedException(VaultDocuments.Profile);
            var session = new AccountSession(folder, header, key, vault, headers, ticket, secureStore, clock, profile)
            {
                Devices = await ReadAsync<IReadOnlyList<TrustedDevice>>(vault, VaultDocuments.Devices).ConfigureAwait(false) ?? [],
                _device = DeviceIdentity.Load(secureStore, header.AccountId),
            };
            await MergeTransaction.RecoverAsync(session).ConfigureAwait(false);
            return session;
        }
        catch
        {
            vault.Dispose();
            throw;
        }
    }

    public void AddStartupFinding(IntegrityFinding finding) => _vault.AddStartupFinding(finding);

    /// <summary>Sırla açılan hesapta bu bilgisayarı kaydeder. Güvenli depo yoksa veya yazılamıyorsa cihaz hatırlanmaz.</summary>
    public async Task EnsureCurrentDeviceAsync()
    {
        if (!_secureStore.IsAvailable || CurrentDeviceId is not null)
        {
            return;
        }

        try
        {
            var (identity, record) = DeviceIdentity.Create(_secureStore, Id, Environment.MachineName, _clock.GetUtcNow());
            IReadOnlyList<TrustedDevice> devices = [.. Devices, record];
            await SaveAsync(VaultDocuments.Devices, devices).ConfigureAwait(false);
            (_device, Devices) = (identity, devices);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            // Hesap kullanılabilir; yalnız oturum sürdürme bu kez çalışmaz ve parola istenir.
        }
    }

    public Task<AccountError> VerifyAsync(Credential credential) => Task.Run(() => Verify(credential));

    public async Task<AccountError> UpdateProfileAsync(string name, string description)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return AccountError.NameRequired;
        }

        var updated = Profile with
        {
            Name = name.Trim(),
            Description = description.Trim(),
            LastModifiedAt = _clock.GetUtcNow(),
        };
        return await TryAsync(async () =>
        {
            await SaveAsync(VaultDocuments.Profile, updated).ConfigureAwait(false);
            Profile = updated;
        }).ConfigureAwait(false);
    }

    public async Task<AccountError> SetPhotoAsync(Guid? photoId)
    {
        var previous = Profile.PhotoId;
        var updated = Profile with { PhotoId = photoId, LastModifiedAt = _clock.GetUtcNow() };
        var error = await TryAsync(async () =>
        {
            await SaveAsync(VaultDocuments.Profile, updated).ConfigureAwait(false);
            Profile = updated;
        }).ConfigureAwait(false);

        // Önce profil yazılır; yarıda kalırsa eski fotoğraf kaybolmaz.
        if (error == AccountError.None && previous is { } old && old != photoId)
        {
            Files.Artwork.Delete(old);
        }

        return error;
    }

    public async Task<AccountError> ChangePasswordAsync(CredentialKind slot, Credential proof, string newPassword)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(slot, CredentialKind.RecoveryKey);
        if (PasswordPolicy.Check(newPassword) is var policyError and not AccountError.None)
        {
            return policyError;
        }

        var error = await ChangeHeaderAsync(proof, () => _header.WithPassword(_key, slot, newPassword), new Credential(slot, newPassword))
            .ConfigureAwait(false);
        if (error == AccountError.None && slot == CredentialKind.Password)
        {
            // Ana parola değişti: "beni hatırla" eskisiyle sürmez, yeni parola bir kez yazılır.
            new RememberedSecrets(_secureStore).Forget(Id);
        }

        return error;
    }

    public async Task<AccountResult<IPendingRecoveryKey>> PrepareRecoveryKeyAsync(Credential proof)
    {
        var error = await Task.Run(() => Verify(proof)).ConfigureAwait(false);
        return error == AccountError.None
            ? AccountResult<IPendingRecoveryKey>.Ok(new PendingRecoveryKey(Id, RandomNumberGenerator.GetBytes(Security.RecoveryKey.Size)))
            : AccountResult<IPendingRecoveryKey>.Fail(error);
    }

    public Task<AccountError> ActivateRecoveryKeyAsync(IPendingRecoveryKey pending)
    {
        // Kullanıcı sırrını anahtarı hazırlarken kanıtladı; başka hesabın anahtarı burada kabul edilmez.
        var key = pending is PendingRecoveryKey own && own.AccountId == Id ? own.Key : throw new ArgumentException("Geçersiz anahtar.");
        return ChangeHeaderAsync(
            proof: null, () => _header.WithRecoveryKey(_key, key), new Credential(CredentialKind.RecoveryKey, pending.RecoveryKey));
    }

    public Task<AccountError> RevokeDeviceAsync(Guid deviceId) => TryAsync(async () =>
    {
        IReadOnlyList<TrustedDevice> devices = [.. Devices.Select(device =>
            device.Id == deviceId && device.RevokedAt is null ? device with { RevokedAt = _clock.GetUtcNow() } : device)];
        await SaveAsync(VaultDocuments.Devices, devices).ConfigureAwait(false);
        Devices = devices;
        if (deviceId == _device?.Id)
        {
            new RememberedSecrets(_secureStore).Forget(Id);
        }
    });

    public bool RememberForNextStart() => CurrentDeviceId is not null && _ticket.Save(Id, _key);

    public IReadOnlyList<IntegrityFinding> TakeStartupFindings() => _vault.TakeStartupFindings();

    public Task<StorageUsage> MeasureAsync(CancellationToken cancellationToken = default) =>
        Task.Run(() => StorageMeter.Measure(Folder, AccountFiles.List(Folder).Own), cancellationToken);

    public async Task<IReadOnlyList<IntegrityFinding>> InspectAllAsync(CancellationToken cancellationToken = default)
    {
        var findings = new List<IntegrityFinding>(await _vault.VerifyAllAsync(cancellationToken).ConfigureAwait(false));
        await _securityLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (await _headers.VerifyAsync(_header, _key).ConfigureAwait(false) is { } finding)
            {
                findings.Add(finding);
            }
        }
        finally
        {
            _securityLock.Release();
        }

        // Medyanın denetimi dakikalar sürebilir; kütüphane ondan sonra okunur ki bu sırada eklenen veya silinen şarkı sorun sanılmasın.
        var media = await Task.Run(() => FileInspector.VerifyMedia(Files, ThrowIfUnavailable, cancellationToken), cancellationToken).ConfigureAwait(false);

        // Ayrı bir okuyucu kullanılır; açık kütüphanenin "son bilinen içerik" bilgisi değişmez.
        var library = await new EncryptedLibraryRepository(_vault).LoadAsync(cancellationToken).ConfigureAwait(false);
        if (library.Status == LibraryLoadStatus.Loaded)
        {
            findings.AddRange(await Task.Run(
                () => FileInspector.Inspect(Files.Artwork, Files.Lyrics, library.Data, Profile.PhotoId)
                    .Concat(FileInspector.InspectMedia(Files, media, library.Data)).ToList(), cancellationToken).ConfigureAwait(false));
        }

        return findings;
    }

    /// <summary>
    /// İlk müzik veya video diske yazılmadan önce hesabı yeni biçime geçirir: onu tanımayan eski Mulip, dosyaları sessizce yok saymak
    /// yerine hesabın daha yeni olduğunu söyler (Belge 03 §5).
    /// </summary>
    /// <exception cref="IOException">Başlık yazılamadı veya hesap kilitli; medya da yazılmamalıdır.</exception>
    internal void EnsureMediaFormat()
    {
        if (_header.SupportsMedia)
        {
            return;
        }

        _securityLock.Wait();
        try
        {
            if (_isClosed || !_headers.Exists())
            {
                throw new IOException("Hesap kapalı veya klasörü bulunamadı.");
            }

            if (!_header.SupportsMedia)
            {
                var updated = _header.WithMedia(_key);
                _headers.WriteAsync(updated).GetAwaiter().GetResult();
                _header = updated;
            }
        }
        finally
        {
            _securityLock.Release();
        }
    }

    /// <summary>Okunamayan bir dosyanın tek başına mı bozuk olduğunu, yoksa hesabın tamamının mı kaybolduğunu ayırır.</summary>
    /// <exception cref="IOException">Hesap kilitli veya klasörüne erişilemiyor.</exception>
    internal void ThrowIfUnavailable()
    {
        if (_isClosed || !_headers.Exists())
        {
            throw new IOException("Hesap kapalı veya klasörüne erişilemiyor.");
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _securityLock.WaitAsync().ConfigureAwait(false);
        try
        {
            await _vault.CloseAsync().ConfigureAwait(false);
            Files.Close();
        }
        finally
        {
            // Yukarıda ne olursa olsun anahtar bellekte kalmaz.
            _key.Dispose();
            _isClosed = true;
            _securityLock.Release();
        }
    }

    /// <summary>Yeni zarfı önce bellekte sınar; sınav geçmeden eski başlık değişmez (Belge 03 §2 ve §6).</summary>
    private async Task<AccountError> ChangeHeaderAsync(Credential? proof, Func<AccountHeader> change, Credential newCredential)
    {
        await _securityLock.WaitAsync().ConfigureAwait(false);
        try
        {
            return await Task.Run(async () =>
            {
                if (proof is not null && Verify(proof) is var error and not AccountError.None)
                {
                    return error;
                }

                if (!_headers.Exists())
                {
                    return AccountError.FolderMissing;
                }

                var updated = change();
                if (!Unlocks(AccountHeader.TryParse(updated.Serialize()), newCredential))
                {
                    throw new CryptographicException("Yeni anahtar zarfı doğrulanamadı.");
                }

                return await TryAsync(async () =>
                {
                    await _headers.WriteAsync(updated).ConfigureAwait(false);
                    _header = updated;
                }).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        finally
        {
            _securityLock.Release();
        }
    }

    private AccountError Verify(Credential proof) =>
        proof.Kind == CredentialKind.RecoveryKey && Security.RecoveryKey.TryParse(proof.Secret) is null
            ? AccountError.RecoveryKeyMistyped
            : Unlocks(_header, proof) ? AccountError.None : AccountError.WrongCredential;

    private bool Unlocks(AccountHeader? header, Credential credential)
    {
        using var opened = header?.TryUnlock(credential);
        return opened is not null && CryptographicOperations.FixedTimeEquals(opened.Bytes, _key.Bytes);
    }

    private static async Task<T?> ReadAsync<T>(AccountVault vault, string name)
        where T : class =>
        await vault.ReadAsync(name).ConfigureAwait(false) is { } content ? VaultDocument<T>.Parse(content) : null;

    private Task SaveAsync<T>(string name, T value)
        where T : class =>
        _vault.CommitAsync(new Dictionary<string, byte[]> { [name] = VaultDocument<T>.Serialize(value) });

    private static async Task<AccountError> TryAsync(Func<Task> save)
    {
        try
        {
            await save().ConfigureAwait(false);
            return AccountError.None;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountError.StorageFailed;
        }
    }

    private sealed class PendingRecoveryKey(Guid accountId, byte[] key) : IPendingRecoveryKey
    {
        public Guid AccountId => accountId;

        public byte[] Key => key;

        public string RecoveryKey { get; } = Security.RecoveryKey.Format(key);
    }
}
