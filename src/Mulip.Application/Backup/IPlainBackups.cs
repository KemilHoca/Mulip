using Mulip.Application.Accounts;

namespace Mulip.Application.Backup;

/// <summary>Baştan sona denetlenmiş şifresiz yedek (<c>.mylibrary-open</c>).</summary>
public interface IOpenedPlainBackup : IBackupFile
{
    bool IBackupFile.IsEncrypted => false;
}

/// <param name="AsNewAccount">Yeni kimlikle ayrı hesap; değilse yedeğin hesabı bu bilgisayarda yeniden kurulur.</param>
public sealed record PlainRestore(bool AsNewAccount, string Name, PlainLock Lock)
{
    public override string ToString() => $"PlainRestore({AsNewAccount})";
}

/// <summary>
/// Şifresiz hesabın <c>.mylibrary-open</c> yedekleri (Belge 01 §17, Aşama 13). Parolası yoktur; her dosyanın SHA-256
/// özeti yedektedir. Çağıran, işlem sürerken hesaba başka bir yerden yazılmamasını sağlar. İlerleme 0 ile 1 arasındadır.
/// </summary>
public interface IPlainBackups
{
    public const string Extension = ".mylibrary-open";

    /// <param name="targetPath">Boşsa yalnız boyut tahmin edilir.</param>
    Task<BackupSpace> EstimateAsync(IPlainAccount account, string? targetPath);

    /// <summary>Yedeği yazar, yeniden açıp doğrular ve ancak ondan sonra seçilen adı verir.</summary>
    Task<BackupResult> CreateAsync(
        IPlainAccount account, string path, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Yedeği açar ve bütün dosyalarını özetleriyle denetler. Yedek dosyası değiştirilmez.</summary>
    Task<BackupResult<IOpenedPlainBackup>> OpenAsync(
        string path, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Birleştirmenin sonucunu hesaplar; hesaba yazmaz. Yalnız aynı hesabın yedeği birleştirilir.</summary>
    Task<BackupResult<IPreparedMerge>> PrepareMergeAsync(
        IPlainAccount account, IOpenedPlainBackup backup, CancellationToken cancellationToken = default);

    /// <summary>Hazırlanan birleştirmeyi bölünmez olarak uygular. Hata veya iptalde hesap önceki hâlinde kalır.</summary>
    Task<BackupError> ApplyMergeAsync(
        IPlainAccount account, IPreparedMerge merge, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Yedeği verilen klasöre hesap olarak kurar ve açar. Klasör yoksa oluşturulur; hata olursa yarım klasör silinir.</summary>
    Task<AccountResult<IPlainAccount>> RestoreAsync(
        IOpenedPlainBackup backup, PlainRestore account, string folder, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
