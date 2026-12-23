using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Mulip.Application.Backup;
using Mulip.Infrastructure.Backup;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts.Backup;

/// <summary>Yedeğin ilk parçası: tanıtım. Sır içermez.</summary>
internal sealed record PlainBackupHeader(string Format, int FormatVersion, Guid AccountId, string AccountName, DateTimeOffset CreatedAt);

/// <param name="Path">Hesap klasörüne göreli ad, <c>/</c> ile.</param>
internal sealed record PlainBackupFile(string Path, long Size, string Sha256);

internal sealed record PlainBackupManifest(Guid AccountId, DateTimeOffset CreatedAt, IReadOnlyList<PlainBackupFile> Files);

/// <summary>
/// <c>.mylibrary-open</c>: sıkıştırmasız ZIP64. Şifresiz ve parolasızdır; her dosyanın boyutu ve SHA-256 özeti listede
/// durur (Belge 03 §13, Aşama 13; <c>docs/security/Yedek_Bicimi.md</c>).
/// </summary>
internal static partial class PlainBackupFormat
{
    public const string Name = "mulip-open-backup";

    /// <summary>Sürüm 2: müzik dosyaları MP3 ve M4A da olabilir (23.12.2026). Sürüm 1 yedekler okunmaya devam eder.</summary>
    public const int Version = 2;

    public const string HeaderEntry = "mulip-open-backup.json";
    public const string ManifestEntry = "manifest.json";
    public const int MaxHeaderSize = 64 * 1024;
    public const int MaxManifestSize = 512 * 1024 * 1024;
    public const int BufferSize = 1 << 20;

    public static string FileEntry(int index) => $"files/{index:D6}";

    /// <summary>
    /// Yedeğe giren dosyalar: hesap belgesi, kayıtlar, geçmiş ve medya. Oturum dosyaları, işlem artıkları, kurtarma kopyaları
    /// ve bu bilgisayara ait belgeler (bildirimler, pencere) girmez.
    /// </summary>
    public static bool IsIncluded(string relativePath) => Included().IsMatch(relativePath.Replace('\\', '/'));

    private const string Id = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";

    [GeneratedRegex(
        $@"^(account\.json|library(\.previous)?\.json|(settings|playback|integrity|goals|smart-mix|operations|search-index)\.json"
        + $@"|History/\d{{4}}/\d{{2}}\.json|Music/{Id}\.(flac|mp3|m4a)|Artwork/{Id}\.jpg|Lyrics/{Id}\.json|Videos/{Id}\.mp4|Canvas/{Id}\.mp4)$")]
    private static partial Regex Included();
}

/// <summary>Yedeği parça parça yazar; dosyalar belleğe alınmaz.</summary>
internal sealed class PlainBackupWriter : IDisposable
{
    private readonly ZipArchive _archive;
    private readonly List<PlainBackupFile> _files = [];
    private readonly PlainBackupHeader _header;

    public PlainBackupWriter(Stream target, PlainBackupHeader header)
    {
        _header = header;
        _archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        using var stream = Create(PlainBackupFormat.HeaderEntry);
        JsonSerializer.Serialize(stream, header, MulipJson.Options);
    }

    public async Task AddAsync(string relativePath, Stream source, Action<long>? copied, CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var (buffer, size) = (new byte[PlainBackupFormat.BufferSize], 0L);
        await using (var target = Create(PlainBackupFormat.FileEntry(_files.Count)))
        {
            while (await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is var read and > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                hash.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                size += read;
                copied?.Invoke(read);
            }
        }

        _files.Add(new PlainBackupFile(relativePath.Replace('\\', '/'), size, Convert.ToHexStringLower(hash.GetHashAndReset())));
    }

    /// <summary>Listeyi yazar ve ZIP'i tamamlar. Çağrılmadan kapanan dosya geçerli bir yedek olmaz.</summary>
    public void Finish()
    {
        using (var stream = Create(PlainBackupFormat.ManifestEntry))
        {
            JsonSerializer.Serialize(stream, new PlainBackupManifest(_header.AccountId, _header.CreatedAt, _files), MulipJson.Options);
        }

        _archive.Dispose();
    }

    public void Dispose()
    {
        try
        {
            _archive.Dispose();
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException)
        {
            // Yarım dosya zaten silinecek; asıl hata çağırana iletilir.
        }
    }

    private Stream Create(string name) => _archive.CreateEntry(name, CompressionLevel.NoCompression).Open();
}

/// <summary>
/// Yedeği okur. Dosya güvenilmez sayılır: adlar yalnız tanınan biçimdeyse ve hesap klasörünün içinde kalıyorsa diske
/// yazılır, boyutlar sınırlıdır, listede olmayan veya yinelenen parça kabul edilmez, her parça özetiyle denetlenir.
/// </summary>
internal sealed class PlainBackupReader : IOpenedPlainBackup
{
    private readonly FileStream _stream;
    private readonly ZipArchive _archive;
    private readonly Dictionary<string, ZipArchiveEntry> _entries;
    private readonly Dictionary<string, int> _index;

    private PlainBackupReader(
        FileStream stream, ZipArchive archive, Dictionary<string, ZipArchiveEntry> entries, PlainBackupHeader header, PlainBackupManifest manifest)
    {
        (_stream, _archive, _entries, Header, Manifest) = (stream, archive, entries, header, manifest);
        _index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < manifest.Files.Count; i++)
        {
            var file = manifest.Files[i];
            if (!PlainBackupFormat.IsIncluded(file.Path) || file.Size < 0 || file.Sha256.Length != 64 || !_index.TryAdd(file.Path, i))
            {
                throw new BackupException(BackupError.Damaged);
            }
        }

        if (!_index.ContainsKey(PlainAccountDocument.FileName))
        {
            throw new BackupException(BackupError.Damaged);
        }
    }

    public PlainBackupHeader Header { get; }

    public PlainBackupManifest Manifest { get; }

    public Guid AccountId => Header.AccountId;

    public string AccountName => Header.AccountName;

    public DateTimeOffset CreatedAt => Header.CreatedAt;

    public long Size => _stream.Length;

    public IEnumerable<string> Paths => Manifest.Files.Select(file => file.Path);

    /// <summary>Açık kaldığı sürece dosya değiştirilemez.</summary>
    /// <exception cref="BackupException">Yedek açılamadı.</exception>
    public static PlainBackupReader Open(string path)
    {
        FileStream? stream = null;
        ZipArchive? archive = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, PlainBackupFormat.BufferSize);
            try
            {
                archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            }
            catch (InvalidDataException exception)
            {
                throw new BackupException(BackupError.NotABackup, exception);
            }

            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries)
            {
                if (!entries.TryAdd(entry.FullName, entry))
                {
                    throw new BackupException(BackupError.Damaged);
                }
            }

            if (!entries.TryGetValue(PlainBackupFormat.HeaderEntry, out var headerEntry))
            {
                throw new BackupException(BackupError.NotABackup);
            }

            var header = Read<PlainBackupHeader>(headerEntry, PlainBackupFormat.MaxHeaderSize);
            if (header.Format != PlainBackupFormat.Name)
            {
                throw new BackupException(BackupError.NotABackup);
            }

            if (header.FormatVersion > PlainBackupFormat.Version)
            {
                throw new BackupException(BackupError.NewerVersion);
            }

            if (header.FormatVersion < 1 || header.AccountId == Guid.Empty
                || !entries.TryGetValue(PlainBackupFormat.ManifestEntry, out var manifestEntry))
            {
                throw new BackupException(BackupError.Damaged);
            }

            var manifest = Read<PlainBackupManifest>(manifestEntry, PlainBackupFormat.MaxManifestSize);
            if (manifest.AccountId != header.AccountId || manifest.CreatedAt != header.CreatedAt || manifest.Files is null)
            {
                throw new BackupException(BackupError.Damaged);
            }

            return new PlainBackupReader(stream, archive, entries, header, manifest);
        }
        catch (Exception exception)
        {
            archive?.Dispose();
            stream?.Dispose();
            throw exception switch
            {
                BackupException or IOException or UnauthorizedAccessException => exception,
                _ => new BackupException(BackupError.Damaged, exception),
            };
        }
    }

    public bool Contains(string relativePath) => _index.ContainsKey(relativePath.Replace('\\', '/'));

    public long SizeOf(string relativePath) => Manifest.Files[_index[relativePath.Replace('\\', '/')]].Size;

    /// <summary>Bütün parçaların boyutunu ve özetini listeyle karşılaştırır; ZIP'te fazladan parça olmadığını denetler.</summary>
    public async Task VerifyAsync(IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (_entries.Count != Manifest.Files.Count + 2)
        {
            throw new BackupException(BackupError.Damaged);
        }

        var (total, done) = (Math.Max(1, Manifest.Files.Sum(file => file.Size)), 0L);
        for (var i = 0; i < Manifest.Files.Count; i++)
        {
            await CopyVerifiedAsync(i, Stream.Null, read =>
            {
                done += read;
                progress?.Report(Math.Min(1, (double)done / total));
            }, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Dosyayı hesap klasöründeki aynı göreli yerine yazar ve özetini denetler.</summary>
    /// <param name="root">Hesap klasörü veya hazırlık klasörü.</param>
    public async Task ExtractAsync(string relativePath, string root, Action<long>? copied, CancellationToken cancellationToken)
    {
        var target = SafePath(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        await using (var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, PlainBackupFormat.BufferSize, FileOptions.Asynchronous))
        {
            await CopyVerifiedAsync(_index[relativePath.Replace('\\', '/')], output, copied, cancellationToken).ConfigureAwait(false);
            output.Flush(flushToDisk: true);
        }
    }

    /// <summary>Küçük bir dosyayı (ör. <c>account.json</c>) özetini denetleyerek belleğe okur.</summary>
    public async Task<byte[]> ReadAllAsync(string relativePath, CancellationToken cancellationToken)
    {
        var index = _index[relativePath.Replace('\\', '/')];
        if (Manifest.Files[index].Size > PlainBackupFormat.MaxHeaderSize)
        {
            throw new BackupException(BackupError.Damaged);
        }

        using var buffer = new MemoryStream();
        await CopyVerifiedAsync(index, buffer, null, cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }

    public void Dispose()
    {
        _archive.Dispose();
        _stream.Dispose();
    }

    /// <summary>Göreli ad, kökün dışına çıkamaz; ZIP'teki ad hiçbir zaman yol olarak kullanılmaz.</summary>
    public static string SafePath(string root, string relativePath)
    {
        if (!PlainBackupFormat.IsIncluded(relativePath))
        {
            throw new BackupException(BackupError.Damaged);
        }

        var full = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        return full.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            ? full
            : throw new BackupException(BackupError.Damaged);
    }

    private async Task CopyVerifiedAsync(int index, Stream target, Action<long>? copied, CancellationToken cancellationToken)
    {
        var file = Manifest.Files[index];
        if (!_entries.TryGetValue(PlainBackupFormat.FileEntry(index), out var entry) || entry.Length != file.Size)
        {
            throw new BackupException(BackupError.Damaged);
        }

        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var (buffer, size) = (new byte[PlainBackupFormat.BufferSize], 0L);
        await using var source = entry.Open();
        while (await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false) is var read and > 0)
        {
            size += read;
            if (size > file.Size)
            {
                throw new BackupException(BackupError.Damaged);
            }

            hash.AppendData(buffer, 0, read);
            await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            copied?.Invoke(read);
        }

        if (size != file.Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != file.Sha256)
        {
            throw new BackupException(BackupError.Damaged);
        }
    }

    private static T Read<T>(ZipArchiveEntry entry, int limit)
    {
        if (entry.Length > limit)
        {
            throw new BackupException(BackupError.Damaged);
        }

        using var stream = entry.Open();
        return JsonSerializer.Deserialize<T>(stream, MulipJson.Options) ?? throw new BackupException(BackupError.Damaged);
    }
}
