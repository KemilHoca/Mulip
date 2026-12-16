using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Mulip.Infrastructure.Security;

/// <summary>Dosyayı daha yeni bir Mulip sürümü yazmış.</summary>
internal sealed class NewerFormatException() : Exception("Dosya daha yeni bir Mulip sürümüne ait.");

/// <summary>
/// Küçük (JSON) dosyaların şifreli biçimi. Her yazımda yeni 256 bitlik dosya anahtarı (DEK) üretilir,
/// ana anahtarla sarılır ve içerik AES-256-GCM ile şifrelenir.
/// </summary>
/// <remarks>
/// Düzen: imza(8) sürüm(2) anahtar sürümü(4) dosya kimliği(16) | nonce(12) sarılı DEK(48) | nonce(12) içerik etiket(16).
/// İlk 30 bayt, hesap kimliği ve dosya türü doğrulanan bağlama (AAD) girer; dosyalar yer değiştiremez.
/// Müzik ve video için uygun değildir: rastgele erişimli medya biçimi ayrı güvenlik incelemesi ister.
/// </remarks>
internal static class EncryptedBlob
{
    private const ushort FormatVersion = 1;
    private const uint KeyVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int FileIdStart = 14;
    private const int PrefixSize = 30;
    private const int WrappedKeyStart = PrefixSize + NonceSize;
    private const int ContentNonceStart = WrappedKeyStart + MasterKey.Size + TagSize;
    private const int ContentStart = ContentNonceStart + NonceSize;

    private static ReadOnlySpan<byte> Signature => "MULIPENC"u8;

    public static byte[] Encrypt(MasterKey masterKey, Guid accountId, string type, Guid fileId, ReadOnlySpan<byte> content)
    {
        var blob = new byte[ContentStart + content.Length + TagSize];
        Signature.CopyTo(blob);
        BinaryPrimitives.WriteUInt16LittleEndian(blob.AsSpan(8), FormatVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(blob.AsSpan(10), KeyVersion);
        fileId.TryWriteBytes(blob.AsSpan(FileIdStart), bigEndian: true, out _);
        RandomNumberGenerator.Fill(blob.AsSpan(PrefixSize, NonceSize));
        RandomNumberGenerator.Fill(blob.AsSpan(ContentNonceStart, NonceSize));

        Span<byte> fileKey = stackalloc byte[MasterKey.Size];
        RandomNumberGenerator.Fill(fileKey);
        try
        {
            using var keyCipher = new AesGcm(masterKey.Bytes, TagSize);
            keyCipher.Encrypt(
                blob.AsSpan(PrefixSize, NonceSize),
                fileKey,
                blob.AsSpan(WrappedKeyStart, MasterKey.Size),
                blob.AsSpan(WrappedKeyStart + MasterKey.Size, TagSize),
                AssociatedData(blob, accountId, type, "key"));

            using var contentCipher = new AesGcm(fileKey, TagSize);
            contentCipher.Encrypt(
                blob.AsSpan(ContentNonceStart, NonceSize),
                content,
                blob.AsSpan(ContentStart, content.Length),
                blob.AsSpan(ContentStart + content.Length),
                AssociatedData(blob, accountId, type, "content"));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }

        return blob;
    }

    /// <exception cref="CryptographicException">Dosya bozuk, değiştirilmiş veya başka bir dosyaya ait.</exception>
    /// <exception cref="NewerFormatException">Dosya biçimi bu sürümden yeni.</exception>
    public static (Guid FileId, byte[] Content) Decrypt(
        MasterKey masterKey, Guid accountId, string type, ReadOnlySpan<byte> blob)
    {
        if (blob.Length < ContentStart + TagSize || !blob.StartsWith(Signature))
        {
            throw new CryptographicException("Şifreli dosya biçimi tanınmadı.");
        }

        var version = BinaryPrimitives.ReadUInt16LittleEndian(blob[8..]);
        if (version != FormatVersion)
        {
            throw version > FormatVersion ? new NewerFormatException() : new CryptographicException("Geçersiz biçim sürümü.");
        }

        Span<byte> fileKey = stackalloc byte[MasterKey.Size];
        try
        {
            using var keyCipher = new AesGcm(masterKey.Bytes, TagSize);
            keyCipher.Decrypt(
                blob.Slice(PrefixSize, NonceSize),
                blob.Slice(WrappedKeyStart, MasterKey.Size),
                blob.Slice(WrappedKeyStart + MasterKey.Size, TagSize),
                fileKey,
                AssociatedData(blob, accountId, type, "key"));

            var content = new byte[blob.Length - ContentStart - TagSize];
            using var contentCipher = new AesGcm(fileKey, TagSize);
            contentCipher.Decrypt(
                blob.Slice(ContentNonceStart, NonceSize),
                blob.Slice(ContentStart, content.Length),
                blob[^TagSize..],
                content,
                AssociatedData(blob, accountId, type, "content"));

            return (new Guid(blob.Slice(FileIdStart, 16), bigEndian: true), content);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }
    }

    private static byte[] AssociatedData(ReadOnlySpan<byte> blob, Guid accountId, string type, string purpose) =>
        [.. blob[..PrefixSize], .. accountId.ToByteArray(bigEndian: true), .. Encoding.UTF8.GetBytes($"{purpose}|{type}")];
}
