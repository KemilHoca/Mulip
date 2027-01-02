using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Mulip.Application.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

/// <summary>Hesabı taşıma, ana anahtarını yenileme ve silme ekranları; gerçek düğmeler ve gerçek dosyalarla.</summary>
public sealed class AccountManagementUiTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string Backup = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private string BackupPath => Path.Combine(_root, "Ada.mylibrary");

    private string Accounts => Path.Combine(_root, "MulipData", "Accounts");

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Account_folder_is_moved_from_settings()
    {
        using var shell = await CreateAccountAsync();
        var old = shell.Host.Account!.Folder;
        var disk = Directory.CreateDirectory(Path.Combine(_root, "Harici Disk")).FullName;
        Assert.Equal(old, shell.Find<SelectableTextBlock>("AccountFolder").Text);
        shell.Find<Button>("DeleteAccount").BringIntoView();
        shell.Settle();
        shell.Capture("hesap-klasoru");

        shell.Files.Folder = Accounts;
        shell.Click("MoveAccount");
        Assert.Contains("Hesap zaten seçtiğiniz yerde.", shell.VisibleTexts());

        shell.Files.Folder = disk;
        shell.Click("MoveAccount");
        Assert.Contains(shell.VisibleTexts(), text => text.Contains(old) && text.Contains(disk));
        shell.Capture("hesap-tasi");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.StartsWith("Hesap taşındı.", StringComparison.Ordinal)));
        await shell.WaitForLibraryAsync();

        Assert.Equal(disk, Path.GetDirectoryName(shell.Host.Account!.Folder));
        Assert.False(Directory.Exists(old));
        Assert.Equal("Şarkı", Assert.Single(shell.Service.Current.Songs).Title);
        Assert.Equal("Hesap klasörünü taşıma", shell.ViewModel.Settings.Operations.Rows[0].Title);
        Assert.True((await shell.Service.AddSongAsync(new SongDraft("Yeni yerde", "", "3:00"))).Succeeded);

        // Taşınan hesap kilitlenip yeni yerinden parolayla açılır.
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        await shell.LockOnlyAccountAsync();
        await shell.OpenOnlyAccountAsync();
        Assert.IsType<UnlockViewModel>(shell.Welcome.Step);
        shell.Find<TextBox>("SecretBox").Text = Password;
        shell.Click("UnlockAccount");
        await shell.WaitForLibraryAsync();
        Assert.Equal(2, shell.Service.Current.Songs.Count);
    }

    [AvaloniaFact]
    public async Task Master_key_is_renewed_after_both_passwords_and_the_new_recovery_key()
    {
        using var shell = await CreateAccountAsync();
        var old = shell.Host.Account!.Folder;
        shell.Click("RenewMasterKey");
        var dialog = Assert.IsType<RenewMasterKeyViewModel>(shell.Dialogs.Current);
        shell.Find<TextBox>("RenewPassword").Text = Password;
        shell.Find<TextBox>("RenewBackupPassword").Text = "yanlış parola";
        shell.Click("ContinueRenewal");
        await shell.WaitAsync(() => dialog.BackupPasswordError is not null && dialog.IsIdle);
        Assert.Null(dialog.PasswordError);
        Assert.True(dialog.IsPasswordStep);
        shell.Capture("anahtar-yenile");

        shell.Find<TextBox>("RenewBackupPassword").Text = Backup;
        shell.Click("ContinueRenewal");
        await shell.WaitAsync(() => dialog.Key is not null);
        Assert.False(shell.Find<Button>("StartRenewal").IsEffectivelyEnabled);
        var recoveryKey = dialog.Key!.RecoveryKey;
        shell.Find<CheckBox>("ConfirmRecoveryKey").IsChecked = true;
        shell.Settle();
        shell.Capture("anahtar-yenile-kurtarma");
        shell.Click("StartRenewal");
        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.StartsWith("Ana şifreleme anahtarı yenilendi.", StringComparison.Ordinal)));
        await shell.WaitForLibraryAsync();

        Assert.False(Directory.Exists(old));
        Assert.Equal(Accounts, Path.GetDirectoryName(shell.Host.Account!.Folder));
        Assert.Single(shell.Service.Current.Songs);
        Assert.Equal("Ana şifreleme anahtarını yenileme", shell.ViewModel.Settings.Operations.Rows[0].Title);

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        await shell.LockOnlyAccountAsync();
        await shell.OpenOnlyAccountAsync();
        Assert.IsType<UnlockViewModel>(shell.Welcome.Step);
        shell.Find<Expander>("OtherWays").IsExpanded = true;
        shell.Settle();
        shell.Click(shell.Find<RadioButton>("UseRecoveryKey"));
        shell.Find<TextBox>("SecretBox").Text = recoveryKey;
        shell.Click("UnlockAccount");
        await shell.WaitForLibraryAsync();
        Assert.Single(shell.Service.Current.Songs);
    }

    [AvaloniaFact]
    public async Task Cancelled_renewal_says_which_recovery_key_is_valid()
    {
        using var shell = await CreateAccountAsync();
        var old = shell.Host.Account!.Folder;
        shell.Click("RenewMasterKey");
        var dialog = Assert.IsType<RenewMasterKeyViewModel>(shell.Dialogs.Current);
        (dialog.Password, dialog.BackupPassword) = (Password, Backup);
        shell.Click("ContinueRenewal");
        await shell.WaitAsync(() => dialog.Key is not null);
        shell.Find<CheckBox>("ConfirmRecoveryKey").IsChecked = true;
        shell.Host.Changed += (_, _) => shell.Host.Operation?.Cancel();
        shell.Click("StartRenewal");

        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.Contains("Eski kurtarma anahtarınız geçerli")));
        await shell.WaitForLibraryAsync();
        Assert.Equal(old, shell.Host.Account!.Folder);
        Assert.Equal([old], Directory.GetDirectories(Accounts));
    }

    [AvaloniaFact]
    public async Task Account_is_deleted_forever_only_with_the_password_and_its_name()
    {
        using var shell = await CreateAccountAsync();
        shell.Click("DeleteAccount");
        var dialog = Assert.IsType<DeleteAccountViewModel>(shell.Dialogs.Current);
        Assert.True(shell.Find<RadioButton>("DeleteKeepBackup").IsChecked);
        shell.Capture("hesap-sil");
        shell.Click(shell.Find<RadioButton>("DeleteForever"));
        shell.Find<TextBox>("DeletePassword").Text = "yanlış parola";
        shell.Find<TextBox>("DeleteName").Text = "ada";
        shell.Click("DeleteNow");
        await shell.WaitAsync(() => dialog.PasswordError is not null && dialog.IsIdle);
        Assert.NotNull(dialog.NameError);
        shell.Capture("hesap-sil-kalici");
        Assert.Single(Directory.GetDirectories(Accounts));

        shell.Find<TextBox>("DeletePassword").Text = Password;
        shell.Find<TextBox>("DeleteName").Text = " Ada ";
        shell.Click("DeleteNow");
        await shell.WaitAsync(() => shell.Welcome.Message is not null);

        Assert.Equal("“Ada” hesabı bu bilgisayardan silindi.", shell.Welcome.Message);
        Assert.Null(shell.Host.Account);
        Assert.Empty(Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step).Accounts);
        Assert.Empty(Directory.GetDirectories(Accounts));
        shell.Capture("hesap-silindi");

        // Demo, hesap silindikten sonra da açılır ve orada silme düğmesi yoktur.
        await shell.OpenDemoAsync(AppPage.Settings);
        Assert.False(shell.Find<Border>("AccountStorage").IsVisible);
    }

    [AvaloniaFact]
    public async Task Account_is_deleted_after_a_checked_backup_and_a_last_question()
    {
        using var shell = await CreateAccountAsync();
        await BackUpBeforeDeletingAsync(shell);
        Assert.True(File.Exists(BackupPath));
        Assert.Contains("Yedek hazır. Hesap silinsin mi?", shell.VisibleTexts());
        shell.Capture("hesap-sil-onay");
        // Bildirim 2 saniye görünür; yavaş bilgisayarda kütüphane açılana kadar kaybolabilir (02.01.2027, GitHub).
        var notifications = shell.Get<NotificationService>();
        var shown = new List<string?>();
        notifications.PropertyChanged += (_, _) => shown.Add(notifications.Current?.Text);
        shell.Click("KeepAccount");
        await shell.WaitForLibraryAsync();
        Assert.Contains("Hesap silinmedi. Alınan yedek yerinde duruyor.", shown);
        Assert.Single(shell.Service.Current.Songs);

        // Onay beklenirken yedek kaybolursa hesap silinmez.
        await BackUpBeforeDeletingAsync(shell);
        File.Delete(BackupPath);
        shell.Click("ConfirmDelete");
        await shell.WaitForLibraryAsync();
        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.StartsWith("Yedek dosyası artık yerinde değil", StringComparison.Ordinal)));
        Assert.Single(Directory.GetDirectories(Accounts));

        await BackUpBeforeDeletingAsync(shell);
        shell.Click("ConfirmDelete");
        await shell.WaitAsync(() => shell.Welcome.Message is not null);
        Assert.Contains(BackupPath, shell.Welcome.Message);
        Assert.Empty(Directory.GetDirectories(Accounts));

        // Hesap, yedeğinden aynı bilgisayarda yeniden kurulabilir.
        shell.Files.Backup = BackupPath;
        shell.Click("RestoreBackup");
        shell.Click("ChooseBackup");
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("OpenBackup");
        await shell.WaitAsync(() => shell.Welcome.Step is RestoreViewModel { Source.IsOpened: true });
        Assert.True(shell.Find<RadioButton>("SameAccountChoice").IsChecked);
        Assert.IsType<RestoreViewModel>(shell.Welcome.Step).BackCommand.Execute(null);
    }

    [AvaloniaFact]
    public async Task Failed_backup_deletes_nothing()
    {
        using var shell = await CreateAccountAsync();
        shell.Click("DeleteAccount");
        shell.Click("ContinueWithBackup");
        shell.Files.Target = Path.Combine(shell.Host.Account!.Folder, "içerideki.mylibrary");
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.EndsWith("Hesap silinmedi.", StringComparison.Ordinal)));
        await shell.WaitForLibraryAsync();
        Assert.Single(shell.Service.Current.Songs);
    }

    private async Task BackUpBeforeDeletingAsync(ShellFixture shell)
    {
        OpenSettings(shell);
        shell.Click("DeleteAccount");
        shell.Click("ContinueWithBackup");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.Host.Operation is AccountDeletionViewModel { IsConfirming: true });
    }

    private static void OpenSettings(ShellFixture shell)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.Settle();
    }

    private async Task<ShellFixture> CreateAccountAsync()
    {
        var shell = await ShellFixture.StartAsync(root: Path.Combine(_root, "MulipData"));
        shell.Click("CreateAccount");
        var form = Assert.IsType<CreateAccountViewModel>(shell.Welcome.Step);
        form.Encrypt = true;
        form.Name = "Ada";
        (form.Password.Password, form.Password.Repeated) = (Password, Password);
        (form.BackupPassword.Password, form.BackupPassword.Repeated) = (Backup, Backup);
        await shell.CompleteCreateFormAsync();
        shell.Find<CheckBox>("ConfirmRecoveryKey").IsChecked = true;
        shell.Click("FinishCreate");
        await shell.WaitForLibraryAsync();
        Assert.True((await shell.Service.AddSongAsync(new SongDraft("Şarkı", "", "3:00"))).Succeeded);
        OpenSettings(shell);
        return shell;
    }
}
