using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Backup;

/// <summary><c>.mylibrary</c> yedeklerini oluşturur, açar ve hesapla birleştirir.</summary>
public sealed class AccountBackups(TimeProvider clock) : IAccountBackups
{
    /// <summary>ZIP'in dosya başına eklediği en fazla bayt (yaklaşık).</summary>
    private const int EntryOverhead = 512;

    /// <summary>Testler her adımda kesintiyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    /// <summary>Testler dolu diski buradan canlandırır.</summary>
    internal Func<string, (long? Available, bool IsFat32)> MeasureSpace { get; set; } = DiskSpace.Of;

    public Task<BackupSpace> EstimateAsync(IAccountSession account, string? targetPath) => Task.Run(async () =>
    {
        var session = (AccountSession)account;
        var files = await FilesOfAsync(session, CancellationToken.None).ConfigureAwait(false);
        var sizes = session.Vault.Files.Select(file => file.Size)
            .Concat((files ?? []).Select(file => session.Files.SizeOf(file))).ToList();
        return new BackupSpace(
            sizes.Sum() + ((sizes.Count + 2L) * EntryOverhead),
            targetPath is null ? null : MeasureSpace(targetPath).Available);
    });

    public Task<BackupResult> CreateAsync(
        IAccountSession account, string path, string backupPassword, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => CreateCoreAsync((AccountSession)account, Path.GetFullPath(path), backupPassword, progress, cancellationToken), CancellationToken.None);

    public Task<BackupResult<IOpenedBackup>> OpenAsync(
        string path, string backupPassword, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        BackupReader? reader = null;
        try
        {
            reader = await OpenVerifiedAsync(path, backupPassword, progress, cancellationToken).ConfigureAwait(false);
            return BackupResult<IOpenedBackup>.Ok(reader);
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return BackupResult<IOpenedBackup>.Fail(ErrorOf(exception)!.Value);
        }
    }, CancellationToken.None);

    public Task<BackupResult<IPreparedMerge>> PrepareMergeAsync(
        IAccountSession account, IOpenedBackup backup, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var (session, reader) = ((AccountSession)account, (BackupReader)backup);
        try
        {
            // Ana anahtar yedekten sonra yenilenmiş olabilir; o zaman anahtarlar farklı ama hesap aynıdır.
            if (reader.AccountId != session.Id || !await KeyLineage.IsSharedAsync(
                session.Id, session.Key, session.Vault.ReadAsync, reader.Key, (name, _) => Task.FromResult(reader.ReadDocument(name)), cancellationToken)
                .ConfigureAwait(false))
            {
                return BackupResult<IPreparedMerge>.Fail(BackupError.DifferentAccount);
            }

            if (await AccountContentReader.ReadAsync(
                session.Vault.ReadAsync, session.Vault.Files.Select(file => file.Name), cancellationToken).ConfigureAwait(false) is not { } current)
            {
                return BackupResult<IPreparedMerge>.Fail(BackupError.AccountDamaged);
            }

            var other = await ReadContentAsync(reader, cancellationToken).ConfigureAwait(false);
            var (content, report) = AccountMerge.Merge(current, other, clock.GetUtcNow());
            cancellationToken.ThrowIfCancellationRequested();

            var existing = session.Files.List().ToHashSet();
            var wanted = FilesOf(content).ToHashSet();
            var missing = wanted.Where(file => !existing.Contains(file)).ToList();
            var available = missing.Where(file => reader.Contains(file)).ToList();
            return BackupResult<IPreparedMerge>.Ok(new PreparedMerge(
                reader,
                content,
                WithFailures(report, missing.Except(available)),
                available,
                [.. FilesOf(current).Where(file => !wanted.Contains(file))],
                !session.Header.SupportsMedia && available.Any(file => file.IsMedia)));
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return BackupResult<IPreparedMerge>.Fail(ErrorOf(exception)!.Value);
        }
    }, CancellationToken.None);

    public Task<BackupError> ApplyMergeAsync(
        IAccountSession account, IPreparedMerge merge, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var (session, prepared) = ((AccountSession)account, (PreparedMerge)merge);
        try
        {
            // Anlık görüntü ve yeni belgeler (kopyalarıyla) için de yer ayrılır.
            var needed = (3 * session.Vault.Files.Sum(file => file.Size)) + prepared.Files.Sum(prepared.Backup.SizeOf);
            if (MeasureSpace(session.Folder).Available is { } available && available < needed)
            {
                return BackupError.NotEnoughSpace;
            }

            await MergeTransaction.ApplyAsync(session, prepared, StepReached, progress, cancellationToken).ConfigureAwait(false);
            return BackupError.None;
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return ErrorOf(exception)!.Value;
        }
    }, CancellationToken.None);

    public Task<IPendingAccount> PrepareRestoreAsync(IOpenedBackup backup, RestoredAccount account, string folder) => Task.Run<IPendingAccount>(() =>
    {
        var reader = (BackupReader)backup;
        var hasMedia = reader.Files.Any(file => file.IsMedia);
        var recoveryKey = RandomNumberGenerator.GetBytes(RecoveryKey.Size);
        var key = account.AsNewAccount ? MasterKey.Generate() : MasterKey.From(reader.Key.Bytes);
        var header = account.AsNewAccount
            ? AccountHeader.Create(key, Guid.NewGuid(), clock.GetUtcNow(), account.Password, account.BackupPassword, recoveryKey, hasMedia)
            : AccountHeader.Restore(key, reader.AccountId, clock.GetUtcNow(), account.Password, reader.Header.BackupPassword, recoveryKey, hasMedia);
        var pending = new PendingAccount(
            header, key, RecoveryKey.Format(recoveryKey), new NewAccount(account.Name, account.Password, account.BackupPassword, folder), reader);
        CryptographicOperations.ZeroMemory(recoveryKey);
        return pending;
    });

    private async Task<BackupResult> CreateCoreAsync(
        AccountSession session, string path, string password, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        using (var key = session.Header.TryUnlock(new Credential(CredentialKind.BackupPassword, password)))
        {
            if (key is null)
            {
                return new BackupResult(BackupError.WrongPassword);
            }
        }

        if (IsInside(path, session.Folder))
        {
            return new BackupResult(BackupError.InsideAccount);
        }

        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        BackupResult result;
        try
        {
            var estimate = await EstimateAsync(session, path).ConfigureAwait(false);
            if (!estimate.IsEnough)
            {
                return new BackupResult(BackupError.NotEnoughSpace, estimate.Needed);
            }

            if (MeasureSpace(path).IsFat32 && estimate.Needed > DiskSpace.Fat32Limit)
            {
                return new BackupResult(BackupError.FileTooLarge, estimate.Needed);
            }

            var skipped = await WriteAsync(session, temporary, estimate.Needed, Part(progress, 0), cancellationToken).ConfigureAwait(false);
            StepReached?.Invoke("written");

            // Diskteki dosya yeniden açılır; yazılan ile okunan aynı değilse yedek geçerli sayılmaz.
            using (var reader = await OpenVerifiedAsync(temporary, password, Part(progress, 0.5), cancellationToken).ConfigureAwait(false))
            {
                _ = await ReadContentAsync(reader, cancellationToken).ConfigureAwait(false);
            }

            StepReached?.Invoke("verified");
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, path, overwrite: true);
            return new BackupResult(BackupError.None, new FileInfo(path).Length, skipped);
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            result = new BackupResult(ErrorOf(exception)!.Value);
        }

        try
        {
            File.Delete(temporary);
            return result;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("backup", exception);
            return result with { Leftover = temporary };
        }
    }

    /// <returns>Hesapta eksik veya bozuk olduğu için yedeğe girmeyen dosya sayısı.</returns>
    private async Task<int> WriteAsync(
        AccountSession session, string path, long expected, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        // Kütüphanesi okunamayan hesabın yedeği alınmaz; işe yaramaz bir dosya "yedek" gibi görünürdü.
        var files = await FilesOfAsync(session, cancellationToken).ConfigureAwait(false) ?? throw new BackupException(BackupError.AccountDamaged);
        var (createdAt, written, skipped) = (clock.GetUtcNow(), 0L, 0);

        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 20);
        using (var writer = new BackupWriter(stream, new BackupHeader
        {
            Format = BackupFormat.Name,
            // Medya içermeyen yedeği eski sürümler de açabilsin.
            FormatVersion = files.Any(file => file.IsMedia) ? BackupFormat.MediaVersion : BackupFormat.BasicVersion,
            AccountId = session.Id,
            CreatedAt = createdAt,
            BackupPassword = session.Header.BackupPassword,
        }))
        {
            foreach (var document in session.Vault.Files.Where(file => !DocumentNames.DeviceOnly.Contains(file.Name)))
            {
                byte[] blob;
                try
                {
                    blob = await session.Vault.ReadEncryptedAsync(document, cancellationToken).ConfigureAwait(false);
                }
                catch (VaultDamagedException) when (document.Name != VaultDocuments.Profile && !VaultDocuments.Library.Contains(document.Name))
                {
                    session.ThrowIfUnavailable();
                    skipped++;
                    continue;
                }

                await AddAsync(BackupFileKind.Document, document.Name, document.Id, new MemoryStream(blob)).ConfigureAwait(false);
            }

            foreach (var file in files)
            {
                Stream content;
                string extension;
                try
                {
                    content = session.Files.OpenEncrypted(file, cancellationToken);
                    extension = session.Files.ExtensionOf(file);
                }
                catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    // Disk çıkarıldıysa kalan bütün dosyalar "eksik" görünürdü; o yedek geçerli sayılmaz.
                    session.ThrowIfUnavailable();
                    skipped++;
                    continue;
                }

                await using (content)
                {
                    await AddAsync(file.Kind, extension, file.Id, content).ConfigureAwait(false);
                }
            }

            writer.Finish(session.Key, session.Id, createdAt, session.Profile.Name);

            async Task AddAsync(BackupFileKind kind, string name, Guid id, Stream content)
            {
                cancellationToken.ThrowIfCancellationRequested();
                StepReached?.Invoke("file");
                await writer.AddAsync(kind, name, id, content, size =>
                {
                    written += size;
                    progress?.Report(Math.Min(1, (double)written / expected));
                }, cancellationToken).ConfigureAwait(false);
            }
        }

        stream.Flush(flushToDisk: true);
        return skipped;
    }

    private static async Task<BackupReader> OpenVerifiedAsync(
        string path, string password, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var reader = BackupReader.Open(path, password);
        try
        {
            await reader.VerifyAsync(progress, cancellationToken).ConfigureAwait(false);
            reader.VerifyContent(cancellationToken);
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    private static async Task<AccountContent> ReadContentAsync(BackupReader reader, CancellationToken cancellationToken) =>
        await AccountContentReader.ReadAsync(
            (name, _) => Task.FromResult(reader.ReadDocument(name)), reader.Documents, cancellationToken).ConfigureAwait(false)
        ?? throw new BackupException(BackupError.Damaged);

    /// <returns>Kayıtların kullandığı dosyalar; kütüphane okunamıyorsa <c>null</c>.</returns>
    private static async Task<IReadOnlyList<AccountFile>?> FilesOfAsync(AccountSession session, CancellationToken cancellationToken)
    {
        // Ayrı bir okuyucu kullanılır; açık kütüphanenin "son bilinen içerik" bilgisi değişmez.
        var library = await new EncryptedLibraryRepository(session.Vault).LoadAsync(cancellationToken).ConfigureAwait(false);
        return library.Status == LibraryLoadStatus.Loaded ? AccountFileStores.UsedBy(library.Data, session.Profile.PhotoId) : null;
    }

    private static IReadOnlyList<AccountFile> FilesOf(AccountContent content) =>
        AccountFileStores.UsedBy(content.Library, content.Profile.PhotoId);

    private static MergeReport WithFailures(MergeReport report, IEnumerable<AccountFile> missing)
    {
        var counts = missing.CountBy(file => file.Kind switch
        {
            BackupFileKind.Music => MergeCategory.Music,
            BackupFileKind.Video => MergeCategory.Videos,
            BackupFileKind.Canvas => MergeCategory.Canvases,
            BackupFileKind.Lyrics => MergeCategory.Lyrics,
            _ => MergeCategory.Images,
        }).ToDictionary();
        return report with { Counts = [.. report.Counts.Select(count => count with { Failed = counts.GetValueOrDefault(count.Category) })] };
    }

    private static bool IsInside(string path, string folder) => path.StartsWith(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    /// <summary>Yazma ve doğrulama, çubuğun birer yarısıdır. Doğrudan bildirir; sıra bozulmaz.</summary>
    private static PartialProgress? Part(IProgress<double>? progress, double start) => progress is null ? null : new(progress, start);

    /// <returns>Beklenen hata; değilse <c>null</c> ve olduğu gibi iletilir.</returns>
    private static BackupError? ErrorOf(Exception exception) => exception switch
    {
        OperationCanceledException => BackupError.Cancelled,
        BackupException known => known.Error,
        VaultDamagedException => BackupError.AccountDamaged,
        NewerFormatException => BackupError.NewerVersion,
        JsonException or InvalidDataException or EndOfStreamException => BackupError.Damaged,
        IOException io => DiskSpace.IsFull(io) ? BackupError.NotEnoughSpace : BackupError.StorageFailed,
        UnauthorizedAccessException => BackupError.StorageFailed,
        _ => null,
    };

    private sealed class PartialProgress(IProgress<double> target, double start) : IProgress<double>
    {
        public void Report(double value) => target.Report(start + (value / 2));
    }
}
