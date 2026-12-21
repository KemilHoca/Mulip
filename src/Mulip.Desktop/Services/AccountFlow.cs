using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Library;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Services;

/// <summary>Hesabı taşıma, ana anahtarını yenileme ve silmenin sırası: sor, hesabı kilitle, işi yap, sonucu bildir.</summary>
public sealed class AccountFlow(
    WorkspaceHost host,
    AccountService accounts,
    BackupService backups,
    DialogService dialogs,
    NotificationService notifications,
    LocalizationService localization,
    IFilePicker files,
    TimeProvider clock)
{
    private const int VisibleFiles = 3;

    /// <summary>Hesap silindi; karşılama ekranı bu mesajla açılır.</summary>
    public event EventHandler<string>? Deleted;

    public async Task MoveAsync()
    {
        if (host.Account is not { } account || await files.PickFolderAsync(localization["Account_MoveChoose"]) is not { } parent)
        {
            return;
        }

        if (AccountService.CheckTarget(account, parent) is var problem and not AccountError.None)
        {
            notifications.ShowError(localization[$"Account_{problem}"]);
            return;
        }

        if (!await dialogs.ShowAsync(new ConfirmDialogViewModel(
            localization["Account_MoveTitle"], localization.Format("Account_MoveText", account.Folder, parent), localization["Account_MoveAction"])))
        {
            return;
        }

        var change = await RunAsync(
            "Account_Moving", OperationKinds.MoveAccount, (session, progress, cancellation) => accounts.MoveAsync(session, parent, progress, cancellation));
        if (change.Error == AccountError.None)
        {
            ShowDone(localization.Format("Account_Moved", change.Session.Folder), change.OldFolder);
        }
        else
        {
            ShowFailure(change.Error, localization["Account_MoveKept"]);
        }
    }

    public async Task RenewKeyAsync()
    {
        // Şifresiz hesabın ana anahtarı yoktur.
        if (host.Account is not IAccountSession account)
        {
            return;
        }

        var dialog = new RenewMasterKeyViewModel(account, accounts, localization, files);
        if (!await dialogs.ShowAsync(dialog))
        {
            return;
        }

        using var pending = dialog.Pending!;
        var change = await RunAsync(
            "Account_Renewing", OperationKinds.RenewMasterKey,
            (session, progress, cancellation) => accounts.RenewKeyAsync((IAccountSession)session, pending, progress, cancellation));
        if (change.Error == AccountError.None)
        {
            ShowDone(localization["Account_Renewed"], change.OldFolder);
        }
        else
        {
            ShowFailure(change.Error, localization["Account_RenewKept"]);
        }
    }

    public async Task DeleteAsync()
    {
        if (host.Account is not { } account)
        {
            return;
        }

        var choice = new DeleteAccountViewModel(account, localization);
        if (!await dialogs.ShowAsync(choice))
        {
            return;
        }

        BackupDialogViewModel? backup = null;
        if (choice.KeepsBackup)
        {
            backup = new BackupDialogViewModel(account, backups, localization, files);
            if (!await dialogs.ShowAsync(backup))
            {
                return;
            }
        }

        var name = account.Profile.Name;
        var run = new AccountDeletionViewModel(accounts, backups, backup?.Path, backup?.Password ?? "", localization);
        if (backup is not null)
        {
            backup.Password = "";
        }

        await host.RunAndReplaceAsync(run, run.ExecuteAsync);
        if (run.IsDeleted)
        {
            var text = localization.Format("Account_Deleted", name);
            Deleted?.Invoke(this, WithDetails(backup is null ? text : $"{text} {localization.Format("Account_DeletedBackup", backup.Path!)}", run.Folder));
        }
        else if (run.Error != AccountError.None)
        {
            ShowFailure(run.Error, localization["Account_DeleteKept"]);
        }
        else if (run.IsBackupGone)
        {
            notifications.ShowError(localization["Account_BackupGone"], isImportant: true);
        }
        else if (run.Backup is { Succeeded: false, Error: not BackupError.Cancelled } failed)
        {
            var leftover = failed.Leftover is { } path ? $" {localization.Format("Backup_Leftover", path)}" : "";
            notifications.ShowError($"{localization[$"Backup_Error{failed.Error}"]} {localization["Account_DeleteKept"]}{leftover}", isImportant: true);
        }
        else
        {
            notifications.ShowInfo(localization[run.Backup is { Succeeded: true } ? "Account_DeleteDeclined" : "Account_DeleteKept"]);
        }
    }

    /// <summary>Vazgeçilen iş hesabı değiştirmez; işlem geçmişine yazılmaz.</summary>
    private async Task<AccountChange> RunAsync(
        string titleKey, string kind, Func<IAccount, IProgress<double>, CancellationToken, Task<AccountChange>> run)
    {
        var operation = new AccountTransferViewModel(localization[titleKey], run, localization);
        await host.RunAndReplaceAsync(operation, async account =>
        {
            var session = await operation.ExecuteAsync(account);
            if (operation.Change is { Error: not AccountError.Cancelled } change)
            {
                await new OperationLog(change.Session.Documents, clock).AddAsync(kind, change.Error == AccountError.None);
            }

            return session;
        });
        return operation.Change!;
    }

    private void ShowDone(string text, FolderRemoval? oldFolder)
    {
        var message = WithDetails(text, oldFolder);
        if (message == text)
        {
            notifications.ShowInfo(text);
        }
        else
        {
            notifications.ShowWarning(message);
        }
    }

    private void ShowFailure(AccountError error, string kept)
    {
        var text = $"{localization[$"Account_{error}"]} {kept}";
        if (error == AccountError.Cancelled)
        {
            notifications.ShowInfo(text);
        }
        else
        {
            notifications.ShowError(text, isImportant: true);
        }
    }

    /// <summary>Yerinde bırakılan veya henüz silinemeyen dosyaları mesaja ekler.</summary>
    private string WithDetails(string text, FolderRemoval? folder)
    {
        if (folder is null)
        {
            return text;
        }

        if (folder.OtherFiles.Count > 0)
        {
            var names = string.Join(", ", folder.OtherFiles.Take(VisibleFiles)) + (folder.OtherFiles.Count > VisibleFiles ? "…" : "");
            text += $" {localization.Format("Account_OtherFiles", folder.OtherFiles.Count, names)}";
        }

        return folder.IsComplete ? text : $"{text} {localization["Account_RemovalPending"]}";
    }
}
