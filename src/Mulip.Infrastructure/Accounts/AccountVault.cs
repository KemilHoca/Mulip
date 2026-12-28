using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

internal sealed class VaultDamagedException(string subject) : Exception($"Hesap dosyası okunamadı: {subject}");

internal sealed class VaultAlreadyOpenException() : IOException("Hesap başka bir Mulip penceresinde açık.");

/// <summary>
/// Hesabın şifreli belgelerini saklar. Bir kayıt şu sırayla yapılır: günlük → yeni dosyalar → kopyaları →
/// önceki manifest → yeni manifest → temizlik. Elektrik hangi adımda kesilirse kesilsin, ya eski durum
/// bütünüyle ya da yeni durum bütünüyle açılır; çünkü geçerli dosyaları yalnız manifest belirler.
/// </summary>
internal sealed partial class AccountVault : IDisposable
{
    public const string RecoveryDirectory = "Recovery";
    public const string HeaderFile = "header";

    private const string ManifestType = "manifest";
    private const string ManifestFile = "manifest.json.enc";
    private const string PreviousManifestFile = "manifest.previous.json.enc";
    private const string DamagedPrefix = "damaged-";
    private const string VersionPrefix = "version";
    private const string SnapshotPrefix = "before-merge-";

    private static readonly string ManifestMirror = Path.Combine(RecoveryDirectory, ManifestFile);
    private static readonly string JournalFile = Path.Combine("Operations", "journal.json");
    private static readonly string LockFile = AccountFiles.LockFile;

    private static readonly string[] FileDirectories =
    [
        EncryptedFileStore.ArtworkDirectory, EncryptedFileStore.LyricsDirectory,
        AccountMedia.MusicDirectory, AccountMedia.VideoDirectory, AccountMedia.CanvasDirectory,
    ];

    private readonly string _folder;
    private readonly Guid _accountId;
    private readonly MasterKey _key;
    private readonly TimeProvider _clock;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<IntegrityFinding> _startupFindings = [];
    private FileStream? _lock;
    private VaultManifest _manifest = VaultManifest.Empty;
    private VaultManifest? _previous;
    private byte[]? _manifestContent;
    private bool _isClosed;

    private AccountVault(string folder, Guid accountId, MasterKey key, TimeProvider clock)
    {
        _folder = folder;
        _accountId = accountId;
        _key = key;
        _clock = clock;
    }

    /// <summary>Hesap klasörü kayboldu. Yazma durur; boş klasör oluşturulmaz.</summary>
    public event EventHandler? StorageLost;

    /// <summary>Testler her adımda çökmeyi buradan canlandırır.</summary>
    internal Action<string>? StepReached { get; set; }

    internal long Revision => _manifest.Revision;

    /// <summary>Başlığı yazılmış boş klasörde ilk belgelerle yeni kasa oluşturur.</summary>
    public static async Task CreateAsync(
        string folder, Guid accountId, MasterKey key, IReadOnlyDictionary<string, byte[]> documents, TimeProvider clock)
    {
        using var vault = new AccountVault(folder, accountId, key, clock);
        await vault.CommitAsync(documents).ConfigureAwait(false);
    }

    /// <summary>Kasayı açar, hafif kontrolü yapar ve yarım kalan işlemi geri alır. Anahtar kasaya geçer.</summary>
    /// <exception cref="VaultDamagedException">Hiçbir manifest okunamadı; klasöre dokunulmadı.</exception>
    /// <exception cref="VaultAlreadyOpenException">Hesap başka bir pencerede açık.</exception>
    /// <exception cref="NewerFormatException">Dosyalar daha yeni bir sürüme ait.</exception>
    public static async Task<AccountVault> OpenAsync(string folder, Guid accountId, MasterKey key, TimeProvider clock)
    {
        var vault = new AccountVault(folder, accountId, key, clock);
        try
        {
            vault.AcquireLock();
            await vault.LoadManifestsAsync().ConfigureAwait(false);
            await vault.FinishInterruptedCommitAsync(isStartup: true).ConfigureAwait(false);
            return vault;
        }
        catch
        {
            vault._lock?.Dispose();
            throw;
        }
    }

    public IReadOnlyList<IntegrityFinding> TakeStartupFindings()
    {
        IReadOnlyList<IntegrityFinding> findings = [.. _startupFindings];
        _startupFindings.Clear();
        return findings;
    }

    public void AddStartupFinding(IntegrityFinding finding) => _startupFindings.Add(finding);

    /// <returns>Çözülmüş belge; hesapta yoksa <c>null</c>.</returns>
    /// <exception cref="VaultDamagedException">Dosya da kopyası da bozuk.</exception>
    public Task<byte[]?> ReadAsync(string name, CancellationToken cancellationToken = default) =>
        ReadFromAsync(() => _manifest, name, cancellationToken);

    /// <summary>Kütüphanedeki son değişiklikten önceki sürüm.</summary>
    public Task<byte[]?> ReadPreviousAsync(string name, CancellationToken cancellationToken = default) =>
        ReadFromAsync(() => _previous, name, cancellationToken);

    /// <summary>Geçerli belgelerin listesi.</summary>
    public IReadOnlyList<VaultFile> Files => _manifest.Files;

    /// <returns>Belgenin doğrulanmış şifreli dosyası, olduğu gibi.</returns>
    /// <exception cref="VaultDamagedException">Dosya da kopyası da bozuk.</exception>
    public async Task<byte[]> ReadEncryptedAsync(VaultFile file, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureUsable();
            return await CheckFileAsync(file, _startupFindings).ConfigureAwait(false) is not null
                && await ReadIfExistsAsync(file.Path()).ConfigureAwait(false) is { } blob
                ? blob
                : throw new VaultDamagedException(file.Path());
        }
        finally
        {
            _gate.Release();
        }
    }

    public IReadOnlyList<string> NamesStartingWith(string prefix) =>
        [.. _manifest.Files.Select(file => file.Name).Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];

    /// <summary>Verilen belgeleri tek bölünmez işlem olarak kaydeder; diğer belgelerin dosyaları değişmez.</summary>
    /// <param name="keepPrevious">Bozuk sürümün "önceki sağlam sürüm" yerine geçmemesi için.</param>
    /// <exception cref="LibraryChangedOutsideException">Klasör başka bir yerden değiştirildi.</exception>
    /// <exception cref="IOException">Kayıt yapılamadı; önceki durum geçerli.</exception>
    public async Task CommitAsync(
        IReadOnlyDictionary<string, byte[]> documents, bool keepPrevious = false, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureUsable();
            await EnsureNotChangedOutsideAsync().ConfigureAwait(false);
            await FinishInterruptedCommitAsync(isStartup: false).ConfigureAwait(false);
            try
            {
                await CommitCoreAsync(documents, keepPrevious).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                EnsureUsable();
                await TryFinishInterruptedCommitAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Bütün dosyaları ve kopyalarını çözerek doğrular. Biri bozuksa diğerinden onarır; ikisi de bozuksa
    /// dokunmadan bildirir.
    /// </summary>
    public async Task<IReadOnlyList<IntegrityFinding>> VerifyAllAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureUsable();
            var findings = new List<IntegrityFinding>();
            await SyncManifestCopiesAsync(findings).ConfigureAwait(false);
            foreach (var file in RetainedFiles(_manifest, _previous))
            {
                cancellationToken.ThrowIfCancellationRequested();
                await CheckFileAsync(file, findings).ConfigureAwait(false);
            }

            foreach (var finding in FindUnknownFiles())
            {
                if (!await TryDeleteReplacedAsync(finding.Subject).ConfigureAwait(false))
                {
                    findings.Add(finding);
                }
            }

            return findings;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>İki kopyası da okunamayan dosyaları, üzerlerine yazılmadan önce ayrı klasörde saklar.</summary>
    public async Task PreserveDamagedAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            EnsureUsable();
            var target = Path.Combine(_folder, RecoveryDirectory, $"{DamagedPrefix}{_clock.GetUtcNow():yyyyMMdd'T'HHmmssfff'Z'}");
            foreach (var file in _manifest.Files)
            {
                if (Decrypt(file, await ReadIfExistsAsync(file.Path()).ConfigureAwait(false)) is null && File.Exists(Full(file.Path())))
                {
                    Directory.CreateDirectory(target);
                    File.Copy(Full(file.Path()), Path.Combine(target, Path.GetFileName(file.Path())));
                }
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Biçim değişmeden önce kütüphanenin geçerli şifreli dosyalarını ve manifesti kopyalar.</summary>
    public Task PreserveLibraryVersionAsync(string name) => CopyDocumentsAsync(name, VaultDocuments.Library.Contains);

    /// <summary>Birleştirmeden önce bütün belgelerin anlık görüntüsünü alır. Önceki birleştirmenin görüntüsü bundan sonra silinir.</summary>
    public async Task SnapshotAsync()
    {
        var recovery = Path.Combine(_folder, RecoveryDirectory);
        var old = Directory.Exists(recovery) ? Directory.GetDirectories(recovery, $"{SnapshotPrefix}*") : [];
        await CopyDocumentsAsync($"{SnapshotPrefix}{_clock.GetUtcNow():yyyyMMdd'T'HHmmssfff'Z'}-{Guid.NewGuid():N}", _ => true).ConfigureAwait(false);
        foreach (var folder in old)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Eski görüntü yalnız yer tutar; sonraki birleştirmede yeniden denenir.
            }
        }
    }

    private async Task CopyDocumentsAsync(string name, Func<string, bool> isIncluded)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            EnsureUsable();
            var target = Path.Combine(_folder, RecoveryDirectory, name);
            if (Directory.Exists(target))
            {
                return;
            }

            // Yan klasörde hazırlanır; yarım kopya tamamlanmış sanılmaz.
            var work = $"{target}-{Guid.NewGuid():N}";
            Directory.CreateDirectory(work);
            foreach (var file in _manifest.Files.Where(file => isIncluded(file.Name)))
            {
                File.Copy(Full(file.Path()), Path.Combine(work, Path.GetFileName(file.Path())));
            }

            File.Copy(Full(ManifestFile), Path.Combine(work, ManifestFile));
            Directory.Move(work, target);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Süren kaydın bitmesini bekler, sonra anahtarı bellekten siler.</summary>
    public async Task CloseAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        Dispose();
        _gate.Release();
    }

    public void Dispose()
    {
        _isClosed = true;
        _lock?.Dispose();
        _lock = null;
    }

    private async Task CommitCoreAsync(IReadOnlyDictionary<string, byte[]> documents, bool keepPrevious)
    {
        var now = _clock.GetUtcNow();
        var created = documents.Select(document =>
        {
            var id = Guid.NewGuid();
            var blob = EncryptedBlob.Encrypt(_key, _accountId, document.Key, id, document.Value);
            return (File: new VaultFile
            {
                Id = id,
                Name = document.Key,
                Size = blob.Length,
                Sha256 = Convert.ToHexStringLower(SHA256.HashData(blob)),
                SavedAt = now,
            }, Blob: blob);
        }).ToList();

        var next = new VaultManifest
        {
            Revision = _manifest.Revision + 1,
            SavedAt = now,
            Files = [.. _manifest.Files.Where(file => !documents.ContainsKey(file.Name)), .. created.Select(item => item.File)],
        };

        // Önceki sürüm yalnız kütüphane değişince ilerler; tema değiştirmek geri dönüş noktasını eskitmez.
        var movesPrevious = !keepPrevious && _manifestContent is not null && documents.Keys.Any(VaultDocuments.Library.Contains);
        var nextPrevious = movesPrevious ? _manifest : _previous;
        var retained = RetainedFiles(next, nextPrevious).Select(file => file.Id).ToHashSet();
        var obsolete = RetainedFiles(_manifest, _previous).Where(file => !retained.Contains(file.Id));

        var journal = new VaultJournal(Paths(created.Select(item => item.File)), Paths(obsolete));
        await WriteAsync(JournalFile, JsonSerializer.SerializeToUtf8Bytes(journal, MulipJson.Options)).ConfigureAwait(false);
        StepReached?.Invoke("journal");

        foreach (var (file, blob) in created)
        {
            await WriteAsync(file.Path(), blob).ConfigureAwait(false);
            StepReached?.Invoke($"file:{file.Name}");
            await WriteAsync(file.MirrorPath(), blob).ConfigureAwait(false);
            StepReached?.Invoke($"mirror:{file.Name}");
        }

        if (movesPrevious)
        {
            await WriteAsync(PreviousManifestFile, _manifestContent!).ConfigureAwait(false);
            StepReached?.Invoke("previous-manifest");
        }

        var content = Encrypt(next);
        await WriteAsync(ManifestFile, content).ConfigureAwait(false);

        // Manifest değişti: kayıt artık geçerlidir. Bundan sonraki hatalar yalnız temizliği erteler.
        (_manifest, _previous, _manifestContent) = (next, nextPrevious, content);
        StepReached?.Invoke("manifest");
        try
        {
            await WriteAsync(ManifestMirror, content).ConfigureAwait(false);
            StepReached?.Invoke("manifest-mirror");
            await FinishInterruptedCommitAsync(isStartup: false).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Günlük yerinde kalır; temizlik sonraki kayıtta veya açılışta tamamlanır.
        }
    }

    private async Task LoadManifestsAsync()
    {
        var primary = TryDecryptManifest(await ReadIfExistsAsync(ManifestFile).ConfigureAwait(false));
        var mirror = TryDecryptManifest(await ReadIfExistsAsync(ManifestMirror).ConfigureAwait(false));
        var previous = TryDecryptManifest(await ReadIfExistsAsync(PreviousManifestFile).ConfigureAwait(false));
        _previous = previous?.Manifest;

        var current = primary is not null && (mirror is null || primary.Value.Manifest.Revision >= mirror.Value.Manifest.Revision)
            ? primary
            : mirror;
        if (current is null)
        {
            current = previous ?? throw new VaultDamagedException(ManifestFile);
            PreserveDamagedManifest();
            _startupFindings.Add(new(IntegrityProblem.DamagedManifest, IntegrityAction.UsedPreviousVersion, ManifestFile));
        }

        (_manifest, _manifestContent) = current.Value;
        await SyncManifestCopiesAsync(_startupFindings).ConfigureAwait(false);
    }

    /// <summary>Üç manifest dosyasını geçerli duruma getirir; yalnız okunamayanları sorun olarak bildirir.</summary>
    private async Task SyncManifestCopiesAsync(List<IntegrityFinding> findings)
    {
        foreach (var path in new[] { ManifestFile, ManifestMirror })
        {
            var content = await ReadIfExistsAsync(path).ConfigureAwait(false);
            if (content is null || !content.AsSpan().SequenceEqual(_manifestContent))
            {
                // Eski ama sağlam kopya, yarım kalan kaydın doğal sonucudur; bozukluk değildir.
                if (TryDecryptManifest(content) is null && findings.All(finding => finding.Problem != IntegrityProblem.DamagedManifest))
                {
                    findings.Add(new(IntegrityProblem.DamagedManifest, IntegrityAction.RestoredFromCopy, path));
                }

                await WriteAsync(path, _manifestContent!).ConfigureAwait(false);
            }
        }

        if (File.Exists(Full(PreviousManifestFile))
            && TryDecryptManifest(await ReadIfExistsAsync(PreviousManifestFile).ConfigureAwait(false)) is null)
        {
            var content = _previous is null ? _manifestContent! : Encrypt(_previous);
            await WriteAsync(PreviousManifestFile, content).ConfigureAwait(false);
            _previous ??= _manifest;
            findings.Add(new(IntegrityProblem.DamagedManifest, IntegrityAction.RestoredFromCopy, PreviousManifestFile));
        }
    }

    /// <summary>Günlükteki dosyalardan hiçbir manifestte geçmeyenleri siler. Günlükte olmayan dosyaya dokunmaz.</summary>
    private async Task FinishInterruptedCommitAsync(bool isStartup)
    {
        var content = await ReadIfExistsAsync(JournalFile).ConfigureAwait(false);
        DeleteAbandonedTemporaryFiles(includeRecent: isStartup && content is not null);
        if (content is null)
        {
            return;
        }

        VaultJournal? journal = null;
        try
        {
            journal = JsonSerializer.Deserialize<VaultJournal>(content, MulipJson.Options);
        }
        catch (JsonException)
        {
            // Günlük okunamıyorsa silinecek dosya tahmin edilmez; fazlalıklar "tanınmayan dosya" olarak bildirilir.
        }

        var retained = Paths(RetainedFiles(_manifest, _previous)).ToHashSet(StringComparer.Ordinal);
        foreach (var path in (journal?.Created ?? []).Concat(journal?.Obsolete ?? []))
        {
            if (path is not null && AccountFiles.IsDocument(path) && !retained.Contains(path) && File.Exists(Full(path)))
            {
                File.Delete(Full(path));
            }
        }

        File.Delete(Full(JournalFile));
        if (isStartup)
        {
            _startupFindings.Add(new(IntegrityProblem.InterruptedOperation, IntegrityAction.RolledBack, JournalFile));
        }
    }

    private async Task TryFinishInterruptedCommitAsync()
    {
        try
        {
            await FinishInterruptedCommitAsync(isStartup: false).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Çağırana asıl hata iletilir; artıklar sonraki açılışta temizlenir.
        }
    }

    private async Task<byte[]?> ReadFromAsync(Func<VaultManifest?> manifest, string name, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureUsable();
            if (manifest()?.Find(name) is not { } file)
            {
                return null;
            }

            return await CheckFileAsync(file, _startupFindings).ConfigureAwait(false) ?? throw new VaultDamagedException(file.Path());
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Dosyayı ve kopyasını okur; biri bozuk veya eksikse sağlam olandan yeniden yazar.</summary>
    /// <returns>Çözülmüş içerik; ikisi de okunamıyorsa <c>null</c>.</returns>
    private async Task<byte[]?> CheckFileAsync(VaultFile file, List<IntegrityFinding> findings)
    {
        var primary = await ReadIfExistsAsync(file.Path()).ConfigureAwait(false);
        var mirror = await ReadIfExistsAsync(file.MirrorPath()).ConfigureAwait(false);
        var content = Decrypt(file, primary);
        var mirrorContent = Decrypt(file, mirror);

        if (content is null && mirrorContent is null)
        {
            Report(file.Path(), primary, IntegrityAction.LeftUntouched);
            return null;
        }

        if (content is null)
        {
            await WriteAsync(file.Path(), mirror!).ConfigureAwait(false);
            Report(file.Path(), primary, IntegrityAction.RestoredFromCopy);
        }
        else if (mirrorContent is null)
        {
            await WriteAsync(file.MirrorPath(), primary!).ConfigureAwait(false);
            Report(file.MirrorPath(), mirror, IntegrityAction.RestoredFromCopy);
        }

        return content ?? mirrorContent;

        void Report(string path, byte[]? found, IntegrityAction action)
        {
            var finding = new IntegrityFinding(
                found is null ? IntegrityProblem.MissingFile : IntegrityProblem.DamagedFile, action, path);
            if (!findings.Contains(finding))
            {
                findings.Add(finding);
            }
        }
    }

    private IEnumerable<IntegrityFinding> FindUnknownFiles()
    {
        var known = Paths(RetainedFiles(_manifest, _previous))
            .Concat([ManifestFile, ManifestMirror, PreviousManifestFile, JournalFile, LockFile,
                HeaderFile, Path.Combine(RecoveryDirectory, HeaderFile)])
            .ToHashSet(StringComparer.Ordinal);

        return Directory.EnumerateFiles(_folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(_folder, path))
            .Where(path => !known.Contains(path)
                && !AccountFiles.IsWork(path)
                // Görselleri, sözleri ve medyayı AccountSession, kütüphane kayıtlarıyla karşılaştırarak denetler.
                && !FileDirectories.Any(directory => path.StartsWith(directory + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                && !path.StartsWith(Path.Combine(RecoveryDirectory, DamagedPrefix), StringComparison.Ordinal)
                && !path.StartsWith(Path.Combine(RecoveryDirectory, VersionPrefix), StringComparison.Ordinal)
                && !path.StartsWith(Path.Combine(RecoveryDirectory, SnapshotPrefix), StringComparison.Ordinal))
            .Select(path => new IntegrityFinding(IntegrityProblem.UnknownFile, IntegrityAction.LeftUntouched, path))
            .ToList();
    }

    /// <summary>
    /// Önceki sürümler, yenilenen geçmiş ve arama dizini dosyalarının eskisini silmiyordu. Yalnız bu hesabın anahtarıyla
    /// açılan ve yerine daha yenisi geçerli olan dosya silinir; ötekiler "tanınmayan dosya" olarak kalır.
    /// </summary>
    private async Task<bool> TryDeleteReplacedAsync(string path)
    {
        var name = Path.GetFileName(path).Split('.')[0];
        if (!AccountFiles.IsDocument(path)
            || (name != DocumentNames.SearchIndex && !name.StartsWith(DocumentNames.HistoryPrefix, StringComparison.Ordinal))
            || _manifest.Find(name) is not { } current
            || File.GetLastWriteTimeUtc(Full(path)) >= current.SavedAt.UtcDateTime)
        {
            return false;
        }

        try
        {
            _ = EncryptedBlob.Decrypt(_key, _accountId, name, await File.ReadAllBytesAsync(Full(path)).ConfigureAwait(false));
            File.Delete(Full(path));
            return true;
        }
        catch (Exception exception) when (exception is CryptographicException or NewerFormatException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task EnsureNotChangedOutsideAsync()
    {
        var onDisk = await ReadIfExistsAsync(ManifestFile).ConfigureAwait(false);
        if (onDisk is not null
            && !onDisk.AsSpan().SequenceEqual(_manifestContent)
            && TryDecryptManifest(onDisk) is not null)
        {
            throw new LibraryChangedOutsideException();
        }
    }

    /// <summary>Klasör yoksa yazmayı durdurur; boş bir hesap oluşturmaz (Belge 03 §18).</summary>
    private void EnsureUsable()
    {
        if (_isClosed)
        {
            throw new IOException("Hesap kapatıldı.");
        }

        if (!File.Exists(Full(HeaderFile)) && !File.Exists(Full(Path.Combine(RecoveryDirectory, HeaderFile))))
        {
            StorageLost?.Invoke(this, EventArgs.Empty);
            throw new IOException("Hesap klasörüne erişilemiyor.");
        }
    }

    private void AcquireLock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Full(LockFile))!);
        try
        {
            _lock = new FileStream(
                Full(LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException) when (File.Exists(Full(LockFile)))
        {
            throw new VaultAlreadyOpenException();
        }
    }

    private void PreserveDamagedManifest()
    {
        var target = Path.Combine(_folder, RecoveryDirectory, $"{DamagedPrefix}{_clock.GetUtcNow():yyyyMMdd'T'HHmmssfff'Z'}");
        Directory.CreateDirectory(target);
        if (File.Exists(Full(ManifestFile)))
        {
            File.Copy(Full(ManifestFile), Path.Combine(target, ManifestFile));
        }
    }

    /// <summary>Yalnız Mulip'in adlandırdığı geçici dosyaları siler; yenileri ancak yarım kayıt kanıtı varsa.</summary>
    private void DeleteAbandonedTemporaryFiles(bool includeRecent)
    {
        var limit = _clock.GetUtcNow().UtcDateTime.AddHours(-1);
        foreach (var path in Directory.EnumerateFiles(_folder, "*.tmp", SearchOption.AllDirectories))
        {
            if (TemporaryFile().IsMatch(path) && (includeRecent || File.GetLastWriteTimeUtc(path) < limit))
            {
                File.Delete(path);
            }
        }
    }

    private byte[]? Decrypt(VaultFile file, byte[]? blob)
    {
        if (blob is null || blob.Length != file.Size || Convert.ToHexStringLower(SHA256.HashData(blob)) != file.Sha256)
        {
            return null;
        }

        try
        {
            var (id, content) = EncryptedBlob.Decrypt(_key, _accountId, file.Name, blob);
            return id == file.Id ? content : null;
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    private byte[] Encrypt(VaultManifest manifest) => EncryptedBlob.Encrypt(
        _key, _accountId, ManifestType, Guid.NewGuid(), JsonSerializer.SerializeToUtf8Bytes(manifest, MulipJson.Options));

    private (VaultManifest Manifest, byte[] Content)? TryDecryptManifest(byte[]? blob)
    {
        if (blob is null)
        {
            return null;
        }

        try
        {
            var (_, content) = EncryptedBlob.Decrypt(_key, _accountId, ManifestType, blob);
            var manifest = JsonSerializer.Deserialize<VaultManifest>(content, MulipJson.Options);
            return manifest switch
            {
                null => null,
                { SchemaVersion: > 1 } => throw new NewerFormatException(),
                _ => (manifest, blob),
            };
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<VaultFile> RetainedFiles(VaultManifest current, VaultManifest? previous) =>
        current.Files.Concat(previous?.Files ?? []).DistinctBy(file => file.Id);

    private static List<string> Paths(IEnumerable<VaultFile> files) =>
        [.. files.SelectMany(file => new[] { file.Path(), file.MirrorPath() })];

    private string Full(string path) => Path.Combine(_folder, path);

    private Task WriteAsync(string path, byte[] content) => AtomicFileWriter.WriteAsync(Full(path), content);

    private async Task<byte[]?> ReadIfExistsAsync(string path)
    {
        try
        {
            return await File.ReadAllBytesAsync(Full(path)).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"\.[0-9a-f]{32}\.tmp$")]
    private static partial Regex TemporaryFile();
}
