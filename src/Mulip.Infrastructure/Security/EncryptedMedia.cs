using System.Security.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>
/// Gerçek hesapların şifreli müzik dosyası. <b>Bağımsız güvenlik incelemesi bitene kadar uygulamaya bağlanmaz</b>;
/// bkz. <c>docs/security/Sifreli_Muzik_Bicimi.md</c>.
/// </summary>
/// <remarks>
/// Düzen: <see cref="EncryptedBlob"/> içinde dosya anahtarı (150 bayt) | Tink akışı. Dosya anahtarı her dosyada yenidir;
/// iki bölüm de hesabın ve dosyanın UUID'sine bağlıdır.
/// </remarks>
internal static class EncryptedMedia
{
    public const int KeyBlobSize = 150;

    private const string KeyType = "music-key";
    private const string ContentType = "music";

    public static void Encrypt(MasterKey masterKey, Guid accountId, Guid fileId, Stream source, Stream target)
    {
        Span<byte> fileKey = stackalloc byte[MasterKey.Size];
        RandomNumberGenerator.Fill(fileKey);
        try
        {
            target.Write(EncryptedBlob.Encrypt(masterKey, accountId, KeyType, fileId, fileKey));
            AesGcmHkdfStreaming.Encrypt(fileKey, AssociatedData(accountId, fileId), source, target);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }
    }

    /// <summary>Çözülmüş müziği diske yazmadan, ileri sarılabilir akış olarak açar.</summary>
    /// <param name="file">Başından okunur; dönen akışla birlikte kapanır. Hata olursa çağıran kapatır.</param>
    /// <exception cref="CryptographicException">Dosya bozuk, eksik veya başka bir hesaba ya da şarkıya ait.</exception>
    /// <exception cref="NewerFormatException">Dosya biçimi bu sürümden yeni.</exception>
    public static Stream OpenRead(MasterKey masterKey, Guid accountId, Guid fileId, Stream file)
    {
        var blob = new byte[KeyBlobSize];
        if (file.ReadAtLeast(blob, blob.Length, throwOnEndOfStream: false) < blob.Length)
        {
            throw new CryptographicException("Şifreli müzik dosyası eksik.");
        }

        var (storedId, fileKey) = EncryptedBlob.Decrypt(masterKey, accountId, KeyType, blob);
        try
        {
            return storedId == fileId
                ? new AesGcmHkdfStreamingReader(file, fileKey, AssociatedData(accountId, fileId))
                : throw new CryptographicException("Dosya başka bir şarkıya ait.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }
    }

    private static byte[] AssociatedData(Guid accountId, Guid fileId) =>
        [.. accountId.ToByteArray(bigEndian: true), .. fileId.ToByteArray(bigEndian: true), .. System.Text.Encoding.UTF8.GetBytes(ContentType)];
}
