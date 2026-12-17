using System.Text.Json;
using Mulip.Application.Backup;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Backup;

/// <param name="Files">Yedekten alınacak görsel ve sözler.</param>
/// <param name="Obsolete">Birleştirmeden sonra hiçbir kaydın kullanmadığı dosyalar.</param>
internal sealed record PreparedMerge(
    BackupReader Backup, AccountContent Content, MergeReport Report, IReadOnlyList<ManagedFile> Files, IReadOnlyList<ManagedFile> Obsolete)
    : IPreparedMerge;

/// <summary>Uygulanan birleştirmenin dosyaları. Yalnız kimlik içerir; çökmeden sonra artıkları bulmaya yarar.</summary>
internal sealed record MergeJournal(string Staging, IReadOnlyList<ManagedFile> Files);

/// <summary>
/// Birleştirmeyi bölünmez uygular: hazırlık klasörü → anlık görüntü → günlük → yeni dosyalar → tek kasa kaydı → temizlik.
/// Kasa kaydından önceki her kesinti eski hesabı, sonraki her kesinti yeni hesabı bırakır.
/// </summary>
internal static class MergeTransaction
{
    private const string StagingPrefix = "merge-";

    private static readonly string JournalFile = Path.Combine("Operations", "merge.json");

    public static async Task ApplyAsync(
        AccountSession account, PreparedMerge merge, Action<string>? stepReached, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var staging = Path.Combine(account.Folder, "Operations", $"{StagingPrefix}{Guid.NewGuid():N}");
        var journal = new MergeJournal(Path.GetFileName(staging), [.. merge.Files, .. merge.Obsolete]);
        var isCommitted = false;
        try
        {
            Directory.CreateDirectory(staging);
            var (artwork, lyrics) = account.OpenStores(staging);
            for (var i = 0; i < merge.Files.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var file = merge.Files[i];
                var store = file.Kind == ManagedFileKind.Lyrics ? lyrics : artwork;
                store.Save(file.Id, merge.Backup.Read(KindOf(file), "", file.Id) ?? throw new BackupException(BackupError.Damaged));
                store.Open(file.Id).Dispose();
                progress?.Report(0.9 * (i + 1) / merge.Files.Count);
            }

            stepReached?.Invoke("staging");
            await account.Vault.SnapshotAsync().ConfigureAwait(false);
            stepReached?.Invoke("snapshot");
            cancellationToken.ThrowIfCancellationRequested();

            await AtomicFileWriter.WriteAsync(
                Path.Combine(account.Folder, JournalFile), JsonSerializer.SerializeToUtf8Bytes(journal, MulipJson.Options), CancellationToken.None).ConfigureAwait(false);
            stepReached?.Invoke("journal");
            foreach (var file in merge.Files)
            {
                if (file.Kind == ManagedFileKind.Lyrics)
                {
                    account.LyricsStore.TakeFrom(lyrics, file.Id);
                }
                else
                {
                    account.ArtworkStore.TakeFrom(artwork, file.Id);
                }

                stepReached?.Invoke("file");
            }

            await CommitAsync(account, merge.Content).ConfigureAwait(false);
            isCommitted = true;
            account.ReplaceProfile(merge.Content.Profile);
            stepReached?.Invoke("commit");
            progress?.Report(1);
        }
        finally
        {
            // Kayıt geçersizse yeni dosyalar, geçerliyse artık kullanılmayan eskiler silinir.
            TryCleanUp(account, staging, isCommitted ? merge.Obsolete : merge.Files);
        }
    }

    /// <summary>Hesap açılırken yarım kalan birleştirmenin artıklarını siler. Kasa, kayıtları zaten geçerli hâline getirmiştir.</summary>
    public static async Task RecoverAsync(AccountSession account)
    {
        var journalPath = Path.Combine(account.Folder, JournalFile);
        var leftovers = Directory.Exists(Path.Combine(account.Folder, "Operations"))
            ? Directory.GetDirectories(Path.Combine(account.Folder, "Operations"), $"{StagingPrefix}*")
                .Where(folder => Guid.TryParseExact(Path.GetFileName(folder)[StagingPrefix.Length..], "N", out _)).ToList()
            : [];
        if (leftovers.Count == 0 && !File.Exists(journalPath))
        {
            return;
        }

        IReadOnlyList<ManagedFile> files = [];
        if (File.Exists(journalPath))
        {
            var library = await new EncryptedLibraryRepository(account.Vault).LoadAsync().ConfigureAwait(false);
            if (library.Status != LibraryLoadStatus.Loaded)
            {
                // Hangi dosyaların kullanıldığı bilinmiyor; hiçbiri silinmez.
                return;
            }

            var used = library.Data.AllFiles().ToHashSet();
            if (account.Profile.PhotoId is { } photo)
            {
                used.Add(new ManagedFile(ManagedFileKind.Artwork, photo));
            }

            files = [.. ReadJournal(await File.ReadAllBytesAsync(journalPath).ConfigureAwait(false)).Where(file => !used.Contains(file))];
        }

        foreach (var folder in leftovers)
        {
            TryCleanUp(account, folder, files);
        }

        TryCleanUp(account, null, files);
        account.AddStartupFinding(new(IntegrityProblem.InterruptedOperation, IntegrityAction.RolledBack, JournalFile));
    }

    private static async Task CommitAsync(AccountSession account, AccountContent content)
    {
        // Diskteki baytlarla karşılaştırılır: eski sürüm hesapta bütün kütüphane belgeleri birlikte yenilenir.
        var changed = new Dictionary<string, byte[]>();
        foreach (var (name, document) in AccountContentReader.Serialize(content))
        {
            byte[]? stored = null;
            try
            {
                stored = await account.Vault.ReadAsync(name).ConfigureAwait(false);
            }
            catch (VaultDamagedException)
            {
                // Bozuk belgenin yerine birleştirilmiş hâli yazılır; kopyası hesap açılırken ayrılmıştı.
            }

            if (stored is null || !stored.AsSpan().SequenceEqual(document))
            {
                changed[name] = document;
            }
        }

        if (changed.Count > 0)
        {
            await account.Vault.CommitAsync(changed).ConfigureAwait(false);
        }
    }

    private static IReadOnlyList<ManagedFile> ReadJournal(byte[] content)
    {
        try
        {
            return JsonSerializer.Deserialize<MergeJournal>(content, MulipJson.Options)?.Files ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static void TryCleanUp(AccountSession account, string? staging, IReadOnlyList<ManagedFile> unused)
    {
        try
        {
            foreach (var file in unused)
            {
                _ = file.Kind == ManagedFileKind.Lyrics ? account.LyricsStore.Delete(file.Id) : account.ArtworkStore.Delete(file.Id);
            }

            if (staging is not null && Directory.Exists(staging))
            {
                Directory.Delete(staging, recursive: true);
            }

            File.Delete(Path.Combine(account.Folder, JournalFile));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Günlük yerinde kalır; temizlik hesap yeniden açılınca tamamlanır.
        }
    }

    public static BackupFileKind KindOf(ManagedFile file) =>
        file.Kind == ManagedFileKind.Lyrics ? BackupFileKind.Lyrics : BackupFileKind.Artwork;
}
