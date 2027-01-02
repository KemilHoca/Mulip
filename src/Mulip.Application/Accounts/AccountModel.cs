using System.Text;

namespace Mulip.Application.Accounts;

public enum CredentialKind
{
    Password,
    BackupPassword,
    RecoveryKey,

    /// <summary>Şifresiz hesabın güvenlik sorusu cevabı; yalnız o hesabın parola kilidinde kullanılır.</summary>
    SecurityAnswer,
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

    /// <summary>Seçilen yer hesabın kendi klasörünün içinde.</summary>
    InsideAccount,

    /// <summary>Hesap zaten seçilen yerde.</summary>
    SameFolder,

    /// <summary>Onarılmamış bozuk dosya var; anahtar yenilenirse o dosya kurtarılamaz olur.</summary>
    NeedsRepair,

    /// <summary>Şifresiz hesaba parola konurken güvenlik sorusu boş.</summary>
    QuestionRequired,

    /// <summary>Şifresiz hesaba parola konurken güvenlik sorusunun cevabı boş.</summary>
    AnswerRequired,

    /// <summary>Güvenlik sorusunun cevabı yanlış.</summary>
    WrongAnswer,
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

    /// <summary>Aşama 13'te eklendi; eski kayıtlarda yoktur ve o hesaplar şifrelidir.</summary>
    public bool IsEncrypted { get; init; } = true;

    /// <summary>"Beni hatırla" kutusunun son seçimi (1.1.2). Yalnız kutunun işaretini belirler; hesabı açan sır güvenli depodadır.</summary>
    public bool RemembersPassword { get; init; }

    /// <summary>Kilitleme uyarısında "Tekrar gösterme" seçildi (1.1.2). Ayarlar'daki "Hesabı kilitlemeden önce sor" kutusunun tersidir.</summary>
    public bool LocksWithoutAsking { get; init; }
}

/// <summary>Artık kullanılmayan ama dosyaları henüz silinmemiş klasör. Silme yarıda kalırsa açılışta tamamlanır.</summary>
/// <param name="IsEncrypted">Aşama 13'te eklendi; eski kayıtlarda yoktur ve o klasörler şifreli hesabındır.</param>
public sealed record FolderToRemove(Guid AccountId, string Folder, bool IsEncrypted = true);

public sealed record AccountList(IReadOnlyList<AccountEntry> Accounts, IReadOnlyList<FolderToRemove> FoldersToRemove);

/// <param name="Path">Hesabın yeni klasörü.</param>
/// <param name="Draft">Kopya tamamlanıp doğrulanana kadar kullanılan klasör.</param>
public sealed record NewFolder(string Path, string Draft);

/// <param name="IsComplete">Mulip'in bütün dosyaları silindi.</param>
/// <param name="OtherFiles">Mulip'in yazmadığı, yerinde bırakılan dosyalar; klasöre göreli.</param>
public sealed record FolderRemoval(bool IsComplete, IReadOnlyList<string> OtherFiles);

/// <summary>Klasörü veya anahtarı değişen hesap.</summary>
/// <param name="Session">Bundan sonra kullanılacak hesap. Hata olduysa eski hesaptır ve açıktır.</param>
public sealed record AccountChange(AccountError Error, IAccount Session, FolderRemoval? OldFolder = null);

public sealed record AccountProfile
{
    public required string Name { get; init; }

    public string Description { get; init; } = "";

    /// <summary>Hesabın görsel deposundaki fotoğraf (şifreli hesapta şifreli).</summary>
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
