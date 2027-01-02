using System.Globalization;
using System.Text;
using Mulip.Application.Import;
using Mulip.Core.Preferences;

namespace Mulip.Application.Accounts;

/// <summary>Şifresiz hesabın parolası ve güvenlik sorusu. Parola dosyaları korumaz; yalnız uygulamanın kapısıdır.</summary>
/// <param name="Password">Boşsa hesap parolasızdır ve soru da yoktur.</param>
public sealed record PlainLock(string? Password, string? Question, string? Answer)
{
    public static PlainLock None { get; } = new(null, null, null);

    public bool HasPassword => !string.IsNullOrEmpty(Password);

    public override string ToString() => $"PlainLock({HasPassword})";

    /// <summary>
    /// Cevap sınanmadan önce: Unicode biçimi birleştirilir, baştaki/sondaki boşluk atılır, aradaki boşluklar teke iner ve
    /// Türkçe kurala göre küçük harfe çevrilir. Böylece "  Ankara " ile "ankara", "İzmir" ile "izmir" aynı sayılır.
    /// </summary>
    public static string NormalizeAnswer(string answer) =>
        string.Join(' ', answer.Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            .ToLower(CultureInfo.GetCultureInfo("tr-TR"));

    /// <summary>Parola varsa kural, soru ve cevap sınanır; parolasız kilit her zaman geçerlidir.</summary>
    public AccountError Check() =>
        !HasPassword ? AccountError.None
        : PasswordPolicy.Check(Password!) is var error and not AccountError.None ? error
        : string.IsNullOrWhiteSpace(Question) ? AccountError.QuestionRequired
        : string.IsNullOrWhiteSpace(Answer) ? AccountError.AnswerRequired
        : AccountError.None;
}

public sealed record NewPlainAccount(string Name, PlainLock Lock)
{
    public AppPreferences Preferences { get; init; } = AppPreferences.Default;

    public override string ToString() => $"NewPlainAccount({Name})";
}

/// <summary>Şifresiz hesabın, açılmadan okunabilen tanıtımı. Sır içermez.</summary>
public sealed record PlainAccountCard(Guid Id, string Name, bool HasPassword, string? Question, Guid? PhotoId = null);

/// <summary>Açık şifresiz hesap (Belge 01 §3.1, Aşama 13).</summary>
public interface IPlainAccount : IAccount
{
    bool HasPassword { get; }

    string? SecurityQuestion { get; }

    /// <summary>Parola koyar veya değiştirir; parola varken önce eskisi sınanır.</summary>
    /// <param name="current">Hesap parolasızsa boş.</param>
    /// <param name="newLock">Yeni parola, soru ve cevap.</param>
    Task<AccountError> SetPasswordAsync(string? current, PlainLock newLock);

    /// <summary>Parolayı ve güvenlik sorusunu kaldırır.</summary>
    Task<AccountError> RemovePasswordAsync(string current);

    /// <summary>Parolayı doğrular; hesapta bir şey değiştirmez. Parolasız hesapta her zaman başarılıdır.</summary>
    Task<AccountError> VerifyAsync(string? password);
}

public interface IPlainAccounts
{
    /// <summary>Klasördeki şifresiz hesabı açmadan tanır; şifresiz hesap değilse <see cref="AccountError.NotAnAccount"/>.</summary>
    Task<(AccountError Error, PlainAccountCard? Card)> ReadCardAsync(string folder);

    /// <summary>Parolalı hesabın bu bilgisayarda parola sormadan açılacağını güvenli depoya yazar; parola değişince geçersizdir.</summary>
    bool Remember(IPlainAccount account);

    /// <summary>Hesaptan kilitlemeden çıkıldı: Mulip açık kaldığı sürece parola sorulmaz. Parola değişince geçersizdir.</summary>
    void KeepUnlocked(IPlainAccount account);

    /// <summary><see cref="KeepUnlocked"/> kaydını siler.</summary>
    void ForgetUnlocked(Guid id);

    /// <summary>Parolalı hesap hatırlandığı veya kilidi açık bırakıldığı için şu an parolasız açılır mı?</summary>
    Task<bool> OpensWithoutPasswordAsync(Guid id, string folder);

    /// <summary>Hatırlanan veya kilidi açık bırakılan hesabı açar; ikisi de değilse <see cref="AccountError.WrongCredential"/>.</summary>
    Task<AccountResult<IPlainAccount>> OpenRememberedAsync(Guid id, string folder);

    /// <summary>Hesap açılmadan profil fotoğrafını okumak için görsel klasörü.</summary>
    IFileStore ArtworkOf(string folder);

    /// <summary>Boş klasörde yeni şifresiz hesap kurar ve açar.</summary>
    Task<AccountResult<IPlainAccount>> CreateAsync(NewPlainAccount account, string folder);

    /// <param name="password">Parolasız hesapta boş.</param>
    Task<AccountResult<IPlainAccount>> OpenAsync(Guid id, string folder, string? password);

    /// <summary>Güvenlik sorusunun cevabıyla yeni parola koyar; <paramref name="newPassword"/> boşsa parola kaldırılır.</summary>
    Task<AccountError> ResetPasswordAsync(Guid id, string folder, string answer, string? newPassword);

    /// <summary>Hesabın doğrulanmış kopyasını yeni klasöre yazar ve açar. Verilen hesap ve klasörü değişmez.</summary>
    Task<AccountResult<IPlainAccount>> CopyAsync(
        IPlainAccount account, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Klasördeki yalnız Mulip'e ait dosyaları siler. Klasör başka bir hesabınsa dokunmaz.</summary>
    Task<FolderRemoval> RemoveFolderAsync(Guid accountId, string folder);
}
