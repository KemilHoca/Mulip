using Mulip.Application.Workspaces;
using Mulip.Core.Preferences;

namespace Mulip.Application.Accounts;

public sealed record NewAccount(string Name, string Password, string BackupPassword, string Folder)
{
    public AppPreferences Preferences { get; init; } = AppPreferences.Default;

    public override string ToString() => $"NewAccount({Name})";
}

/// <summary>Anahtarları hazır ama henüz diske yazılmamış hesap. Kullanıcı kurtarma anahtarını saklayınca oluşturulur.</summary>
public interface IPendingAccount : IDisposable
{
    Guid Id { get; }

    /// <summary>Hesabın kurulacağı klasör.</summary>
    string Folder { get; }

    string RecoveryKey { get; }
}

public interface IPendingRecoveryKey
{
    string RecoveryKey { get; }
}

/// <summary>Açık gerçek hesap, şifreli veya şifresiz. Kapatılınca bırakılır; şifreli hesapta anahtar bellekten silinir.</summary>
public interface IAccount : IWorkspace, IAsyncDisposable
{
    bool IWorkspace.Contains(string path) => Path.GetFullPath(path).StartsWith(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(Folder)) + Path.DirectorySeparatorChar,
        OperatingSystem.IsLinux() ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);

    Guid Id { get; }

    string Folder { get; }

    AccountProfile Profile { get; }

    /// <summary>Şifreli hesap mı? Şifresiz hesabın dosyaları diskte düz metindir (Belge 01 §3.1).</summary>
    bool IsEncrypted { get; }

    /// <summary>Hesap klasörü kayboldu (ör. harici disk çıkarıldı). Herhangi bir iş parçacığından gelebilir.</summary>
    event EventHandler? StorageLost;

    /// <summary>Hesap adını ve açıklamasını değiştirir; ad boş olamaz.</summary>
    Task<AccountError> UpdateProfileAsync(string name, string description);

    /// <param name="photoId">Görsel deposuna kaydedilmiş fotoğraf; boşsa fotoğraf kaldırılır. Eski dosya silinir.</param>
    Task<AccountError> SetPhotoAsync(Guid? photoId);

    /// <summary>
    /// Normal kapanışta çağrılır. Şifreli hesap bir sonraki açılış için tek kullanımlık belirteç bırakır; şifresiz hesapta
    /// bir şey yapılmaz.
    /// </summary>
    bool RememberForNextStart();
}

/// <summary>Kilidi açılmış şifreli hesap. Kapatılınca anahtar bellekten silinir.</summary>
public interface IAccountSession : IAccount
{
    IReadOnlyList<TrustedDevice> Devices { get; }

    /// <summary>Bu bilgisayarın hesaptaki kaydı; güvenli depo yoksa <c>null</c>.</summary>
    Guid? CurrentDeviceId { get; }

    /// <summary>Sırrın bu hesabı açıp açmadığı; hesapta bir şey değiştirmez.</summary>
    Task<AccountError> VerifyAsync(Credential credential);

    /// <param name="slot"><see cref="CredentialKind.Password"/> veya <see cref="CredentialKind.BackupPassword"/>.</param>
    Task<AccountError> ChangePasswordAsync(CredentialKind slot, Credential proof, string newPassword);

    /// <summary>Yeni anahtarı üretir ve dener; eski anahtar etkinleştirmeye kadar geçerli kalır.</summary>
    Task<AccountResult<IPendingRecoveryKey>> PrepareRecoveryKeyAsync(Credential proof);

    /// <summary>Hazırlanan yeni kurtarma anahtarını geçerli yapar; bu andan sonra eski kurtarma anahtarı hesabı açamaz.</summary>
    Task<AccountError> ActivateRecoveryKeyAsync(IPendingRecoveryKey pending);

    /// <summary>Güvenilen bir bilgisayarı iptal eder. O bilgisayar bir sonraki açılışta parola ister; kayıt geçmiş için listede kalır.</summary>
    Task<AccountError> RevokeDeviceAsync(Guid deviceId);
}

public interface IAccountVaults
{
    /// <summary>Klasördeki hesabın kimliğini parola istemeden okur.</summary>
    Task<(AccountError Error, Guid Id)> IdentifyAsync(string folder);

    /// <summary>Yeni hesabın anahtarlarını bellekte üretir; kurtarma anahtarı kullanıcıya gösterilene kadar diske bir şey yazılmaz.</summary>
    Task<IPendingAccount> PrepareAsync(NewAccount account);

    /// <param name="progress">Yedekten kurulurken 0 ile 1 arası.</param>
    Task<AccountResult<IAccountSession>> CreateAsync(
        IPendingAccount pending, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Hesabı parola, yedekleme parolası veya kurtarma anahtarıyla açar. Sır yanlışsa hesap açılmaz ve hata döner.</summary>
    Task<AccountResult<IAccountSession>> OpenAsync(Guid id, string folder, Credential credential);

    /// <summary>Oturum belirtecini tüketir; geçerli değilse <c>null</c> döner ve parola gerekir.</summary>
    Task<IAccountSession?> TryResumeAsync(Func<Guid, string?> findFolder);

    /// <summary>Güvenli depo var mı? Yoksa "beni hatırla" sunulmaz.</summary>
    bool CanRemember { get; }

    /// <summary>Hesabı bu bilgisayarda parola sormadan açacak sırrı güvenli depoya yazar (Belge 03 §7, 1.1.2).</summary>
    /// <returns>Yazılamadıysa <c>false</c>; parola sorulmaya devam eder.</returns>
    bool Remember(IAccountSession session);

    /// <summary>Hatırlanan hesabı açar; sır yoksa, hesaba uymuyorsa veya cihazın yetkisi kaldırıldıysa <c>null</c>.</summary>
    Task<IAccountSession?> OpenRememberedAsync(Guid id, string folder);

    /// <summary>Hesaptan kilitlemeden çıkılırken anahtarı, Mulip açık kaldığı sürece yalnız bellekte tutar (Belge 03 §7, 1.1.2).</summary>
    void KeepUnlocked(IAccountSession session);

    /// <summary>Kilidi açık bırakılan hesabı açar; bellekteki anahtar harcanır. Kilitliyse <c>null</c>.</summary>
    Task<IAccountSession?> OpenUnlockedAsync(Guid id, string folder);

    /// <summary>Kilidi açık bırakıldığı, hatırlandığı veya uygulama normal kapatıldığı için hesap şu an parolasız açılır mı?</summary>
    bool OpensWithoutPassword(Guid id);

    /// <summary>Hesabın bellekteki anahtarını, hatırlanan sırrını (şifresiz hesap dahil) ve bekleyen belirtecini siler.</summary>
    /// <returns>Silinemediyse <c>false</c>; hesap parolasız açılabilir kalmış olabilir.</returns>
    bool RequirePassword(Guid id);

    /// <summary>Bekleyen oturum belirtecini geçersiz kılar.</summary>
    void ForgetSession();

    /// <summary>Silinen hesabın bu bilgisayardaki cihaz anahtarını ve hatırlanan sırrını siler.</summary>
    void ForgetDevice(Guid accountId);

    /// <summary>Hesabın doğrulanmış kopyasını yeni klasöre yazar ve açar. Verilen oturum ve klasörü değişmez.</summary>
    Task<AccountResult<IAccountSession>> CopyAsync(
        IAccountSession account, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>İki parolayı sınar, yeni ana anahtarı ve kurtarma anahtarını üretir. Diske yazmaz.</summary>
    Task<AccountResult<IPendingAccount>> PrepareRenewalAsync(IAccountSession account, string password, string backupPassword);

    /// <summary><see cref="CopyAsync"/> gibidir; kopya yeni ana anahtarla şifrelenir.</summary>
    Task<AccountResult<IAccountSession>> RenewAsync(
        IAccountSession account, IPendingAccount renewed, NewFolder folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Klasördeki yalnız Mulip'e ait dosyaları siler. Klasör başka bir hesabınsa dokunmaz.</summary>
    Task<FolderRemoval> RemoveFolderAsync(Guid accountId, string folder);
}

public interface IAccountRegistry
{
    /// <summary>Kayıt defteri bozuksa kopyası saklanır ve varsayılan klasördeki hesaplardan yeniden kurulur.</summary>
    Task<AccountList> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="IOException">Kayıt defteri yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(AccountList list, CancellationToken cancellationToken = default);

    /// <summary>Yeni hesap için klasör; <paramref name="parentFolder"/> boşsa uygulamanın veri klasöründe.</summary>
    string FolderForNewAccount(string? parentFolder);
}
