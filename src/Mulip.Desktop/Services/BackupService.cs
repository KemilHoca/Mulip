using Mulip.Application.Accounts;
using Mulip.Application.Backup;

namespace Mulip.Desktop.Services;

/// <summary>
/// Ekranların tek yedek kapısı: hesabın veya dosyanın türüne göre şifreli (<c>.mylibrary</c>) ya da şifresiz
/// (<c>.mylibrary-open</c>) yedeğe yönlendirir. İki tür birbirine karıştırılmaz (Belge 01 §3.1, Aşama 13).
/// </summary>
public sealed class BackupService(IAccountBackups encrypted, IPlainBackups plain)
{
    public const string EncryptedExtension = "mylibrary";

    public const string PlainExtension = "mylibrary-open";

    public static bool IsPlainFile(string path) => path.EndsWith(IPlainBackups.Extension, StringComparison.OrdinalIgnoreCase);

    /// <summary>Yedeğin uzantısı; nokta olmadan.</summary>
    public static string ExtensionOf(IAccount account) => account.IsEncrypted ? EncryptedExtension : PlainExtension;

    public IAccountBackups Encrypted => encrypted;

    public IPlainBackups Plain => plain;

    public Task<BackupSpace> EstimateAsync(IAccount account, string? targetPath) => account switch
    {
        IPlainAccount open => plain.EstimateAsync(open, targetPath),
        _ => encrypted.EstimateAsync((IAccountSession)account, targetPath),
    };

    /// <param name="password">Yalnız şifreli hesapta; şifresiz yedeğin parolası yoktur.</param>
    public Task<BackupResult> CreateAsync(IAccount account, string path, string password, IProgress<double>? progress, CancellationToken cancellationToken) =>
        account switch
        {
            IPlainAccount open => plain.CreateAsync(open, path, progress, cancellationToken),
            _ => encrypted.CreateAsync((IAccountSession)account, path, password, progress, cancellationToken),
        };

    /// <param name="password">Şifresiz yedekte kullanılmaz.</param>
    public async Task<BackupResult<IBackupFile>> OpenAsync(string path, string password, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        if (IsPlainFile(path))
        {
            var opened = await plain.OpenAsync(path, progress, cancellationToken);
            return opened.Value is { } file ? BackupResult<IBackupFile>.Ok(file) : BackupResult<IBackupFile>.Fail(opened.Error);
        }

        var result = await encrypted.OpenAsync(path, password, progress, cancellationToken);
        return result.Value is { } backup ? BackupResult<IBackupFile>.Ok(backup) : BackupResult<IBackupFile>.Fail(result.Error);
    }

    public Task<BackupResult<IPreparedMerge>> PrepareMergeAsync(IAccount account, IBackupFile backup, CancellationToken cancellationToken) =>
        (account, backup) switch
        {
            (IPlainAccount open, IOpenedPlainBackup file) => plain.PrepareMergeAsync(open, file, cancellationToken),
            (IAccountSession session, IOpenedBackup file) => encrypted.PrepareMergeAsync(session, file, cancellationToken),
            _ => Task.FromResult(BackupResult<IPreparedMerge>.Fail(BackupError.DifferentKind)),
        };

    public Task<BackupError> ApplyMergeAsync(IAccount account, IPreparedMerge merge, IProgress<double>? progress, CancellationToken cancellationToken) =>
        account switch
        {
            IPlainAccount open => plain.ApplyMergeAsync(open, merge, progress, cancellationToken),
            _ => encrypted.ApplyMergeAsync((IAccountSession)account, merge, progress, cancellationToken),
        };
}
