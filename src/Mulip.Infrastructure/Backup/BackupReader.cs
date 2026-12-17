using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Backup;

/// <summary>
/// Yedeği okur. Dosya güvenilmez sayılır: ZIP içindeki adlar hiçbir zaman disk yolu olarak kullanılmaz, boyutlar sınırlıdır
/// ve şifreli listede olmayan parça kabul edilmez.
/// </summary>
internal sealed class BackupReader : IOpenedBackup
{
    private const int BufferSize = 1 << 20;

    private readonly FileStream _stream;
    private readonly ZipArchive _archive;
    private readonly Dictionary<string, ZipArchiveEntry> _entries;
    private readonly Lock _lock = new();
    private Dictionary<(BackupFileKind, string, Guid), int> _index = [];

    private BackupReader(FileStream stream, ZipArchive archive, Dictionary<string, ZipArchiveEntry> entries, BackupHeader header)
    {
        (_stream, _archive, _entries, Header) = (stream, archive, entries, header);
    }

    public BackupHeader Header { get; }

    public MasterKey Key { get; private set; } = null!;

    public BackupManifest Manifest { get; private set; } = null!;

    public Guid AccountId => Header.AccountId;

    public string AccountName => Manifest.AccountName;

    public DateTimeOffset CreatedAt => Manifest.CreatedAt;

    public long Size => _stream.Length;

    /// <summary>Açık kaldığı sürece dosya değiştirilemez.</summary>
    /// <exception cref="BackupException">Yedek açılamadı.</exception>
    public static BackupReader Open(string path, string password)
    {
        FileStream? stream = null;
        ZipArchive? archive = null;
        BackupReader? reader = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize);
            archive = OpenArchive(stream);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries)
            {
                // Aynı adlı iki parçadan hangisinin geçerli olduğu tahmin edilmez.
                if (!entries.TryAdd(entry.FullName, entry))
                {
                    throw new BackupException(BackupError.Damaged);
                }
            }

            reader = new BackupReader(stream, archive, entries, ReadHeader(entries));
            reader.Unlock(password);
            return reader;
        }
        catch (Exception exception)
        {
            reader?.Dispose();
            archive?.Dispose();
            stream?.Dispose();
            throw exception switch
            {
                InvalidDataException => new BackupException(BackupError.Damaged, exception),
                NewerFormatException => new BackupException(BackupError.NewerVersion, exception),
                _ => exception is BackupException or IOException or UnauthorizedAccessException ? exception : new BackupException(BackupError.Damaged, exception),
            };
        }
    }

    /// <summary>Bütün parçaların boyutunu ve özetini şifreli listeyle karşılaştırır; ZIP'te fazladan parça olmadığını denetler.</summary>
    public async Task VerifyAsync(IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        if (_entries.Count != Manifest.Files.Count + 2)
        {
            throw new BackupException(BackupError.Damaged);
        }

        var (total, done, buffer) = (Math.Max(1, Manifest.Files.Sum(file => file.Size)), 0L, new byte[BufferSize]);
        for (var i = 0; i < Manifest.Files.Count; i++)
        {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using var source = OpenEntry(i);
            var size = 0L;
            while (await ReadAsync(source, buffer, cancellationToken).ConfigureAwait(false) is var read and > 0)
            {
                hash.AppendData(buffer, 0, read);
                size += read;
                done += read;
                progress?.Report(Math.Min(1, (double)done / total));
            }

            if (size != Manifest.Files[i].Size || Convert.ToHexStringLower(hash.GetHashAndReset()) != Manifest.Files[i].Sha256)
            {
                throw new BackupException(BackupError.Damaged);
            }
        }
    }

    /// <summary>Her dosyanın bu hesabın anahtarıyla gerçekten açıldığını denetler.</summary>
    public void VerifyContent(CancellationToken cancellationToken = default)
    {
        foreach (var file in Manifest.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _ = Read(file.Kind, file.Name, file.Id);
        }
    }

    /// <returns>Çözülmüş belge, görsel veya söz; yedekte yoksa <c>null</c>.</returns>
    /// <exception cref="BackupException">Parça bozuk.</exception>
    public byte[]? Read(BackupFileKind kind, string name, Guid id)
    {
        if (!_index.TryGetValue((kind, name, kind == BackupFileKind.Document ? Guid.Empty : id), out var index))
        {
            return null;
        }

        var file = Manifest.Files[index];
        var blob = new byte[file.Size];
        lock (_lock)
        {
            try
            {
                using var source = OpenEntry(index);
                source.ReadExactly(blob);
            }
            catch (Exception exception) when (exception is EndOfStreamException or InvalidDataException)
            {
                throw new BackupException(BackupError.Damaged, exception);
            }
        }

        try
        {
            var (storedId, content) = EncryptedBlob.Decrypt(Key, AccountId, TypeOf(file), blob);
            return storedId == file.Id ? content : throw new BackupException(BackupError.Damaged);
        }
        catch (CryptographicException exception)
        {
            throw new BackupException(BackupError.Damaged, exception);
        }
        catch (NewerFormatException exception)
        {
            throw new BackupException(BackupError.NewerVersion, exception);
        }
    }

    public byte[]? ReadDocument(string name) => Read(BackupFileKind.Document, name, default);

    public bool Contains(BackupFileKind kind, Guid id) => _index.ContainsKey((kind, "", id));

    public IEnumerable<string> Documents => Manifest.Files.Where(file => file.Kind == BackupFileKind.Document).Select(file => file.Name);

    public void Dispose()
    {
        Key?.Dispose();
        _archive.Dispose();
        _stream.Dispose();
    }

    private static ZipArchive OpenArchive(Stream stream)
    {
        // "PK" ile başlamayan dosya bozuk yedek değil, başka bir dosyadır.
        if (stream.ReadByte() != 'P' || stream.ReadByte() != 'K')
        {
            throw new BackupException(BackupError.NotABackup);
        }

        stream.Position = 0;
        return new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true, Encoding.UTF8);
    }

    private static BackupHeader ReadHeader(Dictionary<string, ZipArchiveEntry> entries)
    {
        if (!entries.TryGetValue(BackupFormat.HeaderEntry, out var entry))
        {
            throw new BackupException(BackupError.NotABackup);
        }

        var content = ReadAll(entry, BackupFormat.MaxHeaderSize);
        try
        {
            // Sürüm, bölümün geri kalanından önce okunur; yeni sürümün alanları tanınmayabilir.
            var version = JsonSerializer.Deserialize<VersionInfo>(content, MulipJson.Options);
            if (version?.Format != BackupFormat.Name)
            {
                throw new BackupException(BackupError.NotABackup);
            }

            if (version.FormatVersion > BackupFormat.Version)
            {
                throw new BackupException(BackupError.NewerVersion);
            }

            return JsonSerializer.Deserialize<BackupHeader>(content, MulipJson.Options) is { FormatVersion: BackupFormat.Version } header
                ? header
                : throw new BackupException(BackupError.Damaged);
        }
        catch (JsonException exception)
        {
            throw new BackupException(BackupError.Damaged, exception);
        }
    }

    private void Unlock(string password)
    {
        var secret = Encoding.UTF8.GetBytes(password);
        try
        {
            Key = Header.BackupPassword.TryOpen(AccountId, CredentialKind.BackupPassword, secret) ?? throw new BackupException(BackupError.WrongPassword);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }

        if (!_entries.TryGetValue(BackupFormat.ManifestEntry, out var entry))
        {
            throw new BackupException(BackupError.Damaged);
        }

        var (_, content) = EncryptedBlob.Decrypt(Key, AccountId, BackupFormat.ManifestType, ReadAll(entry, BackupFormat.MaxManifestSize));
        var manifest = JsonSerializer.Deserialize<BackupManifest>(content, MulipJson.Options);
        if (manifest is null || manifest.AccountId != AccountId || manifest.CreatedAt != Header.CreatedAt
            || manifest.Files.Any(file => file is null || file.Size < 0))
        {
            throw new BackupException(BackupError.Damaged);
        }

        Manifest = manifest;
        _index = manifest.Files.Select((file, index) => (Key: (file.Kind, file.Name, file.Kind == BackupFileKind.Document ? Guid.Empty : file.Id), index))
            .ToDictionary(pair => pair.Key, pair => pair.index);
    }

    private Stream OpenEntry(int index) =>
        _entries.TryGetValue(BackupFormat.FileEntry(index), out var entry) && entry.Length == Manifest.Files[index].Size
            ? entry.Open()
            : throw new BackupException(BackupError.Damaged);

    private static byte[] ReadAll(ZipArchiveEntry entry, int limit)
    {
        if (entry.Length > limit)
        {
            throw new BackupException(BackupError.Damaged);
        }

        var content = new byte[entry.Length];
        using var stream = entry.Open();
        try
        {
            stream.ReadExactly(content);
            return content;
        }
        catch (EndOfStreamException exception)
        {
            throw new BackupException(BackupError.Damaged, exception);
        }
    }

    private static async ValueTask<int> ReadAsync(Stream source, byte[] buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await source.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidDataException exception)
        {
            throw new BackupException(BackupError.Damaged, exception);
        }
    }

    private static string TypeOf(BackupFile file) => file.Kind switch
    {
        BackupFileKind.Document => file.Name,
        BackupFileKind.Artwork => EncryptedFileStore.ArtworkType,
        _ => EncryptedFileStore.LyricsType,
    };

    private sealed record VersionInfo(string? Format, int FormatVersion);
}
