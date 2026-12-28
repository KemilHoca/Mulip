using System.Security.Cryptography;
using Mulip.Application.Accounts;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesabın onarılması gereken bozuk dosyası var; anahtar yenilenmez.</summary>
internal sealed class AccountNeedsRepairException() : Exception("Hesapta onarılmamış bozuk dosya var.");

/// <summary>
/// Açık hesabın tam bir kopyasını başka bir klasöre yazar ve doğrular: taşımada dosyalar olduğu gibi, anahtar yenilemede
/// yeni ana anahtarla. Kaynak klasör değişmez.
/// </summary>
internal static class AccountTransfer
{
    public static async Task CopyAsync(
        AccountSession account, string folder, Func<string, long?> measureSpace, Action<string>? stepReached,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        // Başlık en sona kalır; yarım kopya hesap sayılmaz.
        var files = AccountFiles.List(account.Folder).Own
            .Where(path => path != AccountFiles.LockFile && !AccountFiles.IsWork(path) && !path.EndsWith(".tmp", StringComparison.Ordinal))
            .OrderBy(path => Path.GetFileName(path) == AccountVault.HeaderFile)
            .Select(path => (Path: path, Size: new FileInfo(Path.Combine(account.Folder, path)).Length)).ToList();
        var (total, done) = (Math.Max(1, files.Sum(file => file.Size)), 0L);
        EnsureSpace(folder, total, measureSpace);

        Directory.CreateDirectory(folder);
        for (var i = 0; i < files.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var target = Path.Combine(folder, files[i].Path);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var hash = await CopyFileAsync(Path.Combine(account.Folder, files[i].Path), target, cancellationToken).ConfigureAwait(false);
            stepReached?.Invoke("copy");
            if (!(await HashAsync(target, cancellationToken).ConfigureAwait(false)).AsSpan().SequenceEqual(hash))
            {
                throw new IOException("Kopyalanan dosya doğrulanamadı.");
            }

            done += files[i].Size;
            progress?.Report((double)done / total);
        }
    }

    /// <summary>Bütün belge ve dosyaları çözüp yeni anahtarla yazar, sonra diskten yeniden okuyup karşılaştırır.</summary>
    public static async Task RenewAsync(
        AccountSession account, PendingAccount renewed, AccountHeader header, string folder, Func<string, long?> measureSpace, TimeProvider clock,
        Action<string>? stepReached, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (await NeedsRepairAsync(account, cancellationToken).ConfigureAwait(false))
        {
            throw new AccountNeedsRepairException();
        }

        var target = new AccountFileStores(folder, account.Id, renewed.Key);
        var files = account.Files.List();
        var (total, done) = (Math.Max(1, files.Sum(account.Files.SizeOf)), 0L);
        EnsureSpace(folder, (2 * account.Vault.Files.Sum(file => file.Size)) + total, measureSpace);

        var documents = new Dictionary<string, byte[]>();
        foreach (var file in account.Vault.Files)
        {
            documents[file.Name] = await account.Vault.ReadAsync(file.Name, cancellationToken).ConfigureAwait(false)
                ?? throw new VaultDamagedException(file.Name);
        }

        // Eski yedekler tanınsın diye eski anahtarın kendisi değil, geri döndürülemeyen özeti saklanır.
        documents[VaultDocuments.FormerKeys] = KeyLineage.Serialize(
            [.. await KeyLineage.ReadAsync(account.Vault.ReadAsync, cancellationToken).ConfigureAwait(false), KeyLineage.IdOf(account.Key, account.Id)]);

        Directory.CreateDirectory(folder);
        await new HeaderStore(folder).WriteAsync(header).ConfigureAwait(false);
        await AccountVault.CreateAsync(folder, account.Id, renewed.Key, documents, clock).ConfigureAwait(false);
        stepReached?.Invoke("documents");

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                target.Save(file, account.Files.ExtensionOf(file), () => account.Files.Open(file), cancellationToken);
            }
            catch (IOException exception) when (exception.InnerException is CryptographicException or NewerFormatException)
            {
                // Bozuk medya burada, yeniden şifrelenirken anlaşılır; önceden ayrıca okumak süreyi ikiye katlardı.
                throw new AccountNeedsRepairException();
            }

            stepReached?.Invoke("file");
            done += account.Files.SizeOf(file);
            progress?.Report(Math.Min(1, (double)done / total));
        }

        using var vault = await AccountVault.OpenAsync(folder, account.Id, renewed.Key, clock).ConfigureAwait(false);
        foreach (var (name, content) in documents)
        {
            EnsureSame(content, await vault.ReadAsync(name, cancellationToken).ConfigureAwait(false));
        }
    }

    /// <summary>Bozuk dosyanın içeriği yeni anahtara taşınamaz. Hiç bulunmayan görsel engel değildir; kaybolacak bir şey yoktur.</summary>
    public static async Task<bool> NeedsRepairAsync(AccountSession account, CancellationToken cancellationToken = default)
    {
        try
        {
            foreach (var file in account.Vault.Files)
            {
                _ = await account.Vault.ReadAsync(file.Name, cancellationToken).ConfigureAwait(false);
            }

            foreach (var file in account.Files.List().Where(file => !file.IsMedia))
            {
                cancellationToken.ThrowIfCancellationRequested();
                account.Files.Open(file).Dispose();
            }

            return false;
        }
        catch (Exception exception) when (exception is VaultDamagedException or InvalidDataException)
        {
            return true;
        }
    }

    private static void EnsureSpace(string folder, long needed, Func<string, long?> measureSpace)
    {
        if (measureSpace(folder) is { } available && available < needed)
        {
            throw new BackupException(Application.Backup.BackupError.NotEnoughSpace);
        }
    }

    private static void EnsureSame(byte[] expected, byte[]? actual)
    {
        if (!expected.AsSpan().SequenceEqual(actual))
        {
            throw new IOException("Yeniden şifrelenen dosya doğrulanamadı.");
        }
    }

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
