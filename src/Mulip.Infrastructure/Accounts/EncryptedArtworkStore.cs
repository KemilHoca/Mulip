using System.Security.Cryptography;
using Mulip.Application.Import;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Hesabın kapak ve fotoğrafları. Hesap kayıtlarıyla aynı şifreli biçimi (<see cref="EncryptedBlob"/>) kullanır; dosya,
/// hesaba ve görselin kimliğine bağlıdır. Çözülmüş görsel yalnız bellektedir, diske yazılmaz.
/// </summary>
internal sealed class EncryptedArtworkStore(string folder, Guid accountId, MasterKey key) : IArtworkStore
{
    public const string DirectoryName = "Artwork";

    private const string Extension = ".jpg.enc";
    private const string BlobType = "artwork";

    private readonly Lock _lock = new();
    private bool _isClosed;

    private string Folder => Path.Combine(folder, DirectoryName);

    public void Save(Guid id, byte[] jpeg)
    {
        lock (_lock)
        {
            EnsureOpen();

            // Disk çıkarılmışsa klasör yeniden oluşturulmaz; görsel yanlış yere yazılmaz.
            if (!Directory.Exists(folder))
            {
                throw new IOException("Hesap klasörü bulunamadı.");
            }

            Directory.CreateDirectory(Folder);
            var blob = EncryptedBlob.Encrypt(key, accountId, BlobType, id, jpeg);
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

    public Stream Open(Guid id)
    {
        var blob = File.ReadAllBytes(PathOf(id));
        lock (_lock)
        {
            EnsureOpen();
            try
            {
                var (storedId, content) = EncryptedBlob.Decrypt(key, accountId, BlobType, blob);
                return storedId == id ? new MemoryStream(content, writable: false) : throw new CryptographicException();
            }
            catch (Exception exception) when (exception is CryptographicException or NewerFormatException)
            {
                throw new InvalidDataException("Görsel bozuk veya bu hesaba ait değil.", exception);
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
        ? [.. Directory.EnumerateFiles(Folder, $"*{Extension}")
            .Select(file => Guid.TryParseExact(Path.GetFileName(file)[..^Extension.Length], "D", out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)]
        : [];

    /// <summary>Şifreli görselin başka programların okuyabileceği bir yolu yoktur.</summary>
    public string? PublicPathOf(Guid id) => null;

    /// <summary>Anahtar silinmeden önce çağrılır; süren okuma biter, yenisi başlamaz.</summary>
    public void Close()
    {
        lock (_lock)
        {
            _isClosed = true;
        }
    }

    private string PathOf(Guid id) => Path.Combine(Folder, $"{id:D}{Extension}");

    private void EnsureOpen()
    {
        if (_isClosed)
        {
            throw new IOException("Hesap kilitli.");
        }
    }
}
