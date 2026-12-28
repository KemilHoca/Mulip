using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Diagnostics;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts.Backup;

/// <summary><c>.mylibrary-open</c> yedeklerini oluşturur, açar, hesapla birleştirir ve hesap olarak kurar (Aşama 13).</summary>
public sealed class PlainBackups(TimeProvider clock) : IPlainBackups
{
    private const int EntryOverhead = 512;

    /// <summary>Testler her adımda kesintiyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    /// <summary>Testler dolu diski buradan canlandırır.</summary>
    internal Func<string, (long? Available, bool IsFat32)> MeasureSpace { get; set; } = DiskSpace.Of;

    public Task<BackupSpace> EstimateAsync(IPlainAccount account, string? targetPath) => Task.Run(() =>
    {
        var files = FilesOf((PlainAccount)account);
        return new BackupSpace(
            files.Sum(file => file.Size) + ((files.Count + 2L) * EntryOverhead) + (64 * 1024),
            targetPath is null ? null : MeasureSpace(targetPath).Available);
    });

    public Task<BackupResult> CreateAsync(
        IPlainAccount account, string path, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(() => CreateCoreAsync((PlainAccount)account, Path.GetFullPath(path), progress, cancellationToken), CancellationToken.None);

    public Task<BackupResult<IOpenedPlainBackup>> OpenAsync(
        string path, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        try
        {
            return BackupResult<IOpenedPlainBackup>.Ok(await OpenVerifiedAsync(path, progress, cancellationToken).ConfigureAwait(false));
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return BackupResult<IOpenedPlainBackup>.Fail(ErrorOf(exception)!.Value);
        }
    }, CancellationToken.None);

    public Task<BackupResult<IPreparedMerge>> PrepareMergeAsync(
        IPlainAccount account, IOpenedPlainBackup backup, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var (session, reader) = ((PlainAccount)account, (PlainBackupReader)backup);
        if (reader.AccountId != session.Id)
        {
            return BackupResult<IPreparedMerge>.Fail(BackupError.DifferentAccount);
        }

        var scratch = Path.Combine(session.Folder, "Operations", $"merge-{Guid.NewGuid():N}");
        try
        {
            if (await PlainContent.ReadAsync(session.Folder, cancellationToken).ConfigureAwait(false) is not { } current)
            {
                return BackupResult<IPreparedMerge>.Fail(BackupError.AccountDamaged);
            }

            var other = await ReadContentAsync(reader, Path.Combine(scratch, "data"), cancellationToken).ConfigureAwait(false);
            var (content, report) = AccountMerge.Merge(current, other, clock.GetUtcNow());
            cancellationToken.ThrowIfCancellationRequested();

            var wanted = PlainContent.MediaOf(content.Library, content.Profile.PhotoId);
            var missing = wanted.Where(path => !File.Exists(Path.Combine(session.Folder, path))).ToList();
            var available = missing.Where(reader.Contains).ToList();
            var obsolete = PlainContent.MediaOf(current.Library, current.Profile.PhotoId).Where(path => !wanted.Contains(path)).ToList();
            return BackupResult<IPreparedMerge>.Ok(new PlainPreparedMerge(reader, content, WithFailures(report, missing.Except(available)), available, obsolete));
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return BackupResult<IPreparedMerge>.Fail(ErrorOf(exception)!.Value);
        }
        finally
        {
            TryDeleteDirectory(scratch);
        }
    }, CancellationToken.None);

    public Task<BackupError> ApplyMergeAsync(
        IPlainAccount account, IPreparedMerge merge, IProgress<double>? progress = null, CancellationToken cancellationToken = default) => Task.Run(async () =>
    {
        var (session, prepared) = ((PlainAccount)account, (PlainPreparedMerge)merge);
        try
        {
            // Anlık görüntü ve yeni belgeler için de yer ayrılır.
            var documents = FilesOf(session).Where(file => !file.Path.Contains('/')).Sum(file => file.Size);
            var needed = (3 * documents) + prepared.NewMedia.Sum(prepared.Backup.SizeOf);
            if (MeasureSpace(session.Folder).Available is { } free && free < needed)
            {
                return BackupError.NotEnoughSpace;
            }

            await PlainMergeTransaction.ApplyAsync(session, prepared, StepReached, progress, cancellationToken).ConfigureAwait(false);
            return BackupError.None;
        }
        catch (Exception exception) when (ErrorOf(exception) is not null)
        {
            return ErrorOf(exception)!.Value;
        }
    }, CancellationToken.None);

    public Task<AccountResult<IPlainAccount>> RestoreAsync(
        IOpenedPlainBackup backup, PlainRestore account, string folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default) =>
        Task.Run(async () =>
        {
            var reader = (PlainBackupReader)backup;
            if (string.IsNullOrWhiteSpace(account.Name))
            {
                return AccountResult<IPlainAccount>.Fail(AccountError.NameRequired);
            }

            if (account.Lock.Check() is var policy and not AccountError.None)
            {
                return AccountResult<IPlainAccount>.Fail(policy);
            }

            var draft = $"{folder}.creating-copy";
            try
            {
                if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
                {
                    return AccountResult<IPlainAccount>.Fail(AccountError.FolderNotEmpty);
                }

                if (MeasureSpace(Path.GetDirectoryName(folder)!).Available is { } free && free < reader.Manifest.Files.Sum(file => file.Size))
                {
                    return AccountResult<IPlainAccount>.Fail(AccountError.NotEnoughSpace);
                }

                Directory.CreateDirectory(draft);
                var (total, done) = (Math.Max(1, reader.Manifest.Files.Sum(file => file.Size)), 0L);
                foreach (var path in reader.Paths.Where(path => path != PlainAccountDocument.FileName))
                {
                    await reader.ExtractAsync(path, draft, read =>
                    {
                        done += read;
                        progress?.Report(Math.Min(0.99, (double)done / total));
                    }, cancellationToken).ConfigureAwait(false);
                    StepReached?.Invoke("file");
                }

                // Hesap belgesi taslağa yazılmadan okunur: taslakta hesap belgesi olmadıkça yarım kurulum hesap sayılmaz.
                var source = JsonSerializer.Deserialize<PlainAccountDocument>(
                    await reader.ReadAllAsync(PlainAccountDocument.FileName, cancellationToken).ConfigureAwait(false), MulipJson.Options);
                if (source is not { Format: PlainAccountDocument.FormatName, Profile: not null } || source.AccountId != reader.AccountId
                    || source.FormatVersion > PlainAccountDocument.CurrentVersion
                    || (await new Library.JsonLibraryRepository(new PlainFolderLayout(draft)).LoadAsync(cancellationToken).ConfigureAwait(false)).Status
                        is not (Application.Library.LibraryLoadStatus.Loaded or Application.Library.LibraryLoadStatus.NotFound))
                {
                    throw new BackupException(BackupError.Damaged);
                }

                var id = account.AsNewAccount ? Guid.NewGuid() : reader.AccountId;
                var now = clock.GetUtcNow();
                var profile = source.Profile with { Name = account.Name.Trim(), LastModifiedAt = now };
                var lockDocument = await Task.Run(() => PlainLockDocument.Seal(id, account.Lock), cancellationToken).ConfigureAwait(false);

                // Hesap belgesi en son yazılır: bundan önce kesilen kurulum hesap sayılmaz ve silinir.
                await PlainAccountDocument.Create(id, profile, lockDocument).WriteAsync(draft).ConfigureAwait(false);
                StepReached?.Invoke("ready");
                cancellationToken.ThrowIfCancellationRequested();
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder);
                }

                Directory.Move(draft, folder);
                var (_, written) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
                if (written?.AccountId != id)
                {
                    throw new IOException("Kurulan hesap doğrulanamadı.");
                }

                progress?.Report(1);
                return AccountResult<IPlainAccount>.Ok(await PlainAccount.OpenAsync(folder, written, clock).ConfigureAwait(false));
            }
            catch (Exception exception) when (ErrorOf(exception) is { } error)
            {
                TryDeleteDirectory(draft);
                return AccountResult<IPlainAccount>.Fail(error switch
                {
                    BackupError.Cancelled => AccountError.Cancelled,
                    BackupError.NotEnoughSpace => AccountError.NotEnoughSpace,
                    BackupError.Damaged => AccountError.DataDamaged,
                    _ => AccountError.StorageFailed,
                });
            }
        }, CancellationToken.None);

    private async Task<BackupResult> CreateCoreAsync(PlainAccount account, string path, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (IsInside(path, account.Folder))
        {
            return new BackupResult(BackupError.InsideAccount);
        }

        var temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        BackupResult result;
        try
        {
            var estimate = await EstimateAsync(account, path).ConfigureAwait(false);
            if (!estimate.IsEnough)
            {
                return new BackupResult(BackupError.NotEnoughSpace, estimate.Needed);
            }

            if (MeasureSpace(path).IsFat32 && estimate.Needed > DiskSpace.Fat32Limit)
            {
                return new BackupResult(BackupError.FileTooLarge, estimate.Needed);
            }

            // Kütüphanesi okunamayan hesabın yedeği alınmaz; işe yaramaz bir dosya "yedek" gibi görünürdü.
            if (await PlainContent.ReadAsync(account.Folder, cancellationToken).ConfigureAwait(false) is null)
            {
                return new BackupResult(BackupError.AccountDamaged);
            }

            var skipped = await WriteAsync(account, temporary, estimate.Needed, progress, cancellationToken).ConfigureAwait(false);
            StepReached?.Invoke("written");

            // Diskteki dosya yeniden açılır; yazılan ile okunan aynı değilse yedek geçerli sayılmaz.
            using (await OpenVerifiedAsync(temporary, Half(progress), cancellationToken).ConfigureAwait(false))
            {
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

    /// <returns>Okunamadığı için yedeğe girmeyen dosya sayısı.</returns>
    private async Task<int> WriteAsync(PlainAccount account, string path, long expected, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var (written, skipped) = (0L, 0);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 1 << 20);
        using (var writer = new PlainBackupWriter(stream, new PlainBackupHeader(
            PlainBackupFormat.Name, PlainBackupFormat.Version, account.Id, account.Profile.Name, clock.GetUtcNow())))
        {
            // Parola ve güvenlik sorusu yedeğe girmez (Belge 01 §17, Aşama 13).
            var document = JsonSerializer.SerializeToUtf8Bytes(account.Document with { Lock = null }, MulipJson.Options);
            await writer.AddAsync(PlainAccountDocument.FileName, new MemoryStream(document), Count, cancellationToken).ConfigureAwait(false);
            foreach (var file in FilesOf(account).Where(file => file.Path != PlainAccountDocument.FileName))
            {
                cancellationToken.ThrowIfCancellationRequested();
                StepReached?.Invoke("file");
                FileStream source;
                try
                {
                    source = new FileStream(Path.Combine(account.Folder, file.Path), FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
                }
                catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
                {
                    // Disk çıkarıldıysa kalan bütün dosyalar "eksik" görünürdü; o yedek geçerli sayılmaz.
                    if (!File.Exists(PlainAccountDocument.PathIn(account.Folder)))
                    {
                        throw new IOException("Hesap klasörüne erişilemiyor.", exception);
                    }

                    skipped++;
                    continue;
                }

                await using (source)
                {
                    await writer.AddAsync(file.Path, source, Count, cancellationToken).ConfigureAwait(false);
                }
            }

            writer.Finish();
        }

        stream.Flush(flushToDisk: true);
        return skipped;

        void Count(long size)
        {
            written += size;
            progress?.Report(Math.Min(0.5, written / 2.0 / expected));
        }
    }

    private static async Task<PlainBackupReader> OpenVerifiedAsync(string path, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var reader = PlainBackupReader.Open(path);
        try
        {
            await reader.VerifyAsync(progress, cancellationToken).ConfigureAwait(false);
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    /// <summary>Yedeğin belgelerini boş bir klasöre çıkarır ve okur.</summary>
    private static async Task<AccountContent> ReadContentAsync(PlainBackupReader reader, string scratch, CancellationToken cancellationToken)
    {
        foreach (var path in reader.Paths.Where(path => !IsMedia(path)))
        {
            await reader.ExtractAsync(path, scratch, null, cancellationToken).ConfigureAwait(false);
        }

        return await ReadAccountAsync(reader, scratch, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<AccountContent> ReadAccountAsync(PlainBackupReader reader, string folder, CancellationToken cancellationToken)
    {
        if (!File.Exists(PlainAccountDocument.PathIn(folder)))
        {
            await reader.ExtractAsync(PlainAccountDocument.FileName, folder, null, cancellationToken).ConfigureAwait(false);
        }

        var content = await PlainContent.ReadAsync(folder, cancellationToken).ConfigureAwait(false);
        var (_, document) = await PlainAccountDocument.ReadAsync(folder).ConfigureAwait(false);
        return content is not null && document?.AccountId == reader.AccountId ? content : throw new BackupException(BackupError.Damaged);
    }

    /// <summary>Yedeğe girecek dosyalar; hesap klasörüne göreli (<c>/</c> ile) ve boyutlarıyla.</summary>
    private static List<(string Path, long Size)> FilesOf(PlainAccount account)
    {
        var (own, _) = PlainAccountFiles.List(account.Folder);
        return [.. own.Select(path => path.Replace('\\', '/')).Where(PlainBackupFormat.IsIncluded)
            .Select(path => (path, new FileInfo(Path.Combine(account.Folder, path)).Length))];
    }

    private static bool IsMedia(string path) => path.Contains('/') && !path.StartsWith("History/", StringComparison.Ordinal);

    private static MergeReport WithFailures(MergeReport report, IEnumerable<string> missing)
    {
        var counts = missing.CountBy(path => path.StartsWith("Lyrics/", StringComparison.Ordinal) ? MergeCategory.Lyrics : MergeCategory.Images)
            .ToDictionary();
        return report with { Counts = [.. report.Counts.Select(count => count with { Failed = count.Failed + counts.GetValueOrDefault(count.Category) })] };
    }

    private static bool IsInside(string path, string folder) => path.StartsWith(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    private static void TryDeleteDirectory(string directory)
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
            Errors.Report("backup", exception);
        }
    }

    private static Progress? Half(IProgress<double>? progress) => progress is null ? null : new Progress(progress);

    private static BackupError? ErrorOf(Exception exception) => exception switch
    {
        OperationCanceledException => BackupError.Cancelled,
        BackupException known => known.Error,
        NewerFormatException => BackupError.NewerVersion,
        JsonException or InvalidDataException or EndOfStreamException => BackupError.Damaged,
        VaultAlreadyOpenException => BackupError.StorageFailed,
        IOException io => DiskSpace.IsFull(io) ? BackupError.NotEnoughSpace : BackupError.StorageFailed,
        UnauthorizedAccessException => BackupError.StorageFailed,
        _ => null,
    };

    private sealed class Progress(IProgress<double> target) : IProgress<double>
    {
        public void Report(double value) => target.Report(0.5 + (value / 2));
    }
}
