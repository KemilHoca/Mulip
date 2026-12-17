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
            .Where(path => path != AccountFiles.LockFile && !path.EndsWith(".tmp", StringComparison.Ordinal))
            .OrderBy(path => Path.GetFileName(path) == AccountVault.HeaderFile)
            .Select(path => (Path: path, Size: new FileInfo(Path.Combine(account.Folder, path)).Length)).ToList();
        EnsureSpace(folder, files.Sum(file => file.Size), measureSpace);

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

            progress?.Report((double)(i + 1) / files.Count);
        }
    }

    /// <summary>Bütün belge, görsel ve sözleri çözüp yeni anahtarla yazar, sonra diskten yeniden okuyup karşılaştırır.</summary>
    public static async Task RenewAsync(
        AccountSession account, PendingAccount renewed, string folder, Func<string, long?> measureSpace, TimeProvider clock,
        Action<string>? stepReached, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (await NeedsRepairAsync(account, cancellationToken).ConfigureAwait(false))
        {
            throw new AccountNeedsRepairException();
        }

        var stores = new[]
        {
            (Source: account.ArtworkStore, Target: EncryptedFileStore.ForArtwork(folder, account.Id, renewed.Key)),
            (Source: account.LyricsStore, Target: EncryptedFileStore.ForLyrics(folder, account.Id, renewed.Key)),
        };
        var files = stores.SelectMany(store => store.Source.List().Select(id => (store.Source, store.Target, Id: id))).ToList();
        EnsureSpace(
            folder, (2 * account.Vault.Files.Sum(file => file.Size)) + files.Sum(file => file.Source.SizeOf(file.Id)), measureSpace);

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
        await new HeaderStore(folder).WriteAsync(renewed.Header).ConfigureAwait(false);
        await AccountVault.CreateAsync(folder, account.Id, renewed.Key, documents, clock).ConfigureAwait(false);
        stepReached?.Invoke("documents");

        for (var i = 0; i < files.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var content = Read(files[i].Source, files[i].Id);
            files[i].Target.Save(files[i].Id, content);
            stepReached?.Invoke("file");
            EnsureSame(content, Read(files[i].Target, files[i].Id));
            progress?.Report((double)(i + 1) / files.Count);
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

            foreach (var store in new[] { account.ArtworkStore, account.LyricsStore })
            {
                foreach (var id in store.List())
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    store.Open(id).Dispose();
                }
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

    private static byte[] Read(EncryptedFileStore store, Guid id)
    {
        using var stream = store.Open(id);
        var content = new byte[stream.Length];
        stream.ReadExactly(content);
        return content;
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
