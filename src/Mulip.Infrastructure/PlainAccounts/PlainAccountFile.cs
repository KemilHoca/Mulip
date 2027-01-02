using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Mulip.Application.Accounts;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.PlainAccounts;

/// <summary>
/// Parolanın ve güvenlik sorusu cevabının zarfları. İkisi de mevcut <see cref="KeyEnvelope"/> ile (Argon2id + AES-GCM)
/// rastgele bir sınama değerini mühürler; doğrulama zarfı açabilmektir (Belge 03 §1, Aşama 13). Parola ve cevap düz
/// metin yazılmaz. Zarflar hesaba ve türüne bağlıdır; biri ötekinin yerine konamaz.
/// </summary>
internal sealed record PlainLockDocument(KeyEnvelope Password, string Question, KeyEnvelope Answer)
{
    public static PlainLockDocument? Seal(Guid accountId, PlainLock value)
    {
        if (!value.HasPassword)
        {
            return null;
        }

        using var check = MasterKey.Generate();
        return new PlainLockDocument(
            SealSecret(check, accountId, CredentialKind.Password, value.Password!),
            value.Question!.Trim(),
            SealSecret(check, accountId, CredentialKind.SecurityAnswer, PlainLock.NormalizeAnswer(value.Answer!)));
    }

    /// <summary>Soru ve cevap değişmeden yalnız parola yenilenir.</summary>
    public PlainLockDocument WithPassword(Guid accountId, string password)
    {
        using var check = MasterKey.Generate();
        return this with { Password = SealSecret(check, accountId, CredentialKind.Password, password) };
    }

    /// <summary>"Beni hatırla" bununla eşleşir; her yeni parolada zarf da değiştiği için eski kayıt geçersiz kalır.</summary>
    public byte[] Fingerprint() => SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this, MulipJson.Options));

    public bool Unlocks(Guid accountId, string password) => Opens(Password, accountId, CredentialKind.Password, password);

    public bool Answers(Guid accountId, string answer) =>
        Opens(Answer, accountId, CredentialKind.SecurityAnswer, PlainLock.NormalizeAnswer(answer));

    private static KeyEnvelope SealSecret(MasterKey check, Guid accountId, CredentialKind slot, string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            return KeyEnvelope.Seal(check, accountId, slot, bytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }

    private static bool Opens(KeyEnvelope envelope, Guid accountId, CredentialKind slot, string secret)
    {
        var bytes = Encoding.UTF8.GetBytes(secret);
        try
        {
            using var opened = envelope.TryOpen(accountId, slot, bytes);
            return opened is not null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(bytes);
        }
    }
}

/// <summary>Şifresiz hesabın <c>account.json</c> dosyası. Varlığı, klasörün tamamlanmış bir şifresiz hesap olduğunu gösterir.</summary>
internal sealed record PlainAccountDocument
{
    public const string FileName = "account.json";
    public const string FormatName = "mulip-plain-account";
    public const int CurrentVersion = 1;

    public required string Format { get; init; }

    public required int FormatVersion { get; init; }

    public required Guid AccountId { get; init; }

    public required AccountProfile Profile { get; init; }

    /// <summary>Parolasız hesapta yoktur.</summary>
    public PlainLockDocument? Lock { get; init; }

    public PlainAccountCard Card => new(AccountId, Profile.Name, Lock is not null, Lock?.Question, Profile.PhotoId);

    public static string PathIn(string folder) => Path.Combine(folder, FileName);

    /// <returns>Şifresiz hesap değilse <see cref="AccountError.NotAnAccount"/>.</returns>
    public static async Task<(AccountError Error, PlainAccountDocument? Document)> ReadAsync(string folder)
    {
        byte[] content;
        try
        {
            content = await File.ReadAllBytesAsync(PathIn(folder)).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return (Directory.Exists(folder) ? AccountError.NotAnAccount : AccountError.FolderMissing, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return (AccountError.StorageFailed, null);
        }

        try
        {
            var document = JsonSerializer.Deserialize<PlainAccountDocument>(content, MulipJson.Options);
            return document switch
            {
                null => (AccountError.HeaderDamaged, null),
                { Format: not FormatName } => (AccountError.NotAnAccount, null),
                { FormatVersion: > CurrentVersion } => (AccountError.NewerVersion, null),
                { FormatVersion: < 1 } or { Profile: null } => (AccountError.HeaderDamaged, null),
                _ when document.AccountId == Guid.Empty => (AccountError.HeaderDamaged, null),
                _ => (AccountError.None, document),
            };
        }
        catch (JsonException)
        {
            return (AccountError.HeaderDamaged, null);
        }
    }

    public Task WriteAsync(string folder) =>
        AtomicFileWriter.WriteAsync(PathIn(folder), JsonSerializer.SerializeToUtf8Bytes(this, MulipJson.Options));

    public static PlainAccountDocument Create(Guid id, AccountProfile profile, PlainLockDocument? lockDocument) => new()
    {
        Format = FormatName,
        FormatVersion = CurrentVersion,
        AccountId = id,
        Profile = profile,
        Lock = lockDocument,
    };
}
