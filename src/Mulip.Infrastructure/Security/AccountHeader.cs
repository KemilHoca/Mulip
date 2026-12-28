using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Mulip.Application.Accounts;

namespace Mulip.Infrastructure.Security;

/// <summary>
/// Hesap klasöründeki şifresiz <c>header</c> dosyası: kimlik, sürüm ve anahtar zarfları. Düz sır içermez.
/// <see cref="Mac"/>, başlığın ana anahtarı bilmeyen biri tarafından değiştirilmediğini gösterir.
/// </summary>
internal sealed record AccountHeader
{
    private const string FormatName = "mulip-account";

    /// <summary>Yalnız belge, görsel ve söz içeren hesap. Mulip 1.0 da açar.</summary>
    private const int BasicVersion = 1;

    /// <summary>Şifreli müzik veya video da içerebilen hesap. Bu dosyaları tanımayan eski sürümler hesabı açmaz.</summary>
    public const int MediaVersion = 2;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
    };

    public required string Format { get; init; }

    public required int FormatVersion { get; init; }

    public required Guid AccountId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required KeyEnvelope Password { get; init; }

    public required KeyEnvelope BackupPassword { get; init; }

    public required KeyEnvelope Recovery { get; init; }

    public byte[]? Mac { get; init; }

    public static AccountHeader Create(
        MasterKey key, Guid accountId, DateTimeOffset now, string password, string backupPassword, byte[] recoveryKey,
        bool supportsMedia = false) =>
        new AccountHeader
        {
            Format = FormatName,
            FormatVersion = supportsMedia ? MediaVersion : BasicVersion,
            AccountId = accountId,
            CreatedAt = now,
            Password = SealPassword(key, accountId, CredentialKind.Password, password),
            BackupPassword = SealPassword(key, accountId, CredentialKind.BackupPassword, backupPassword),
            Recovery = KeyEnvelope.Seal(key, accountId, CredentialKind.RecoveryKey, recoveryKey),
        }.Sign(key);

    /// <summary>Yedekten kurulan aynı hesap: ana anahtar ve yedekleme parolası aynı kalır, diğer iki sır yenilenir.</summary>
    public static AccountHeader Restore(
        MasterKey key, Guid accountId, DateTimeOffset now, string password, KeyEnvelope backupPassword, byte[] recoveryKey,
        bool supportsMedia = false) =>
        new AccountHeader
        {
            Format = FormatName,
            FormatVersion = supportsMedia ? MediaVersion : BasicVersion,
            AccountId = accountId,
            CreatedAt = now,
            Password = SealPassword(key, accountId, CredentialKind.Password, password),
            BackupPassword = backupPassword,
            Recovery = KeyEnvelope.Seal(key, accountId, CredentialKind.RecoveryKey, recoveryKey),
        }.Sign(key);

    [JsonIgnore]
    public bool SupportsMedia => FormatVersion >= MediaVersion;

    /// <summary>Hesabı müzik ve video saklayan biçime geçirir. Anahtarlar ve parolalar değişmez.</summary>
    public AccountHeader WithMedia(MasterKey key) => (this with { FormatVersion = MediaVersion }).Sign(key);

    public AccountHeader WithPassword(MasterKey key, CredentialKind slot, string password)
    {
        var envelope = SealPassword(key, AccountId, slot, password);
        return (slot == CredentialKind.Password ? this with { Password = envelope } : this with { BackupPassword = envelope })
            .Sign(key);
    }

    public AccountHeader WithRecoveryKey(MasterKey key, byte[] recoveryKey) =>
        (this with { Recovery = KeyEnvelope.Seal(key, AccountId, CredentialKind.RecoveryKey, recoveryKey) }).Sign(key);

    /// <returns>Ana anahtar; sır yanlışsa veya başlık değiştirilmişse <c>null</c>.</returns>
    public MasterKey? TryUnlock(Credential credential)
    {
        var secret = credential.Kind == CredentialKind.RecoveryKey
            ? RecoveryKey.TryParse(credential.Secret)
            : Encoding.UTF8.GetBytes(credential.Secret);
        if (secret is null)
        {
            return null;
        }

        try
        {
            var envelope = credential.Kind switch
            {
                CredentialKind.Password => Password,
                CredentialKind.BackupPassword => BackupPassword,
                _ => Recovery,
            };
            var key = envelope.TryOpen(AccountId, credential.Kind, secret);
            if (key is not null && !IsSignedBy(key))
            {
                key.Dispose();
                return null;
            }

            return key;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public bool IsSignedBy(MasterKey key) =>
        Mac is not null && CryptographicOperations.FixedTimeEquals(Mac, ComputeMac(key));

    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this, Options);

    /// <returns>Başlık; dosya tanınmıyorsa <c>null</c>.</returns>
    /// <exception cref="NewerFormatException">Hesabı daha yeni bir sürüm oluşturmuş.</exception>
    public static AccountHeader? TryParse(byte[] content)
    {
        try
        {
            var version = JsonSerializer.Deserialize<VersionInfo>(content, Options);
            if (version is not { Format: FormatName })
            {
                return null;
            }

            if (version.FormatVersion > MediaVersion)
            {
                throw new NewerFormatException();
            }

            var header = JsonSerializer.Deserialize<AccountHeader>(content, Options);
            return header is { FormatVersion: BasicVersion or MediaVersion } && header.AccountId != Guid.Empty ? header : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static KeyEnvelope SealPassword(MasterKey key, Guid accountId, CredentialKind slot, string password)
    {
        var secret = Encoding.UTF8.GetBytes(password);
        try
        {
            return KeyEnvelope.Seal(key, accountId, slot, secret);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    private AccountHeader Sign(MasterKey key) => this with { Mac = ComputeMac(key) };

    private byte[] ComputeMac(MasterKey key)
    {
        Span<byte> macKey = stackalloc byte[32];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, key.Bytes, macKey, default, "mulip/header-mac/v1"u8);
        try
        {
            return HMACSHA256.HashData(macKey, (this with { Mac = null }).Serialize());
        }
        finally
        {
            CryptographicOperations.ZeroMemory(macKey);
        }
    }

    private sealed record VersionInfo(string? Format, int FormatVersion);
}
