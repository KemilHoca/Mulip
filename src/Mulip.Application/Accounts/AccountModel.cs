using System.Text;

namespace Mulip.Application.Accounts;

public enum CredentialKind
{
    Password,
    BackupPassword,
    RecoveryKey,
}

/// <summary>Kullanıcının yazdığı sır. Saklanmaz ve loglanmaz; <c>ToString</c> sırrı göstermez.</summary>
public sealed record Credential(CredentialKind Kind, string Secret)
{
    public override string ToString() => $"Credential({Kind})";
}

public enum AccountError
{
    None,
    NameRequired,
    PasswordTooShort,
    PasswordTooLong,
    PasswordInvalidText,
    WrongCredential,
    RecoveryKeyMistyped,
    FolderMissing,
    FolderNotEmpty,
    AlreadyOpen,
    NotAnAccount,
    DifferentAccount,
    AlreadyRegistered,
    NewerVersion,
    HeaderDamaged,
    DataDamaged,
    StorageFailed,
    NotEnoughSpace,
    Cancelled,
}

public readonly record struct AccountResult<T>(AccountError Error, T? Value)
    where T : class
{
    public bool Succeeded => Error == AccountError.None;

    public static AccountResult<T> Ok(T value) => new(AccountError.None, value);

    public static AccountResult<T> Fail(AccountError error) => new(error, null);
}

/// <summary>Kayıt defterindeki hesap. Yalnız yönlendirme bilgisi taşır; sır içermez.</summary>
public sealed record AccountEntry
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public required string Folder { get; init; }

    public DateTimeOffset? LastOpenedAt { get; init; }
}

public sealed record AccountProfile
{
    public required string Name { get; init; }

    public string Description { get; init; } = "";

    /// <summary>Hesabın şifreli görsel deposundaki fotoğraf.</summary>
    public Guid? PhotoId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

public sealed record TrustedDevice
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Cihazın Ed25519 açık anahtarı. Özel anahtar yalnız o cihazın güvenli deposundadır.</summary>
    public required byte[] PublicKey { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public DateTimeOffset? RevokedAt { get; init; }
}

public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    /// <summary>Belge 03 §2: yalnız uzunluk kuralı vardır; parola kırpılmaz veya dönüştürülmez.</summary>
    public static AccountError Check(string password)
    {
        var length = 0;
        foreach (var rune in password.EnumerateRunes())
        {
            // Eşi olmayan yarım karakter UTF-8'e çevrilemez; farklı parolalar aynı sayılabilirdi.
            if (rune == Rune.ReplacementChar)
            {
                return AccountError.PasswordInvalidText;
            }

            length++;
        }

        return length < MinLength ? AccountError.PasswordTooShort
            : length > MaxLength ? AccountError.PasswordTooLong
            : AccountError.None;
    }
}
