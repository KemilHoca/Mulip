using System.Security.Cryptography;
using Mulip.Application.Import;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Hesabın görselleri veya söz metinleri. Hesap kayıtlarıyla aynı şifreli biçimi (<see cref="EncryptedBlob"/>) kullanır; dosya,
/// hesaba, türüne ve kendi kimliğine bağlıdır. Çözülmüş içerik yalnız bellektedir, diske yazılmaz.
/// </summary>
internal sealed class EncryptedFileStore(
    string folder, string directoryName, string fileExtension, string blobType, Guid accountId, MasterKey key) : IFileStore
{
    public const string ArtworkDirectory = "Artwork";
    public const string LyricsDirectory = "Lyrics";
    public const string ArtworkType = "artwork";
    public const string LyricsType = "lyrics";

    private readonly string _extension = $"{fileExtension}.enc";
    private readonly Lock _lock = new();
    private bool _isClosed;

    public static EncryptedFileStore ForArtwork(string folder, Guid accountId, MasterKey key) =>
        new(folder, ArtworkDirectory, ".jpg", ArtworkType, accountId, key);

    public static EncryptedFileStore ForLyrics(string folder, Guid accountId, MasterKey key) =>
        new(folder, LyricsDirectory, ".json", LyricsType, accountId, key);

    private string Folder => Path.Combine(folder, directoryName);

    public void Save(Guid id, byte[] content)
    {
        lock (_lock)
        {
            EnsureOpen();

            // Disk çıkarılmışsa klasör yeniden oluşturulmaz; dosya yanlış yere yazılmaz.
            if (!Directory.Exists(folder))
            {
                throw new IOException("Hesap klasörü bulunamadı.");
            }

            Directory.CreateDirectory(Folder);
            var blob = EncryptedBlob.Encrypt(key, accountId, blobType, id, content);
            var temporary = $"{PathOf(id)}.{Guid.NewGuid():N}.tmp";
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(blob);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporary, PathOf(id), overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }
        }
    }

    /// <summary>Dosyayı çözüp doğrular ve diskteki şifreli hâlini verir.</summary>
    /// <exception cref="InvalidDataException">Dosya bozuk veya bu hesaba ait değil.</exception>
    public byte[] ReadEncrypted(Guid id)
    {
        var blob = File.ReadAllBytes(PathOf(id));
        Decrypt(id, blob).Dispose();
        return blob;
    }

    /// <summary>Aynı hesabın hazırlık klasöründe doğrulanmış dosyasını bu klasöre alır.</summary>
    public void TakeFrom(EncryptedFileStore staging, Guid id)
    {
        Directory.CreateDirectory(Folder);
        File.Move(staging.PathOf(id), PathOf(id), overwrite: false);
    }

    public long SizeOf(Guid id) => new FileInfo(PathOf(id)) is { Exists: true } file ? file.Length : 0;

    public Stream Open(Guid id) => Decrypt(id, File.ReadAllBytes(PathOf(id)));

    private MemoryStream Decrypt(Guid id, byte[] blob)
    {
        lock (_lock)
        {
            EnsureOpen();
            try
            {
                var (storedId, content) = EncryptedBlob.Decrypt(key, accountId, blobType, blob);
                return storedId == id ? new MemoryStream(content, writable: false) : throw new CryptographicException();
            }
            catch (Exception exception) when (exception is CryptographicException or NewerFormatException)
            {
                throw new InvalidDataException("Dosya bozuk veya bu hesaba ait değil.", exception);
            }
        }
    }

    public bool Delete(Guid id)
    {
        try
        {
            File.Delete(PathOf(id));
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IReadOnlyList<Guid> List() => Directory.Exists(Folder)
        ? [.. Directory.EnumerateFiles(Folder, $"*{_extension}")
            .Select(file => Guid.TryParseExact(Path.GetFileName(file)[..^_extension.Length], "D", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)]
        : [];

    /// <summary>Şifreli dosyanın başka programların okuyabileceği bir yolu yoktur.</summary>
    public string? PublicPathOf(Guid id) => null;

    /// <summary>Anahtar silinmeden önce çağrılır; süren okuma biter, yenisi başlamaz.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
        }
    }

    private string PathOf(Guid id) => Path.Combine(Folder, $"{id:D}{_extension}");

    private void EnsureOpen()
    {
        if (_isClosed)
        {
            throw new IOException("Hesap kilitli.");
        }
    }
}
