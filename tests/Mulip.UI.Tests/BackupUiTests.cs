using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

/// <summary>Yedekleme, geri yükleme ve birleştirme ekranları; gerçek düğmeler ve gerçek dosyalarla.</summary>
public sealed class BackupUiTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string Backup = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private string BackupPath => Path.Combine(_root, "Ada.mylibrary");

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Demo_offers_no_backup_but_shows_the_activity()
    {
        using var shell = await ShellFixture.OpenAsync(root: Path.Combine(_root, "ilk"), page: AppPage.Settings);
        Assert.False(shell.Find<Border>("BackupSettings").IsVisible);
        Assert.False(shell.Find<Border>("AccountSettings").IsVisible);

        await shell.Service.AddSongAsync(new SongDraft("Yeni Şarkı", "", "3:00"));
        await shell.Service.UndoAsync();
        shell.Find<Expander>("OperationHistory").IsExpanded = true;
        var texts = shell.VisibleTexts();
        Assert.Contains("Şarkı ekleme: Yeni Şarkı", texts);
        Assert.Contains("Geri alma: şarkı ekleme", texts);
    }

    /// <summary>Kapanan ekranlardan biri hata verse de hesabın anahtarı bellekte kalmaz.</summary>
    [AvaloniaFact]
    public async Task Account_is_locked_even_when_closing_its_screens_fails()
    {
        using var shell = await CreateAccountAsync("ilk");
        var account = shell.Host.Account!;
        var hasFailed = false;
        var notifications = shell.Get<NotificationService>();
        notifications.ShowError("açık bildirim", isImportant: true);
        notifications.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(NotificationService.Current) && !hasFailed)
            {
                hasFailed = true;
                throw new InvalidOperationException("ekran");
            }
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => shell.Host.CloseAsync());

        Assert.True(hasFailed);
        await Assert.ThrowsAnyAsync<Exception>(() => account.Documents.SaveAsync("window", new { Width = 1 }, TestContext.Current.CancellationToken));
    }

    private static async Task AddMusicAsync(ShellFixture shell, Guid song)
    {
        var store = shell.Host.Account!.Media;
        var id = Guid.NewGuid();
        byte[] content = [.. "fLaC"u8, .. new byte[5000]];
        await using (var work = store.CreateWork(".flac"))
        {
            work.Write(new MemoryStream(content));
            store.Commit(work, id, ".flac");
        }

        var audio = new AudioInfo { Codec = "flac", SampleRate = 44100, Channels = 2, SizeBytes = content.Length };
        Assert.True((await shell.Service.ReplaceAllAsync(shell.Service.Current with
        {
            Media = [new MediaAsset { Id = id, SongId = song, Source = audio, Archive = audio, Sha256 = "", IsBitExact = true, LastModifiedAt = DateTimeOffset.UtcNow }],
        })).Succeeded);
    }

    [AvaloniaFact]
    public async Task Account_is_backed_up_changed_and_merged_after_a_preview()
    {
        using var shell = await CreateAccountAsync("ilk");
        var kept = await AddAsync(shell, "Kalan");
        await AddAsync(shell, "Sonradan silinen");
        await BackUpAsync(shell);
        Assert.Equal("Ada.mylibrary", shell.Files.SuggestedName);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Yedek alındı ve denetlendi: Ada.mylibrary", StringComparison.Ordinal));
        Assert.Equal("Yedekleme", shell.ViewModel.Settings.Operations.Rows[0].Title);

        // Aynı hesabın ikinci bilgisayardaki kopyasında biri silinir, biri eklenir ve yeniden yedeklenir.
        using (var other = await ShellFixture.StartAsync(root: Path.Combine(_root, "ikinci")))
        {
            await RestoreOnWelcomeAsync(other, choice: "SameAccountChoice");
            Assert.Equal(["Kalan", "Sonradan silinen"], other.Service.Current.Songs.Select(song => song.Title).Order());
            var deleted = other.Service.Current.Songs.Single(song => song.Title == "Sonradan silinen").Id;
            await other.Service.MoveToTrashAsync(deleted);
            await other.Service.EmptyTrashAsync();
            await AddMusicAsync(other, await AddAsync(other, "Orada eklenen"));
            await BackUpAsync(other);
        }

        OpenSettings(shell);
        await OpenBackupDialogAsync(shell);
        Assert.True(shell.Find<RadioButton>("MergeChoice").IsChecked);
        shell.Capture("yedek-ac");
        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => shell.Host.Operation is MergeRunViewModel { IsPreview: true });

        var texts = shell.VisibleTexts();
        Assert.Contains("Birleştirme ön izlemesi", texts);
        Assert.Contains("Şarkılar: Sonradan silinen (kalıcı silme)", SelectableTexts(shell));
        Assert.Null(shell.Host.Shell);

        // Yedekte müzik var, hesapta yok: eski sürümlerin hesabı açamayacağı onaydan önce söylenir.
        Assert.Contains("Mulip 1.0.1 ve daha eski sürümler onu artık açamayacak", ((MergeRunViewModel)shell.Host.Operation!).Notes);
        shell.Capture("birlestirme-onizleme");

        // Vazgeçince hiçbir şey değişmez.
        shell.Click("DeclineMerge");
        await shell.WaitForLibraryAsync();
        Assert.Equal(["Kalan", "Sonradan silinen"], shell.Service.Current.Songs.Select(song => song.Title).Order());
        Assert.Contains("Birleştirme iptal edildi. Hesapta hiçbir şey değişmedi.", shell.VisibleTexts());

        OpenSettings(shell);
        await OpenBackupDialogAsync(shell);
        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => shell.Host.Operation is MergeRunViewModel { IsPreview: true });
        shell.Click("ApplyMerge");
        await shell.WaitAsync(() => shell.Host.Operation is MergeRunViewModel { IsFinished: true });
        Assert.Contains("Birleştirme tamamlandı", shell.VisibleTexts());
        shell.Capture("birlestirme-raporu");
        shell.Click("SaveMergeReport");
        await shell.WaitAsync(() => shell.Files.SavedText is not null);
        Assert.Contains("Şarkılar: 2 → 2; 1 eklenen, 1 kalıcı silinen, 1 aynı", shell.Files.SavedText);
        Assert.Contains("Sonradan silinen", shell.Files.SavedText);

        shell.Click("FinishMerge");
        await shell.WaitForLibraryAsync();
        Assert.Equal(["Kalan", "Orada eklenen"], shell.Service.Current.Songs.Select(song => song.Title).Order());
        Assert.Contains(shell.Service.Current.Songs, song => song.Id == kept);
        Assert.Equal("Yedekle birleştirme", shell.ViewModel.Settings.Operations.Rows[0].Title);
    }

    [AvaloniaFact]
    public async Task Wrong_passwords_and_wrong_files_are_explained()
    {
        using var shell = await CreateAccountAsync("ilk");
        OpenSettings(shell);
        shell.Click("BackUp");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Password;
        shell.Click("StartBackup");
        var dialog = Assert.IsType<BackupDialogViewModel>(shell.Dialogs.Current);
        await shell.WaitAsync(() => dialog.Error is not null);
        Assert.Contains("Yanlış. Yeniden deneyin.", shell.VisibleTexts());
        Assert.False(File.Exists(BackupPath));
        shell.Capture("yedekle");
        dialog.CancelCommand.Execute(null);
        shell.Settle();

        await File.WriteAllTextAsync(BackupPath, "yedek değil", TestContext.Current.CancellationToken);
        shell.Files.Backup = BackupPath;
        shell.Click("RestoreFromBackup");
        shell.Click("ChooseBackup");
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("OpenBackup");
        await shell.WaitAsync(() => shell.VisibleTexts().Contains("Bu dosya bir Mulip yedeği değil."));
        Assert.False(shell.Find<Button>("ContinueRestore").IsEffectivelyEnabled);
        shell.Click("CancelRestore");
        Assert.False(shell.Dialogs.IsOpen);

        // Vazgeçilen kutu dosyayı açık bırakmaz.
        File.Delete(BackupPath);
    }

    [AvaloniaFact]
    public async Task Cancelled_backup_reopens_the_account_and_leaves_no_file()
    {
        using var shell = await CreateAccountAsync("ilk");
        await AddAsync(shell, "Şarkı");
        OpenSettings(shell);
        shell.Click("BackUp");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Host.Changed += (_, _) => shell.Host.Operation?.Cancel();
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.VisibleTexts().Contains("Yedekleme iptal edildi."));

        await shell.WaitForLibraryAsync();
        Assert.Single(shell.Service.Current.Songs);
        Assert.Empty(Directory.GetFiles(_root));
    }

    [AvaloniaFact]
    public async Task Account_is_locked_when_its_disk_disappears_during_a_backup()
    {
        using var shell = await CreateAccountAsync("ilk");
        await AddAsync(shell, "Şarkı");
        var folder = shell.Host.Account!.Folder;
        OpenSettings(shell);
        shell.Click("BackUp");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Host.Changed += (_, _) =>
        {
            if (shell.Host.Operation is not null)
            {
                File.Delete(Path.Combine(folder, "header"));
                File.Delete(Path.Combine(folder, "Recovery", "header"));
            }
        };
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.Welcome.Message is not null);

        Assert.Null(shell.Host.Shell);
        Assert.Null(shell.Host.Account);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Hesap klasörüne erişilemiyor.", StringComparison.Ordinal));
        Assert.False(File.Exists(BackupPath));
    }

    [AvaloniaFact]
    public async Task Separate_account_is_created_from_the_open_account()
    {
        using var shell = await CreateAccountAsync("ilk");
        await AddAsync(shell, "Şarkı");
        var first = shell.Host.Account!.Id;
        await BackUpAsync(shell);

        await OpenBackupDialogAsync(shell);
        shell.Click(shell.Find<RadioButton>("NewAccountChoice"));
        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => shell.Welcome.Step is RestoreViewModel { IsNewAccount: true });
        Assert.Equal("Ada (yedek)", shell.Find<TextBox>("RestoreName").Text);
        shell.Capture("yeni-hesap-yedekten");
        await FinishRestoreAsync(shell, isNew: true);

        Assert.NotEqual(first, shell.Host.Account!.Id);
        Assert.Equal("Ada (yedek)", shell.Host.Account.Profile.Name);
        Assert.Single(shell.Service.Current.Songs);
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        Assert.Equal(2, Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step).Accounts.Count);
    }

    [AvaloniaFact]
    public async Task Known_account_is_unlocked_with_its_own_password_before_merging()
    {
        using var shell = await CreateAccountAsync("ilk");
        await AddAsync(shell, "Şarkı");
        await BackUpAsync(shell);
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();

        await OpenOnWelcomeAsync(shell);
        Assert.True(shell.Find<RadioButton>("MergeChoice").IsChecked);
        var step = Assert.IsType<RestoreViewModel>(shell.Welcome.Step);
        shell.Find<TextBox>("SecretBox").Text = "yanlış parola";
        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => step.Credential.Error is not null);

        shell.Find<TextBox>("SecretBox").Text = Password;
        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => shell.Host.Operation is MergeRunViewModel { IsPreview: true });
        Assert.Contains("Yedekte bu hesapta olmayan veya daha yeni bir kayıt yok.", shell.VisibleTexts());
        shell.Click("DeclineMerge");
        await shell.WaitForLibraryAsync();
    }

    [AvaloniaFact]
    public async Task Closing_the_app_during_a_backup_stops_it_cleanly()
    {
        using var shell = await CreateAccountAsync("ilk");
        await AddAsync(shell, "Şarkı");
        OpenSettings(shell);
        shell.Click("BackUp");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.Host.Operation is not null);
        shell.ExitNormally();

        Assert.DoesNotContain(Directory.GetFiles(_root), file => file.EndsWith(".tmp", StringComparison.Ordinal));
    }

    /// <summary>Yedek tam biterken çıkılırsa hesap yeniden açılmaya çalışılıyordu ve kapanan uygulamada hata oluşuyordu.</summary>
    [AvaloniaFact]
    public async Task Account_is_not_opened_again_after_the_app_is_closed()
    {
        using var shell = await CreateAccountAsync("ilk");
        var account = (IWorkspace)shell.Host.Account!;
        shell.ExitNormally();

        await shell.Host.OpenAsync(account);

        Assert.Null(shell.Host.Shell);
        Assert.Null(shell.Host.Account);
    }

    private static string[] SelectableTexts(ShellFixture shell) =>
        [.. shell.Window.GetVisualDescendants().OfType<SelectableTextBlock>().SelectMany(text => (text.Text ?? "").Split(Environment.NewLine))];

    private static void OpenSettings(ShellFixture shell)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.Settle();
    }

    private static async Task<Guid> AddAsync(ShellFixture shell, string title)
    {
        var result = await shell.Service.AddSongAsync(new SongDraft(title, "", "3:00"));
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private async Task BackUpAsync(ShellFixture shell)
    {
        OpenSettings(shell);
        shell.Click("BackUp");
        shell.Files.Target = BackupPath;
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("StartBackup");
        await shell.WaitAsync(() => shell.VisibleTexts().Any(text => text.StartsWith("Yedek alındı", StringComparison.Ordinal)));
        await shell.WaitForLibraryAsync();
        Assert.IsType<SettingsViewModel>(shell.ViewModel.CurrentPage);
    }

    /// <summary>Ayarlar'daki kutuda yedeği seçer ve denetler.</summary>
    private async Task OpenBackupDialogAsync(ShellFixture shell)
    {
        shell.Files.Backup = BackupPath;
        shell.Click("RestoreFromBackup");
        shell.Click("ChooseBackup");
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("OpenBackup");
        await shell.WaitAsync(() => shell.Dialogs.Current is RestoreDialogViewModel { Source.IsOpened: true });
    }

    private async Task OpenOnWelcomeAsync(ShellFixture shell)
    {
        shell.Files.Backup = BackupPath;
        shell.Click("RestoreBackup");
        shell.Click("ChooseBackup");
        shell.Find<TextBox>("BackupSecret").Text = Backup;
        shell.Click("OpenBackup");
        await shell.WaitAsync(() => shell.Welcome.Step is RestoreViewModel { Source.IsOpened: true });
    }

    private async Task RestoreOnWelcomeAsync(ShellFixture shell, string choice)
    {
        await OpenOnWelcomeAsync(shell);
        Assert.True(shell.Find<RadioButton>(choice).IsChecked);
        shell.Capture("ayni-hesap-yedekten");
        await FinishRestoreAsync(shell, isNew: false);
    }

    private static async Task FinishRestoreAsync(ShellFixture shell, bool isNew)
    {
        var step = Assert.IsType<RestoreViewModel>(shell.Welcome.Step);
        (step.Password.Password, step.Password.Repeated) = (Password, Password);
        if (isNew)
        {
            (step.BackupPassword.Password, step.BackupPassword.Repeated) = (Backup, Backup);
        }

        shell.Click("ContinueRestore");
        await shell.WaitAsync(() => shell.Welcome.Step is RecoveryKeyViewModel);
        Assert.Contains("Hesabı Kur", shell.VisibleTexts());
        shell.Find<CheckBox>("ConfirmRecoveryKey").IsChecked = true;
        shell.Click("FinishCreate");
        await shell.WaitForLibraryAsync();
    }

    private async Task<ShellFixture> CreateAccountAsync(string computer)
    {
        var shell = await ShellFixture.StartAsync(root: Path.Combine(_root, computer));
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
        return shell;
    }
}
