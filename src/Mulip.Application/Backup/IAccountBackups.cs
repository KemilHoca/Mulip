using Mulip.Application.Accounts;

namespace Mulip.Application.Backup;

public enum BackupError
{
    None,
    Cancelled,
    WrongPassword,

    /// <summary>Seçilen dosya bir Mulip yedeği değil.</summary>
    NotABackup,

    /// <summary>Yedek eksik, bozuk veya değiştirilmiş.</summary>
    Damaged,
    NewerVersion,

    /// <summary>Yedek başka bir hesaba ait; hesaplar birbirine karıştırılmaz.</summary>
    DifferentAccount,

    /// <summary>Hesabın kendi kayıtları okunamıyor.</summary>
    AccountDamaged,
    NotEnoughSpace,

    /// <summary>Hedef sürücü (FAT32) 4 GB'tan büyük dosya saklayamaz.</summary>
    FileTooLarge,

    /// <summary>Yedek, yedeklenen hesabın klasörüne yazılamaz.</summary>
    InsideAccount,
    StorageFailed,

    /// <summary>Şifreli hesap ile şifresiz hesabın yedeği birbirine karıştırılmaz (Belge 01 §3.1, Aşama 13).</summary>
    DifferentKind,
}

/// <param name="Size">Oluşan veya tahmin edilen boyut (bayt).</param>
/// <param name="Skipped">Hesapta zaten eksik veya bozuk olduğu için yedeğe girmeyen dosyalar.</param>
/// <param name="Leftover">Silinemeyen yarım dosya; geçerli bir yedek değildir.</param>
public sealed record BackupResult(BackupError Error, long Size = 0, int Skipped = 0, string? Leftover = null)
{
    public bool Succeeded => Error == BackupError.None;
}

/// <param name="Available">Boş alan; ölçülemediyse <c>null</c>.</param>
public sealed record BackupSpace(long Needed, long? Available)
{
    public bool IsEnough => Available is null || Available >= Needed;
}

/// <summary>Açılmış ve baştan sona denetlenmiş yedek; şifreli veya şifresiz.</summary>
public interface IBackupFile : IDisposable
{
    Guid AccountId { get; }

    string AccountName { get; }

    DateTimeOffset CreatedAt { get; }

    long Size { get; }

    /// <summary>Şifreli hesabın yedeği mi?</summary>
    bool IsEncrypted { get; }
}

/// <summary>Parolası doğrulanmış ve baştan sona denetlenmiş şifreli yedek. Kapatılınca anahtar bellekten silinir.</summary>
public interface IOpenedBackup : IBackupFile
{
    bool IBackupFile.IsEncrypted => true;
}

/// <summary>Hazır ama uygulanmamış birleştirme.</summary>
public interface IPreparedMerge
{
    MergeReport Report { get; }

    /// <summary>Uygulanınca hesap yeni biçime geçer ve eski Mulip sürümleri onu açamaz.</summary>
    bool ChangesAccountFormat => false;
}

/// <param name="AsNewAccount">Yeni kimlik ve anahtarlarla ayrı hesap; değilse yedeğin hesabı bu bilgisayarda yeniden kurulur.</param>
/// <param name="BackupPassword">Yalnız yeni hesapta; aynı hesapta yedeğin parolası geçerli kalır.</param>
public sealed record RestoredAccount(bool AsNewAccount, string Name, string Password, string BackupPassword)
{
    public override string ToString() => $"RestoredAccount({AsNewAccount})";
}

public readonly record struct BackupResult<T>(BackupError Error, T? Value)
    where T : class
{
    public static BackupResult<T> Ok(T value) => new(BackupError.None, value);

    public static BackupResult<T> Fail(BackupError error) => new(error, null);
}

/// <summary>
/// <c>.mylibrary</c> yedekleri (Belge 03 §13–14). Çağıran, işlem sürerken hesaba başka bir yerden yazılmamasını sağlar.
/// İlerleme 0 ile 1 arasındadır.
/// </summary>
public interface IAccountBackups
{
    /// <param name="targetPath">Boşsa yalnız boyut tahmin edilir.</param>
    Task<BackupSpace> EstimateAsync(IAccountSession account, string? targetPath);

    /// <summary>Yedeği yazar, yeniden açıp doğrular ve ancak ondan sonra seçilen adı verir.</summary>
    Task<BackupResult> CreateAsync(
        IAccountSession account, string path, string backupPassword, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Yedeği açar ve bütün dosyalarını denetler. Yedek dosyası değiştirilmez.</summary>
    Task<BackupResult<IOpenedBackup>> OpenAsync(
        string path, string backupPassword, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Birleştirmenin sonucunu hesaplar; hesaba yazmaz.</summary>
    Task<BackupResult<IPreparedMerge>> PrepareMergeAsync(
        IAccountSession account, IOpenedBackup backup, CancellationToken cancellationToken = default);

    /// <summary>Hazırlanan birleştirmeyi bölünmez olarak uygular. Hata veya iptalde hesap önceki hâlinde kalır.</summary>
    Task<BackupError> ApplyMergeAsync(
        IAccountSession account, IPreparedMerge merge, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Yedekten kurulacak hesabın anahtarlarını hazırlar; diske yazmaz. Hesap <see cref="AccountService.CreateAsync"/> ile oluşur.</summary>
    Task<IPendingAccount> PrepareRestoreAsync(IOpenedBackup backup, RestoredAccount account, string folder);
}
