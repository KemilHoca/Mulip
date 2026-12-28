using System.Security.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>Şifreli medyanın türü. Dosya türüne de bağlıdır; bir Canvas, adı değiştirilerek videonun yerine geçemez.</summary>
internal enum EncryptedMediaKind
{
    Music,
    Video,
    Canvas,

    /// <summary>Dönüştürme sürerken yazılan geçici dosya; anahtarı yalnız bellektedir.</summary>
    Work,
}

/// <summary>
/// Şifreli hesabın müzik, video ve Canvas dosyası. Bağımsız bir güvenlik incelemesinden geçmemiştir;
/// bkz. <c>docs/security/Sifreli_Muzik_Bicimi.md</c>.
/// </summary>
/// <remarks>
/// Düzen: <see cref="EncryptedBlob"/> içinde dosya anahtarı (150 bayt) | Tink akışı. Dosya anahtarı her dosyada yenidir;
/// iki bölüm de hesabın ve dosyanın UUID'sine ve dosyanın türüne bağlıdır.
/// </remarks>
internal static class EncryptedMedia
{
    public const int KeyBlobSize = 150;

    public static void Encrypt(MasterKey masterKey, Guid accountId, Guid fileId, Stream source, Stream target, EncryptedMediaKind kind = EncryptedMediaKind.Music)
    {
        Span<byte> fileKey = stackalloc byte[MasterKey.Size];
        RandomNumberGenerator.Fill(fileKey);
        try
        {
            target.Write(EncryptedBlob.Encrypt(masterKey, accountId, KeyTypeOf(kind), fileId, fileKey));
            AesGcmHkdfStreaming.Encrypt(fileKey, AssociatedData(accountId, fileId, kind), source, target);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }
    }

    /// <summary>Çözülmüş içeriği diske yazmadan, ileri sarılabilir akış olarak açar.</summary>
    /// <param name="file">Başından okunur; dönen akışla birlikte kapanır. Hata olursa çağıran kapatır.</param>
    /// <exception cref="CryptographicException">Dosya bozuk, eksik veya başka bir hesaba, dosyaya ya da türe ait.</exception>
    /// <exception cref="NewerFormatException">Dosya biçimi bu sürümden yeni.</exception>
    public static Stream OpenRead(MasterKey masterKey, Guid accountId, Guid fileId, Stream file, EncryptedMediaKind kind = EncryptedMediaKind.Music)
    {
        var blob = new byte[KeyBlobSize];
        if (file.ReadAtLeast(blob, blob.Length, throwOnEndOfStream: false) < blob.Length)
        {
            throw new CryptographicException("Şifreli medya dosyası eksik.");
        }

        var (storedId, fileKey) = EncryptedBlob.Decrypt(masterKey, accountId, KeyTypeOf(kind), blob);
        try
        {
            return storedId == fileId
                ? new AesGcmHkdfStreamingReader(file, fileKey, AssociatedData(accountId, fileId, kind))
                : throw new CryptographicException("Dosyanın kimliği farklı.");
        }
        finally
        {
            CryptographicOperations.ZeroMemory(fileKey);
        }
    }

    private static byte[] AssociatedData(Guid accountId, Guid fileId, EncryptedMediaKind kind) =>
        [.. accountId.ToByteArray(bigEndian: true), .. fileId.ToByteArray(bigEndian: true), .. System.Text.Encoding.UTF8.GetBytes(ContentTypeOf(kind))];

    private static string KeyTypeOf(EncryptedMediaKind kind) => $"{ContentTypeOf(kind)}-key";

    /// <summary>Diskteki biçimin parçasıdır; değiştirilirse eski dosyalar açılmaz.</summary>
    private static string ContentTypeOf(EncryptedMediaKind kind) => kind switch
    {
        EncryptedMediaKind.Music => "music",
        EncryptedMediaKind.Video => "video",
        EncryptedMediaKind.Canvas => "canvas",
        EncryptedMediaKind.Work => "work",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}
