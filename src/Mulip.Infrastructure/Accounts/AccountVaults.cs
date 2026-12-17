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
        var workFolder = $"{folder}.creating-{Guid.NewGuid():N}";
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

    public string RecoveryKey => recoveryKey;

    public AccountHeader Header => header;

    public MasterKey Key => key;

    public NewAccount Request => request;

    public BackupReader? Backup => backup;

    public void Dispose() => key.Dispose();
}
