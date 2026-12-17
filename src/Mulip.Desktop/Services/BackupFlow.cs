using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>
/// Yedekleme ve birleştirmenin ortak sırası: hesabı kilitle, işi yap, hesabı aç, sonucu bildir. Hesap kilitliyken
/// işlem geçmişine de buradan yazılır.
/// </summary>
public sealed class BackupFlow(
    WorkspaceHost host,
    IAccountBackups backups,
    DialogService dialogs,
    NotificationService notifications,
    LocalizationService localization,
    IFilePicker files,
    TimeProvider clock)
{
    /// <summary>Açık hesaptayken seçilen yedek ayrı hesap olarak kurulacak; karşılama ekranı buradan devam eder.</summary>
    public event EventHandler<IOpenedBackup>? SeparateAccountRequested;

    public async Task BackUpAsync()
    {
        if (host.Account is not { } account)
        {
            return;
        }

        var dialog = new BackupDialogViewModel(account, backups, localization, files);
        if (!await dialogs.ShowAsync(dialog))
        {
            return;
        }

        var run = new BackupRunViewModel(backups, dialog.Path!, dialog.Password ?? "", localization);
        dialog.Password = "";
        await host.RunLockedAsync(run, async session =>
        {
            await run.RunAsync(session);
            await LogAsync(session, OperationKinds.Backup, run.Result.Error, count: 0);
        });

        var result = run.Result;
        if (!result.Succeeded)
        {
            Report(result.Error, "Backup_Cancelled", result.Leftover);
            return;
        }

        var text = localization.Format("Backup_Done", Path.GetFileName(dialog.Path!), AudioText.Size(result.Size));
        if (result.Skipped > 0)
        {
            notifications.ShowError($"{text} {localization.Format("Backup_Skipped", result.Skipped)}", isImportant: true);
        }
        else
        {
            notifications.ShowInfo(text);
        }
    }

    /// <summary>Açık hesapta: birleştir veya ayrı hesap kur.</summary>
    public async Task RestoreAsync()
    {
        if (host.Account is not { } account)
        {
            return;
        }

        var dialog = new RestoreDialogViewModel(account, backups, localization, files);
        if (!await dialogs.ShowAsync(dialog))
        {
            return;
        }

        var backup = dialog.Source.Take();
        if (dialog.IsMerge)
        {
            await MergeAsync(backup);
        }
        else
        {
            await host.CloseAsync();
            SeparateAccountRequested?.Invoke(this, backup);
        }
    }

    /// <summary>Yedeği hesapla birleştirir ve kapatır.</summary>
    /// <param name="session">Karşılama ekranında kilidi açılan, ekranı henüz kurulmamış hesap; boşsa açık hesap.</param>
    public async Task MergeAsync(IOpenedBackup backup, IAccountSession? session = null)
    {
        var run = new MergeRunViewModel(backups, backup, localization, files);
        await host.RunLockedAsync(run, async account =>
        {
            await run.RunAsync(account);
            await LogAsync(account, OperationKinds.Merge, run.Error, run.ChangeCount);
        }, session);
        if (!run.IsApplied)
        {
            Report(run.Error, "Merge_Cancelled", null);
        }
    }

    /// <summary>Vazgeçilen iş hesabı değiştirmez; işlem sayılmaz.</summary>
    private async Task LogAsync(IAccountSession account, string kind, BackupError error, int count)
    {
        if (error != BackupError.Cancelled)
        {
            await new OperationLog(account.Documents, clock).AddAsync(kind, error == BackupError.None, count);
        }
    }

    private void Report(BackupError error, string cancelled, string? leftover)
    {
        var text = localization[error == BackupError.Cancelled ? cancelled : $"Backup_Error{error}"];
        if (leftover is not null)
        {
            notifications.ShowWarning($"{text} {localization.Format("Backup_Leftover", leftover)}");
        }
        else if (error == BackupError.Cancelled)
        {
            notifications.ShowInfo(text);
        }
        else
        {
            notifications.ShowError(text, isImportant: true);
        }
    }
}
