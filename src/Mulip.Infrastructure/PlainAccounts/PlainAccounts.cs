using System.Collections.Concurrent;
using System.Security.Cryptography;
using Mulip.Application.Accounts;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Security;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>Şifresiz hesapları kurar, açar, taşır ve siler (Belge 01 §3.1, Aşama 13).</summary>
public sealed class PlainAccounts(ISecureKeyStore secureStore, TimeProvider clock) : IPlainAccounts
{
    private readonly RememberedSecrets _remembered = new(secureStore);

    /// <summary>Çıkılıp kilitlenmemiş hesapların parola zarfı özetleri; yalnız bellektedir (1.1.2).</summary>
    private readonly ConcurrentDictionary<Guid, byte[]> _unlocked = new();

    /// <summary>Testler her adımda çökmeyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    /// <summary>Testler dolu diski buradan canlandırır.</summary>
    internal Func<string, long?> MeasureSpace { get; set; } = folder => DiskSpace.Of(folder).Available;

    public async Task<(AccountError Error, PlainAccountCard? Card)> ReadCardAsync(string folder)
    {
        var (error, document) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
        return (error, document?.Card);
    }

    public IFileStore ArtworkOf(string folder) => PlainAccount.ArtworkIn(new PlainFolderLayout(folder));

    public Task<AccountResult<IPlainAccount>> CreateAsync(NewPlainAccount account, string folder) => Task.Run(async () =>
    {
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.FolderNotEmpty);
        }

        try
        {
            Directory.CreateDirectory(folder);
            var id = Guid.NewGuid();
            var now = clock.GetUtcNow();
            await new JsonPreferencesStore(new PlainFolderLayout(folder).SettingsFile).SaveAsync(account.Preferences).ConfigureAwait(false);

            // Hesap belgesi en son yazılır; varlığı klasörün tamamlanmış bir hesap olduğunu gösterir.
            var document = PlainAccountDocument.Create(
                id, new AccountProfile { Name = account.Name, CreatedAt = now, LastModifiedAt = now }, PlainLockDocument.Seal(id, account.Lock));
            await document.WriteAsync(folder).ConfigureAwait(false);
            return AccountResult<IPlainAccount>.Ok(await PlainAccount.OpenAsync(folder, document, clock).ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountResult<IPlainAccount>.Fail(DiskSpaceError(exception));
        }
    });

    public Task<AccountResult<IPlainAccount>> OpenAsync(Guid id, string folder, string? password) =>
        OpenAsync(id, folder, current => !string.IsNullOrEmpty(password) && current.Unlocks(id, password));

    public bool Remember(IPlainAccount account) =>
        ((PlainAccount)account).LockFingerprint is { } fingerprint && _remembered.Save(account.Id, RememberedKind.PlainLock, fingerprint);

    public void KeepUnlocked(IPlainAccount account)
    {
        if (((PlainAccount)account).LockFingerprint is { } fingerprint)
        {
            _unlocked[account.Id] = fingerprint;
        }
    }

    public void ForgetUnlocked(Guid id) => _unlocked.TryRemove(id, out _);

    public Task<bool> OpensWithoutPasswordAsync(Guid id, string folder) => Task.Run(async () =>
        await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false) is (AccountError.None, { Lock: { } current } document)
        && document.AccountId == id && OpensWithoutPassword(id, current));

    public async Task<AccountResult<IPlainAccount>> OpenRememberedAsync(Guid id, string folder)
    {
        var opened = await OpenAsync(id, folder, current => OpensWithoutPassword(id, current)).ConfigureAwait(false);
        ForgetUnlocked(id);
        return opened;
    }

    private bool OpensWithoutPassword(Guid id, PlainLockDocument current) =>
        (_unlocked.TryGetValue(id, out var kept) && CryptographicOperations.FixedTimeEquals(kept, current.Fingerprint()))
        || _remembered.Load(id, RememberedKind.PlainLock) is { } saved && CryptographicOperations.FixedTimeEquals(saved, current.Fingerprint());

    private Task<AccountResult<IPlainAccount>> OpenAsync(Guid id, string folder, Func<PlainLockDocument, bool> unlocks) => Task.Run(async () =>
    {
        var (error, document) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
        if (document is null)
        {
            return AccountResult<IPlainAccount>.Fail(error);
        }

        if (document.AccountId != id)
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.DifferentAccount);
        }

        if (document.Lock is { } current && !unlocks(current))
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.WrongCredential);
        }

        try
        {
            return AccountResult<IPlainAccount>.Ok(await PlainAccount.OpenAsync(folder, document, clock).ConfigureAwait(false));
        }
        catch (VaultAlreadyOpenException)
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.AlreadyOpen);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account", exception);
            return AccountResult<IPlainAccount>.Fail(AccountError.StorageFailed);
        }
    });

    public Task<AccountError> ResetPasswordAsync(Guid id, string folder, string answer, string? newPassword) => Task.Run(async () =>
    {
        // Hesap başka pencerede açıksa o pencere eski belgeyi yeniden yazabilirdi; değişiklik kaybolmasın diye beklenir.
        FileStream lockFile;
        try
        {
            lockFile = PlainAccount.AcquireLock(folder);
        }
        catch (VaultAlreadyOpenException)
        {
            return AccountError.AlreadyOpen;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Directory.Exists(folder) ? AccountError.StorageFailed : AccountError.FolderMissing;
        }

        await using (lockFile)
        {
            var (error, document) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
            if (document is null)
            {
                return error;
            }

            if (document.AccountId != id)
            {
                return AccountError.DifferentAccount;
            }

            if (document.Lock is not { } current)
            {
                return AccountError.None;
            }

            if (!current.Answers(id, answer))
            {
                return AccountError.WrongAnswer;
            }

            try
            {
                await (document with { Lock = string.IsNullOrEmpty(newPassword) ? null : current.WithPassword(id, newPassword) })
                    .WriteAsync(folder).ConfigureAwait(false);
                return AccountError.None;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("account", exception);
                return AccountError.StorageFailed;
            }
        }
    });

    public Task<AccountResult<IPlainAccount>> CopyAsync(
        IPlainAccount account, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var source = (PlainAccount)account;
        try
        {
            var (own, _) = PlainAccountFiles.List(source.Folder);
            var files = own.Where(path => !PlainAccountFiles.IsTransient(path)).Select(path => (Path: path, Size: new FileInfo(Path.Combine(source.Folder, path)).Length)).ToList();
            var total = files.Sum(file => file.Size);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(folder.Draft))!);
            if (MeasureSpace(Path.GetDirectoryName(Path.GetFullPath(folder.Draft))!) is { } free && free < total)
            {
                return AccountResult<IPlainAccount>.Fail(AccountError.NotEnoughSpace);
            }

            Directory.CreateDirectory(folder.Draft);
            var done = 0L;

            // Hesap belgesi en son kopyalanır: taslakta bulunması kopyanın tamamlandığını gösterir.
            foreach (var file in files.OrderBy(file => file.Path == PlainAccountDocument.FileName))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var target = Path.Combine(folder.Draft, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                var copied = await CopyFileAsync(Path.Combine(source.Folder, file.Path), target, cancellationToken).ConfigureAwait(false);
                var actual = await HashAsync(target, cancellationToken).ConfigureAwait(false);
                if (!copied.AsSpan().SequenceEqual(actual))
                {
                    throw new IOException("Kopyalanan dosya doğrulanamadı.");
                }

                done += file.Size;
                progress?.Report(total == 0 ? 1 : (double)done / total);
                StepReached?.Invoke("file");
            }

            var (_, written) = await PlainAccountDocument.ReadAsync(folder.Draft).ConfigureAwait(false);
            if (written?.AccountId != source.Id)
            {
                throw new IOException("Yeni klasörün hesap belgesi doğrulanamadı.");
            }

            StepReached?.Invoke("ready");
            cancellationToken.ThrowIfCancellationRequested();
            Directory.Move(folder.Draft, folder.Path);

            // Diske aktarılan bu yazım, ad değişikliğinin de diske inmesini sağlar; eskisi ancak bundan sonra silinebilir.
            await written.WriteAsync(folder.Path).ConfigureAwait(false);
            StepReached?.Invoke("moved");
            return AccountResult<IPlainAccount>.Ok(await PlainAccount.OpenAsync(folder.Path, written, clock).ConfigureAwait(false));
        }
        catch (OperationCanceledException)
        {
            return AccountResult<IPlainAccount>.Fail(AccountError.Cancelled);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("account-copy", exception);
            return AccountResult<IPlainAccount>.Fail(DiskSpaceError(exception));
        }
    });

    public Task<FolderRemoval> RemoveFolderAsync(Guid accountId, string folder) =>
        Task.Run(() => PlainAccountFiles.RemoveAsync(accountId, folder, StepReached));

    private static AccountError DiskSpaceError(Exception exception) =>
        exception is IOException io && DiskSpace.IsFull(io) ? AccountError.NotEnoughSpace : AccountError.StorageFailed;

    private static async Task<byte[]> CopyFileAsync(string source, string target, CancellationToken cancellationToken)
    {
        await using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 1, FileOptions.Asynchronous);
        await using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.Asynchronous);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[1 << 20];
        while (await input.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is var read and > 0)
        {
            hash.AppendData(buffer, 0, read);
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        output.Flush(flushToDisk: true);
        return hash.GetHashAndReset();
    }

    private static async Task<byte[]> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.Asynchronous);
        return await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
    }
}
