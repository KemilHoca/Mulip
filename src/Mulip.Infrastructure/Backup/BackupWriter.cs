using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Backup;

/// <summary>Yedeği parça parça yazar; dosyaların tamamı belleğe alınmaz.</summary>
internal sealed class BackupWriter : IDisposable
{
    private const int BufferSize = 1 << 20;

    private readonly ZipArchive _archive;
    private readonly List<BackupFile> _files = [];

    public BackupWriter(Stream target, BackupHeader header)
    {
        _archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        using var stream = Create(BackupFormat.HeaderEntry);
        JsonSerializer.Serialize(stream, header, MulipJson.Options);
    }

    public int Count => _files.Count;

    /// <param name="copied">Her parçadan sonra yazılan bayt sayısı.</param>
    public async Task AddAsync(
        BackupFileKind kind, string name, Guid id, Stream source, Action<long>? copied = null, CancellationToken cancellationToken = default)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var (buffer, size) = (new byte[BufferSize], 0L);
        await using (var target = Create(BackupFormat.FileEntry(_files.Count)))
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

        _files.Add(new BackupFile(kind, name, id, size, Convert.ToHexStringLower(hash.GetHashAndReset())));
    }

    /// <summary>Listeyi yazar ve ZIP'i tamamlar. Çağrılmadan kapanan dosya geçerli bir yedek olmaz.</summary>
    public void Finish(MasterKey key, Guid accountId, DateTimeOffset createdAt, string accountName)
    {
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new BackupManifest(accountId, createdAt, accountName, _files), MulipJson.Options);
        using (var stream = Create(BackupFormat.ManifestEntry))
        {
            stream.Write(EncryptedBlob.Encrypt(key, accountId, BackupFormat.ManifestType, Guid.NewGuid(), manifest));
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
