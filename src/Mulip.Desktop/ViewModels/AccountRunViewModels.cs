using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Hesabın klasörünü, anahtarını değiştiren veya hesabı silen işin ekranı.</summary>
public abstract partial class AccountRunViewModel(LocalizationService localization) : LockedOperationViewModel(localization)
{
    private readonly TaskCompletionSource<bool> _answer = new();

    [ObservableProperty]
    public partial string Hint { get; protected set; } = "";

    /// <summary>Silme başlayınca vazgeçilemez; düğme o zaman görünmez.</summary>
    [ObservableProperty]
    public partial bool IsCancellable { get; protected set; } = true;

    /// <summary>Yedek hazır, son onay bekleniyor.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorking))]
    public partial bool IsConfirming { get; protected set; }

    public bool IsWorking => !IsConfirming;

    /// <returns>Bundan sonra açılacak oturum; hesap silindiyse <c>null</c>.</returns>
    public abstract Task<IAccountSession?> ExecuteAsync(IAccountSession account);

    public override Task RunAsync(IAccountSession account) => ExecuteAsync(account);

    protected Task<bool> AskAsync()
    {
        IsConfirming = true;
        return _answer.Task;
    }

    [RelayCommand]
    private void Accept() => _answer.TrySetResult(true);

    [RelayCommand]
    private void Decline() => _answer.TrySetResult(false);
}

/// <summary>Taşıma veya anahtar yenileme.</summary>
public sealed class AccountTransferViewModel(
    string title, Func<IAccountSession, IProgress<double>, CancellationToken, Task<AccountChange>> run, LocalizationService localization)
    : AccountRunViewModel(localization)
{
    public AccountChange? Change { get; private set; }

    public override async Task<IAccountSession?> ExecuteAsync(IAccountSession account)
    {
        (Title, Hint) = (title, Localization["Account_TransferHint"]);
        var (progress, cancellation) = (ReportProgress(), Cancellation);

        // Arka planda sürer; uygulama kapanırken bitmesi arayüz iş parçacığı beklerken de sağlanır.
        Change = await Track(Task.Run(() => run(account, progress, cancellation)));
        return Change.Session;
    }
}

/// <summary>Hesabı siler; istenirse önce yedek alır, denetler ve son kez sorar.</summary>
/// <param name="backupPath">Boşsa yedeksiz silinir; onay önceki kutuda alınmıştır.</param>
public sealed class AccountDeletionViewModel(
    AccountService accounts, IAccountBackups backups, string? backupPath, string backupPassword, LocalizationService localization)
    : AccountRunViewModel(localization)
{
    public BackupResult? Backup { get; private set; }

    public AccountError Error { get; private set; }

    /// <summary>Yedek, son onay beklenirken yerinden kayboldu; hesap silinmedi.</summary>
    public bool IsBackupGone { get; private set; }

    public FolderRemoval? Folder { get; private set; }

    public bool IsDeleted { get; private set; }

    public override async Task<IAccountSession?> ExecuteAsync(IAccountSession account)
    {
        if (backupPath is not null)
        {
            (Title, Hint) = (Localization["Backup_Running"], Localization["Account_DeleteBackupHint"]);
            Backup = await Track(backups.CreateAsync(account, backupPath, backupPassword, ReportProgress(), Cancellation));
            if (!Backup.Succeeded)
            {
                return account;
            }

            Title = Localization["Account_DeleteReady"];
            Hint = Localization.Format("Account_DeleteReadyText", backupPath, AudioText.Size(Backup.Size), account.Profile.Name)
                + (Backup.Skipped > 0 ? $"\n\n{Localization.Format("Backup_Skipped", Backup.Skipped)}" : "");
            var isAccepted = await AskAsync();
            IsConfirming = false;
            if (!isAccepted)
            {
                return account;
            }

            // Soru ekranda dururken USB bellek çıkarılmış olabilir.
            if (new FileInfo(backupPath) is not { Exists: true } file || file.Length != Backup.Size)
            {
                IsBackupGone = true;
                return account;
            }
        }

        (Title, Hint, IsCancellable, Progress) = (Localization["Account_Deleting"], Localization["Account_DeletingHint"], false, 0);
        (Error, Folder) = await Track(Task.Run(() => accounts.DeleteAsync(account)));
        IsDeleted = Error == AccountError.None;
        return IsDeleted ? null : account;
    }
}
