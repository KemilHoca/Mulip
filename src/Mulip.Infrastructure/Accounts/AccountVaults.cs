using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Diagnostics;
using Mulip.Application.Security;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesap klasörlerini oluşturur, tanır ve açar. Yavaş anahtar türetme arka planda çalışır.</summary>
public sealed class AccountVaults(ISecureKeyStore secureStore, IBootIdentity boot, TimeProvider clock) : IAccountVaults
{
    private readonly SessionTicket _ticket = new(secureStore, boot);

    /// <summary>Testler taşıma, yenileme ve silmenin her adımında kesintiyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    /// <summary>Testler dolu diski buradan canlandırır.</summary>
    internal Func<string, long?> MeasureSpace { get; set; } = path => DiskSpace.Of(path).Available;

    public async Task<(AccountError Error, Guid Id)> IdentifyAsync(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return (AccountError.FolderMissing, default);
        }

        try
        {
            var headers = new HeaderStore(folder);
            return await headers.ReadAsync().ConfigureAwait(false) is { } header
                ? (AccountError.None, header.AccountId)
                : (headers.Exists() ? AccountError.HeaderDamaged : AccountError.NotAnAccount, default);
        }
        catch (NewerFormatException)
        {
            return (AccountError.NewerVersion, default);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return (AccountError.StorageFailed, default);
        }
    }

    public Task<IPendingAccount> PrepareAsync(NewAccount account) => Task.Run<IPendingAccount>(() =>
    {
        var id = Guid.NewGuid();
        var key = MasterKey.Generate();
        var recoveryKey = RandomNumberGenerator.GetBytes(RecoveryKey.Size);
        var header = AccountHeader.Create(key, id, clock.GetUtcNow(), account.Password, account.BackupPassword, recoveryKey);
        var pending = new PendingAccount(header, key, RecoveryKey.Format(recoveryKey), account);
        CryptographicOperations.ZeroMemory(recoveryKey);
        return pending;
    });

    public async Task<AccountResult<IAccountSession>> CreateAsync(
        IPendingAccount pending, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var account = (PendingAccount)pending;
        var folder = account.Request.Folder;
        if (Directory.Exists(folder) || File.Exists(folder))
        {
            return AccountResult<IAccountSession>.Fail(AccountError.FolderNotEmpty);
        }

        // Hesap yan klasörde hazırlanıp sınanır, sonra adı değiştirilir; yarım hesap asla görünmez.
        // Yedekten kurulumda bu klasör önceden silinecekler listesine yazılmıştır; çökerse sonraki açılışta silinir.
        var workFolder = AccountService.DraftOf(folder);
        if (Directory.Exists(workFolder))
        {
            return AccountResult<IAccountSession>.Fail(AccountError.FolderNotEmpty);
        }

        try
        {
            await Task.Run(() => VerifySecrets(account), cancellationToken).ConfigureAwait(false);
            Directory.CreateDirectory(workFolder);
            await new HeaderStore(workFolder).WriteAsync(account.Header).ConfigureAwait(false);
            if (account.Backup is null)
            {
                await AccountVault.CreateAsync(workFolder, account.Id, account.Key, InitialDocuments(account.Request), clock)
                    .ConfigureAwait(false);
            }
            else
            {
                await Task.Run(() => RestoredAccountWriter.WriteAsync(workFolder, account, clock, progress, cancellationToken), cancellationToken)
                    .ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(workFolder, folder);
        }
        catch (OperationCanceledException)
        {
            TryDeleteWorkFolder(workFolder);
            return AccountResult<IAccountSession>.Fail(AccountError.Cancelled);
        }
        catch (BackupException exception)
        {
            TryDeleteWorkFolder(workFolder);
            return AccountResult<IAccountSession>.Fail(exception.Error switch
            {
                BackupError.NotEnoughSpace => AccountError.NotEnoughSpace,
                BackupError.NewerVersion => AccountError.NewerVersion,
                _ => AccountError.DataDamaged,
            });
        }
        catch (IOException exception) when (DiskSpace.IsFull(exception))
        {
            TryDeleteWorkFolder(workFolder);
            return AccountResult<IAccountSession>.Fail(AccountError.NotEnoughSpace);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            TryDeleteWorkFolder(workFolder);
            return AccountResult<IAccountSession>.Fail(AccountError.StorageFailed);
        }

        return await OpenCoreAsync(folder, account.Header, MasterKey.From(account.Key.Bytes), finding: null, registerDevice: true)
            .ConfigureAwait(false);
    }

    public async Task<AccountResult<IAccountSession>> OpenAsync(Guid id, string folder, Credential credential)
    {
        if (credential.Kind == CredentialKind.RecoveryKey && RecoveryKey.TryParse(credential.Secret) is null)
        {
            return AccountResult<IAccountSession>.Fail(AccountError.RecoveryKeyMistyped);
        }

        var (error, actualId) = await IdentifyAsync(folder).ConfigureAwait(false);
        if (error != AccountError.None || actualId != id)
        {
            return AccountResult<IAccountSession>.Fail(error != AccountError.None ? error : AccountError.DifferentAccount);
        }

        try
        {
            var unlocked = await Task.Run(() => new HeaderStore(folder).UnlockAsync(header => header.TryUnlock(credential)))
                .ConfigureAwait(false);
            return unlocked is var (header, key, finding)
                ? await OpenCoreAsync(folder, header, key, finding, registerDevice: true).ConfigureAwait(false)
                : AccountResult<IAccountSession>.Fail(AccountError.WrongCredential);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountResult<IAccountSession>.Fail(AccountError.StorageFailed);
        }
    }

    public async Task<IAccountSession?> TryResumeAsync(Func<Guid, string?> findFolder)
    {
        if (_ticket.Consume() is not var (id, key))
        {
            return null;
        }

        using (key)
        {
            if (findFolder(id) is not { } folder || await IdentifyAsync(folder).ConfigureAwait(false) != (AccountError.None, id))
            {
                return null;
            }

            try
            {
                var unlocked = await new HeaderStore(folder)
                    .UnlockAsync(header => header.IsSignedBy(key) ? MasterKey.From(key.Bytes) : null).ConfigureAwait(false);
                if (unlocked is not var (header, openedKey, finding))
                {
                    return null;
                }

                var session = (await OpenCoreAsync(folder, header, openedKey, finding, registerDevice: false).ConfigureAwait(false)).Value;
                if (session is null || session.CurrentDeviceId is not null)
                {
                    return session;
                }

                // Cihazın yetkisi kaldırılmış: oturum sürdürülmez, parola istenir.
                await session.DisposeAsync().ConfigureAwait(false);
                return null;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("account", exception);
                return null;
            }
        }
    }

    public void ForgetSession() => _ticket.Forget();

    public void ForgetDevice(Guid accountId) => DeviceIdentity.Forget(secureStore, accountId);

    public Task<AccountResult<IAccountSession>> CopyAsync(
        IAccountSession account, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var source = (AccountSession)account;
        return TransferAsync(
            folder, source.Header, source.Key,
            () => AccountTransfer.CopyAsync(source, folder.Draft, MeasureSpace, StepReached, progress, cancellationToken), cancellationToken);
    }

    public async Task<AccountResult<IPendingAccount>> PrepareRenewalAsync(IAccountSession account, string password, string backupPassword)
    {
        var session = (AccountSession)account;
        try
        {
            if (await AccountTransfer.NeedsRepairAsync(session).ConfigureAwait(false))
            {
                return AccountResult<IPendingAccount>.Fail(AccountError.NeedsRepair);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountResult<IPendingAccount>.Fail(AccountError.StorageFailed);
        }

        foreach (var credential in new Credential[] { new(CredentialKind.Password, password), new(CredentialKind.BackupPassword, backupPassword) })
        {
            if (await session.VerifyAsync(credential).ConfigureAwait(false) is var error and not AccountError.None)
            {
                return AccountResult<IPendingAccount>.Fail(error);
            }
        }

        return AccountResult<IPendingAccount>.Ok(await Task.Run(() =>
        {
            var key = MasterKey.Generate();
            var recoveryKey = RandomNumberGenerator.GetBytes(RecoveryKey.Size);
            var header = AccountHeader.Create(key, session.Id, session.Header.CreatedAt, password, backupPassword, recoveryKey, session.Header.SupportsMedia);
            var pending = new PendingAccount(
                header, key, RecoveryKey.Format(recoveryKey), new NewAccount(session.Profile.Name, password, backupPassword, session.Folder));
            CryptographicOperations.ZeroMemory(recoveryKey);
            return pending;
        }).ConfigureAwait(false));
    }

    public Task<AccountResult<IAccountSession>> RenewAsync(
        IAccountSession account, IPendingAccount renewed, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var (source, pending) = ((AccountSession)account, (PendingAccount)renewed);
        if (pending.Id != source.Id || pending.Backup is not null)
        {
            throw new ArgumentException("Bu anahtar başka bir hesaba hazırlandı.", nameof(renewed));
        }

        // Hazırlıktan sonra ilk şarkı eklenmiş olabilir.
        var header = source.Header.SupportsMedia && !pending.Header.SupportsMedia ? pending.Header.WithMedia(pending.Key) : pending.Header;
        return TransferAsync(
            folder, header, pending.Key,
            async () =>
            {
                VerifySecrets(pending);
                await AccountTransfer.RenewAsync(source, pending, header, folder.Draft, MeasureSpace, clock, StepReached, progress, cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken);
    }

    public Task<FolderRemoval> RemoveFolderAsync(Guid accountId, string folder) =>
        Task.Run(() => AccountFiles.RemoveAsync(accountId, folder, StepReached));

    /// <summary>Kopyayı taslak klasörde hazırlatır, adını verir ve gerçekten açar. Artıkları çağıran siler.</summary>
    private async Task<AccountResult<IAccountSession>> TransferAsync(
        NewFolder folder, AccountHeader header, MasterKey key, Func<Task> write, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Run(write, CancellationToken.None).ConfigureAwait(false);
            if (await new HeaderStore(folder.Draft).ReadAsync().ConfigureAwait(false) is not { } written || !written.IsSignedBy(key))
            {
                throw new IOException("Yeni klasörün başlığı doğrulanamadı.");
            }

            StepReached?.Invoke("ready");
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(folder.Draft, folder.Path);

            // Diske aktarılan bu yazım, ad değişikliğinin de diske inmesini sağlar; eskisi ancak bundan sonra silinebilir.
            await new HeaderStore(folder.Path).WriteAsync(header).ConfigureAwait(false);
            StepReached?.Invoke("moved");
        }
        catch (Exception exception)
        {
            AccountError? error = exception switch
            {
                OperationCanceledException => AccountError.Cancelled,
                AccountNeedsRepairException or VaultDamagedException => AccountError.NeedsRepair,
                BackupException { Error: BackupError.NotEnoughSpace } => AccountError.NotEnoughSpace,
                IOException io when DiskSpace.IsFull(io) => AccountError.NotEnoughSpace,
                IOException or UnauthorizedAccessException or InvalidDataException => AccountError.StorageFailed,
                _ => null,
            };
            if (error is null)
            {
                throw;
            }

            if (error == AccountError.StorageFailed)
            {
                Errors.Report("account-transfer", exception);
            }

            return AccountResult<IAccountSession>.Fail(error.Value);
        }

        return await OpenCoreAsync(folder.Path, header, MasterKey.From(key.Bytes), finding: null, registerDevice: false).ConfigureAwait(false);
    }

    private async Task<AccountResult<IAccountSession>> OpenCoreAsync(
        string folder, AccountHeader header, MasterKey key, Application.Integrity.IntegrityFinding? finding, bool registerDevice)
    {
        try
        {
            var session = await AccountSession.OpenAsync(folder, header, key, new HeaderStore(folder), _ticket, secureStore, clock)
                .ConfigureAwait(false);
            if (finding is not null)
            {
                session.AddStartupFinding(finding);
            }

            if (registerDevice)
            {
                await session.EnsureCurrentDeviceAsync().ConfigureAwait(false);
            }

            return AccountResult<IAccountSession>.Ok(session);
        }
        catch (Exception exception)
        {
            key.Dispose();
            AccountError? error = exception switch
            {
                VaultAlreadyOpenException => AccountError.AlreadyOpen,
                NewerFormatException => AccountError.NewerVersion,
                VaultDamagedException or JsonException => AccountError.DataDamaged,
                IOException or UnauthorizedAccessException => AccountError.StorageFailed,
                _ => null,
            };
            if (error is null)
            {
                throw;
            }

            return AccountResult<IAccountSession>.Fail(error.Value);
        }
    }

    /// <summary>Üç sırrın üçü de aynı ana anahtarı açmadan hesap diske yazılmaz.</summary>
    private static void VerifySecrets(PendingAccount account)
    {
        foreach (var credential in new Credential[]
        {
            new(CredentialKind.Password, account.Request.Password),
            new(CredentialKind.BackupPassword, account.Request.BackupPassword),
            new(CredentialKind.RecoveryKey, account.RecoveryKey),
        })
        {
            // Aynı hesap yeniden kurulurken yedekleme zarfı yedekten gelir; yedek zaten onunla açılmıştır.
            if (credential.Kind == CredentialKind.BackupPassword && account.Backup is { } backup && backup.AccountId == account.Id)
            {
                continue;
            }

            using var key = account.Header.TryUnlock(credential);
            if (key is null || !CryptographicOperations.FixedTimeEquals(key.Bytes, account.Key.Bytes))
            {
                throw new CryptographicException($"Anahtar zarfı doğrulanamadı: {credential.Kind}");
            }
        }
    }

    private Dictionary<string, byte[]> InitialDocuments(NewAccount account)
    {
        var now = clock.GetUtcNow();
        var documents = EncryptedLibraryRepository.Serialize(LibraryData.Empty);
        documents[VaultDocuments.Profile] = VaultDocument<AccountProfile>.Serialize(
            new AccountProfile { Name = account.Name.Trim(), CreatedAt = now, LastModifiedAt = now });
        documents[VaultDocuments.Settings] = VaultDocument<AppPreferences>.Serialize(account.Preferences);
        return documents;
    }

    private static void TryDeleteWorkFolder(string workFolder)
    {
        try
        {
            if (Directory.Exists(workFolder))
            {
                Directory.Delete(workFolder, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            // Asıl hata bildirilir; kalan klasör hesap olarak görünmez.
        }
    }

}

/// <param name="backup">Boşsa hesap boş kütüphaneyle kurulur. Yedeği açan kapatır.</param>
internal sealed class PendingAccount(
    AccountHeader header, MasterKey key, string recoveryKey, NewAccount request, BackupReader? backup = null) : IPendingAccount
{
    public Guid Id => header.AccountId;

    public string Folder => request.Folder;

    public string RecoveryKey => recoveryKey;

    public AccountHeader Header => header;

    public MasterKey Key => key;

    public NewAccount Request => request;

    public BackupReader? Backup => backup;

    public void Dispose() => key.Dispose();
}
