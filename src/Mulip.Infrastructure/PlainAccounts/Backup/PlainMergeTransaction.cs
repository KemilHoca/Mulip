using System.Text.Json;
using Mulip.Application.Backup;
using Mulip.Application.Diagnostics;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts;

/// <param name="NewMedia">Yedekten alınacak medya; hesap klasörüne göreli adlar.</param>
/// <param name="Obsolete">Birleştirmeden sonra hiçbir kaydın kullanmadığı medya.</param>
internal sealed record PlainPreparedMerge(
    Backup.PlainBackupReader Backup, Mulip.Application.Backup.AccountContent Content, MergeReport Report,
    IReadOnlyList<string> NewMedia, IReadOnlyList<string> Obsolete) : IPreparedMerge;

/// <param name="Staging">Hazırlık klasörünün adı (<c>Operations</c> altında).</param>
/// <param name="Obsolete">Etkinleşince silinecek medya.</param>
internal sealed record PlainMergeJournal(string Staging, IReadOnlyList<string> Obsolete);

/// <summary>
/// Şifresiz hesapta birleştirmeyi bölünmez uygular: hazırlık klasörü (yeni medya ve yeni belgeler) → anlık görüntü
/// (<c>Recovery/before-merge-*</c>) → günlük (geri dönülmez nokta) → dosyaları yerine koy → temizlik. Günlükten önceki
/// her kesinti eski hesabı bırakır; sonraki her kesintide açılışta iş tamamlanır (Belge 03 §13, Aşama 13).
/// </summary>
internal static class PlainMergeTransaction
{
    private const string StagingPrefix = "merge-";

    private static readonly string JournalFile = Path.Combine("Operations", "merge.json");

    public static async Task ApplyAsync(
        PlainAccount account, PlainPreparedMerge merge, Action<string>? stepReached, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var name = $"{StagingPrefix}{Guid.NewGuid():N}";
        var staging = Path.Combine(account.Folder, "Operations", name);
        var isCommitted = false;
        try
        {
            var media = Path.Combine(staging, "media");
            var total = Math.Max(1, merge.NewMedia.Sum(merge.Backup.SizeOf));
            var done = 0L;
            foreach (var path in merge.NewMedia)
            {
                await merge.Backup.ExtractAsync(path, media, read =>
                {
                    done += read;
                    progress?.Report(0.9 * done / total);
                }, cancellationToken).ConfigureAwait(false);
            }

            await PlainContent.WriteAsync(
                Path.Combine(staging, "data"), account.Id, merge.Content, account.Document.Lock, cancellationToken).ConfigureAwait(false);
            stepReached?.Invoke("staging");

            Snapshot(account.Folder, Path.Combine(staging, "data"), DateTimeOffset.UtcNow);
            stepReached?.Invoke("snapshot");
            cancellationToken.ThrowIfCancellationRequested();

            await AtomicFileWriter.WriteAsync(
                Path.Combine(account.Folder, JournalFile),
                JsonSerializer.SerializeToUtf8Bytes(new PlainMergeJournal(name, merge.Obsolete), MulipJson.Options),
                CancellationToken.None).ConfigureAwait(false);
            isCommitted = true;
            stepReached?.Invoke("journal");

            RollForward(account.Folder, name, merge.Obsolete, stepReached);
            await account.ReloadDocumentAsync().ConfigureAwait(false);
            stepReached?.Invoke("commit");
            progress?.Report(1);
        }
        finally
        {
            if (!isCommitted)
            {
                TryDelete(staging);
            }
        }
    }

    /// <summary>Hesap açılırken yarım kalan birleştirmeyi tamamlar (günlük varsa) veya artıklarını siler (yoksa).</summary>
    public static async Task RecoverAsync(PlainAccount account)
    {
        var operations = Path.Combine(account.Folder, "Operations");
        var journalPath = Path.Combine(account.Folder, JournalFile);
        string? committed = null;
        if (File.Exists(journalPath))
        {
            try
            {
                var journal = JsonSerializer.Deserialize<PlainMergeJournal>(await File.ReadAllBytesAsync(journalPath).ConfigureAwait(false), MulipJson.Options);
                if (journal is { Staging: { } staging, Obsolete: { } obsolete } && IsStagingName(staging))
                {
                    committed = staging;
                    RollForward(account.Folder, staging, obsolete, stepReached: null);
                    await account.ReloadDocumentAsync().ConfigureAwait(false);
                }
            }
            catch (JsonException exception)
            {
                // Günlük geçici dosyadan bütün olarak taşınır; bozuksa dokunulmaz ve bildirilir.
                Errors.Report("plain-merge", exception);
                return;
            }
        }

        if (Directory.Exists(operations))
        {
            foreach (var folder in Directory.GetDirectories(operations, $"{StagingPrefix}*").Where(folder => IsStagingName(Path.GetFileName(folder))))
            {
                if (Path.GetFileName(folder) != committed)
                {
                    TryDelete(folder);
                }
            }
        }
    }

    /// <summary>Hazırlanan dosyaları yerine taşır. Tekrar çağrılabilir: önceden taşınmış dosya atlanır.</summary>
    private static void RollForward(string folder, string stagingName, IReadOnlyList<string> obsolete, Action<string>? stepReached)
    {
        var staging = Path.Combine(folder, "Operations", stagingName);
        foreach (var part in (string[])["media", "data"])
        {
            var root = Path.Combine(staging, part);
            if (!Directory.Exists(root))
            {
                continue;
            }

            // Hesap belgesi en son yerine konur.
            foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .OrderBy(file => Path.GetFileName(file) == PlainAccountDocument.FileName))
            {
                var relative = Path.GetRelativePath(root, file);
                if (!PlainAccountFiles.IsOwn(relative))
                {
                    continue;
                }

                var target = Path.Combine(folder, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(file, target, overwrite: true);
                stepReached?.Invoke("file");
            }
        }

        foreach (var path in obsolete.Where(PlainAccountFiles.IsOwn))
        {
            try
            {
                File.Delete(Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar)));
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("plain-merge", exception);
            }
        }

        File.Delete(Path.Combine(folder, JournalFile));
        TryDelete(staging);
    }

    /// <summary>Değişecek belgelerin şimdiki hâli kenara kopyalanır; birleştirme beğenilmezse elle geri dönülebilir.</summary>
    private static void Snapshot(string folder, string data, DateTimeOffset now)
    {
        var target = Path.Combine(folder, "Recovery", $"before-merge-{now:yyyyMMdd'T'HHmmssfff'Z'}");
        foreach (var file in Directory.EnumerateFiles(data, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(data, file);
            var current = Path.Combine(folder, relative);
            if (File.Exists(current))
            {
                var copy = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(current, copy);
            }
        }
    }

    private static bool IsStagingName(string name) =>
        name.StartsWith(StagingPrefix, StringComparison.Ordinal) && Guid.TryParseExact(name[StagingPrefix.Length..], "N", out _);

    private static void TryDelete(string directory)
    {
        try
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Sonraki açılışta yeniden denenir.
            Errors.Report("plain-merge", exception);
        }
    }
}
