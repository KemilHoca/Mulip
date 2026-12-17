using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Backup;

/// <summary>
/// Yedeği yeni bir hesap klasörüne yazar. Dosyalar bellekte çözülüp hedef hesabın anahtarıyla yeniden şifrelenir; çünkü
/// içerikleri hesabın kimliğine bağlıdır. Şifresiz hâlleri diske yazılmaz.
/// </summary>
internal static class RestoredAccountWriter
{
    public static async Task WriteAsync(
        string folder, PendingAccount account, TimeProvider clock, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var backup = account.Backup!;
        var isNew = backup.AccountId != account.Id;
        if (DiskSpace.Of(folder).Available is { } available && available < backup.Size)
        {
            throw new BackupException(BackupError.NotEnoughSpace);
        }

        // Bütünlük raporları eski klasöre aittir. Cihaz kayıtları ayrı bir hesaba taşınmaz.
        var documents = backup.Documents
            .Where(name => name != VaultDocuments.Integrity && !(isNew && name is VaultDocuments.Devices or VaultDocuments.FormerKeys))
            .ToDictionary(name => name, name => backup.ReadDocument(name)!);
        if (isNew)
        {
            var now = clock.GetUtcNow();
            documents[VaultDocuments.Profile] = VaultDocument<AccountProfile>.Serialize(Parse(documents) with
            {
                Name = account.Request.Name.Trim(),
                CreatedAt = now,
                LastModifiedAt = now,
            });
        }

        await AccountVault.CreateAsync(folder, account.Id, account.Key, documents, clock).ConfigureAwait(false);

        var artwork = EncryptedFileStore.ForArtwork(folder, account.Id, account.Key);
        var lyrics = EncryptedFileStore.ForLyrics(folder, account.Id, account.Key);
        var files = backup.Manifest.Files.Where(file => file.Kind != BackupFileKind.Document).ToList();
        for (var i = 0; i < files.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var store = files[i].Kind == BackupFileKind.Lyrics ? lyrics : artwork;
            store.Save(files[i].Id, backup.Read(files[i].Kind, "", files[i].Id)!);
            store.Open(files[i].Id).Dispose();
            progress?.Report((double)(i + 1) / files.Count);
        }

        await VerifyAsync(folder, account, clock, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Klasör, hesap olarak görünmeden önce gerçekten açılıp okunur.</summary>
    private static async Task VerifyAsync(string folder, PendingAccount account, TimeProvider clock, CancellationToken cancellationToken)
    {
        using var vault = await AccountVault.OpenAsync(folder, account.Id, account.Key, clock).ConfigureAwait(false);
        if (await AccountContentReader.ReadAsync(vault.ReadAsync, vault.Files.Select(file => file.Name), cancellationToken).ConfigureAwait(false) is null)
        {
            throw new BackupException(BackupError.Damaged);
        }
    }

    private static AccountProfile Parse(Dictionary<string, byte[]> documents)
    {
        try
        {
            return VaultDocument<AccountProfile>.Parse(documents[VaultDocuments.Profile]);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException)
        {
            throw new BackupException(BackupError.Damaged, exception);
        }
    }
}
