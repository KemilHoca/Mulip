using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Accounts;
using NSec.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>Argon2id ayarları. Zarfla birlikte saklanır; ileride yükseltilebilir.</summary>
internal sealed record KdfSettings(int MemoryKiB, int Passes, int Parallelism)
{
    /// <summary>Belge 03 §4 başlangıç değerleri: 64 MiB, 3 tur. NSec yalnız p=1 destekler.</summary>
    public static KdfSettings Default { get; } = new(64 * 1024, 3, 1);

    /// <summary>Değiştirilmiş bir başlık uygulamayı aşırı bellek veya işlemciyle kilitleyememelidir.</summary>
    public bool IsAcceptable() =>
        MemoryKiB is >= 8 * 1024 and <= 1024 * 1024 && Passes is >= 1 and <= 20 && Parallelism == 1;
}

/// <summary>
/// Ana anahtarın bir sırla (parola, yedekleme parolası veya kurtarma anahtarı) kilitlenmiş kopyası.
/// Parola değişince yalnız zarf yenilenir; dosyalar yeniden şifrelenmez.
/// </summary>
internal sealed record KeyEnvelope
{
    private const string Argon2Id = "argon2id";
    private const string HkdfSha256 = "hkdf-sha256";
    private const string AesGcm256 = "aes-256-gcm";
    private const int SaltSize = 16;
    private const int NonceSize = 12;
    private const int TagSize = 16;

    public required int Version { get; init; }

    public required string Kdf { get; init; }

    /// <summary>Yalnız parola zarflarında bulunur.</summary>
    public KdfSettings? KdfSettings { get; init; }

    public required string Cipher { get; init; }

    public required byte[] Salt { get; init; }

    public required byte[] Nonce { get; init; }

    /// <summary>Şifreli ana anahtar ve 128 bitlik doğrulama etiketi.</summary>
    public required byte[] WrappedKey { get; init; }

    public static KeyEnvelope Seal(MasterKey masterKey, Guid accountId, CredentialKind slot, ReadOnlySpan<byte> secret)
    {
        var isRecovery = slot == CredentialKind.RecoveryKey;
        var envelope = new KeyEnvelope
        {
            Version = 1,
            Kdf = isRecovery ? HkdfSha256 : Argon2Id,
            KdfSettings = isRecovery ? null : KdfSettings.Default,
            Cipher = AesGcm256,
            Salt = RandomNumberGenerator.GetBytes(SaltSize),
            Nonce = RandomNumberGenerator.GetBytes(NonceSize),
            WrappedKey = new byte[MasterKey.Size + TagSize],
        };

        var keyEncryptionKey = envelope.DeriveKey(secret);
        try
        {
            using var aes = new AesGcm(keyEncryptionKey, TagSize);
            aes.Encrypt(
                envelope.Nonce,
                masterKey.Bytes,
                envelope.WrappedKey.AsSpan(0, MasterKey.Size),
                envelope.WrappedKey.AsSpan(MasterKey.Size),
                envelope.AssociatedData(accountId, slot));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyEncryptionKey);
        }

        return envelope;
    }

    /// <returns>Ana anahtar; sır yanlışsa veya zarf değiştirilmişse <c>null</c>.</returns>
    public MasterKey? TryOpen(Guid accountId, CredentialKind slot, ReadOnlySpan<byte> secret)
    {
        if (!IsSupported(slot))
        {
            return null;
        }

        var keyEncryptionKey = DeriveKey(secret);
        Span<byte> opened = stackalloc byte[MasterKey.Size];
        try
        {
            using var aes = new AesGcm(keyEncryptionKey, TagSize);
            aes.Decrypt(
                Nonce,
                WrappedKey.AsSpan(0, MasterKey.Size),
                WrappedKey.AsSpan(MasterKey.Size),
                opened,
                AssociatedData(accountId, slot));
            return MasterKey.From(opened);
        }
        catch (AuthenticationTagMismatchException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(keyEncryptionKey);
            CryptographicOperations.ZeroMemory(opened);
        }
    }

    private bool IsSupported(CredentialKind slot) =>
        Version == 1
        && Cipher == AesGcm256
        && (slot == CredentialKind.RecoveryKey
            ? Kdf == HkdfSha256 && KdfSettings is null
            : Kdf == Argon2Id && KdfSettings is not null && KdfSettings.IsAcceptable())
        && Salt.Length == SaltSize
        && Nonce.Length == NonceSize
        && WrappedKey.Length == MasterKey.Size + TagSize;

    private byte[] DeriveKey(ReadOnlySpan<byte> secret)
    {
        // Kurtarma anahtarı zaten 256 bit rastgeledir; yavaş parola türetmesi gerekmez.
        if (KdfSettings is null)
        {
            var key = new byte[MasterKey.Size];
            HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, key, Salt, "mulip/recovery-kek/v1"u8);
            return key;
        }

        var argon2 = PasswordBasedKeyDerivationAlgorithm.Argon2id(new Argon2Parameters
        {
            MemorySize = KdfSettings.MemoryKiB,
            NumberOfPasses = KdfSettings.Passes,
            DegreeOfParallelism = KdfSettings.Parallelism,
        });
        return argon2.DeriveBytes(secret, Salt, MasterKey.Size);
    }

    /// <summary>Zarfı hesabına ve türüne bağlar: başka hesabın veya başka türün zarfı yerine konamaz.</summary>
    private byte[] AssociatedData(Guid accountId, CredentialKind slot) => Encoding.UTF8.GetBytes(
        $"mulip/envelope/v{Version}|{accountId:D}|{slot}|{Kdf}|{KdfSettings?.MemoryKiB}|{KdfSettings?.Passes}|{KdfSettings?.Parallelism}|{Cipher}");
}
