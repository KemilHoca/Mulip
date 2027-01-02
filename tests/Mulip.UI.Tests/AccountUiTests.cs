using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Mulip.Application.Accounts;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Infrastructure.Storage;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>Hesap oluşturma, kilitleme, kurtarma ve oturum akışlarını gerçek düğme ve alanlarla dener.</summary>
public sealed class AccountUiTests : IDisposable
{
    private const string Password = "ana parola 1";
    private const string Backup = "yedek parola 1";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly FakeSecureKeyStore _keys = new();

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task First_launch_shows_choices_and_a_discreet_demo_link()
    {
        using var shell = await StartAsync();

        var texts = shell.VisibleTexts();
        Assert.Contains("Mulip'e hoş geldiniz", texts);
        Assert.Contains("Yeni Hesap Oluştur", texts);
        Assert.Contains("Mevcut Hesap Klasörünü Aç", texts);
        Assert.Contains("Demo'yu aç", texts);
        Assert.DoesNotContain("Kütüphane", texts);
        shell.Capture("karsilama");

        await shell.OpenDemoAsync();
        Assert.Contains("Demo çalışma alanı", shell.VisibleTexts());
        Assert.True(shell.ViewModel.IsDemo);

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        Assert.Contains("Yeni Hesap Oluştur", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Account_is_created_locked_and_opened_again()
    {
        using var shell = await StartAsync();
        await CreateAccountAsync(shell);
        Assert.Contains("Ada", shell.VisibleTexts());
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Kütüphaneniz boş", StringComparison.Ordinal));
        await AddSongAsync(shell, "Gizli Şarkı");

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();

        // Hesaptan çıkınca parola ekranı değil hesap listesi gelir (karar: 21.12.2026).
        Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step);
        Assert.DoesNotContain("Gizli Şarkı", shell.VisibleTexts());
        await shell.LockOnlyAccountAsync();
        await shell.OpenOnlyAccountAsync();
        Assert.IsType<UnlockViewModel>(shell.Welcome.Step);
        Assert.True(SecretBox(shell).IsFocused);

        await UnlockAsync(shell, "yanlış parola", expectSuccess: false);
        Assert.Contains("Yanlış. Yeniden deneyin.", shell.VisibleTexts());
        Assert.Equal("", SecretBox(shell).Text);
        shell.Capture("parola-yanlis");

        await UnlockAsync(shell, Password);
        Assert.Contains("Gizli Şarkı", shell.VisibleTexts());
    }

    /// <summary>Açılış ekranında seçilen tema ve vurgu rengi ekrana uygulanır ve yeni hesaba geçer (özellik turu, 22. madde).</summary>
    [AvaloniaFact]
    public async Task Welcome_theme_and_accent_carry_over_to_the_new_account()
    {
        using var shell = await StartAsync();
        Assert.Equal(ThemeVariant.Dark, Avalonia.Application.Current!.ActualThemeVariant);
        shell.Welcome.IsLightTheme = true;
        var purple = shell.Welcome.Swatches.First(swatch => swatch.Color != AccentColors.Default);
        shell.Welcome.Swatch = purple;
        shell.Settle();
        Assert.Equal(ThemeVariant.Light, Avalonia.Application.Current.ActualThemeVariant);
        Assert.Equal(purple.Color, shell.Welcome.Swatch?.Color);
        var particles = shell.Find<ParticleField>("Particles");
        Assert.Equal(Color.Parse(purple.Color).ToHsl().H, ((ISolidColorBrush)particles.Glow!).Color.ToHsl().H, 0);
        shell.Capture("acilis-acik-tema");

        await CreateAccountAsync(shell);
        Assert.Equal(ThemeMode.Light, shell.ViewModel.Settings.Theme);
        Assert.Equal(purple.Color, shell.ViewModel.Settings.Appearance.Accent);
    }

    /// <summary>Yeni hesap adım adım ilerler (özellik turu, 11. madde); her adımda yalnız o adımın alanları sınanır.</summary>
    [AvaloniaFact]
    public async Task Create_form_checks_each_step_and_goes_back()
    {
        using var shell = await StartAsync();
        shell.Click("CreateAccount");
        var form = Assert.IsType<CreateAccountViewModel>(shell.Welcome.Step);
        form.Encrypt = true;
        var progress = shell.Welcome.Progress;
        Assert.True(progress > 0);
        Assert.Contains("Adım 1 / 4", shell.VisibleTexts());
        Assert.Contains("Hesabınıza bir ad verin", shell.VisibleTexts());

        // Ad boşsa ilerlemez; parola alanları henüz görünmez.
        shell.Click("ContinueCreate");
        Assert.Contains("Hesap adını yazın.", shell.VisibleTexts());
        Assert.Equal(0, form.Stage);
        Assert.False(shell.Find<NewPasswordView>("MainPassword").IsEffectivelyVisible);
        shell.Find<TextBox>("AccountNameBox").Text = "Ada";
        shell.Click("ContinueCreate");
        Assert.Equal(1, form.Stage);
        Assert.Contains("Adım 2 / 4", shell.VisibleTexts());
        Assert.True(shell.Welcome.Progress > progress, "Parçacıklar ilerlemeli.");

        // Ana parola: kısa ve uyuşmayan parola ayrı ayrı söylenir.
        PasswordBoxes(shell)[0].Text = "kısa";
        shell.Click("ContinueCreate");
        Assert.Contains("En az 8 karakter yazın.", shell.VisibleTexts());
        PasswordBoxes(shell)[0].Text = Password;
        shell.Click("ContinueCreate");
        Assert.Contains("İki alan aynı değil.", shell.VisibleTexts());
        PasswordBoxes(shell)[1].Text = Password;
        shell.Click("ContinueCreate");
        Assert.Equal(2, form.Stage);
        shell.Capture("hesap-formu");

        // Geri bir önceki adıma döner, yazılanlar kalır.
        shell.Click("BackCreate");
        Assert.Equal(1, form.Stage);
        Assert.Equal(Password, PasswordBoxes(shell)[0].Text);
        shell.Click("ContinueCreate");
        PasswordBoxes(shell)[0].Text = Backup;
        PasswordBoxes(shell)[1].Text = Backup;
        shell.Click("ContinueCreate");
        Assert.Equal(3, form.Stage);
        Assert.Contains("Görünüm ve konum", shell.VisibleTexts());
        Assert.False(Directory.Exists(Path.Combine(_root, "Accounts")));
        shell.Capture("hesap-formu-son-adim");
    }

    [AvaloniaFact]
    public async Task Recovery_key_must_be_confirmed_and_can_be_saved()
    {
        using var shell = await StartAsync();
        await FillCreateFormAsync(shell);
        var key = Assert.IsType<RecoveryKeyViewModel>(shell.Welcome.Step).Key.RecoveryKey;
        Assert.False(shell.Find<Button>("FinishCreate").IsEffectivelyEnabled);
        shell.Capture("kurtarma-anahtari");

        shell.Click("SaveRecoveryKey");
        await shell.WaitAsync(() => shell.Files.SavedText is not null);
        Assert.Contains(key, shell.Files.SavedText);
        Assert.Contains("Ada", shell.Files.SavedText);

        shell.Find<CheckBox>("ConfirmRecoveryKey").IsChecked = true;
        shell.Click("FinishCreate");
        await shell.WaitForLibraryAsync();
        Assert.Equal("Ada", shell.Host.Account!.Profile.Name);
    }

    [AvaloniaFact]
    public async Task Forgotten_password_is_replaced_using_the_recovery_key()
    {
        using var shell = await StartAsync();
        var recoveryKey = await CreateAccountAsync(shell);
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        await shell.LockOnlyAccountAsync();
        await shell.OpenOnlyAccountAsync();

        var unlock = Assert.IsType<UnlockViewModel>(shell.Welcome.Step);
        unlock.Credential.UseCommand.Execute(CredentialKind.RecoveryKey);
        await UnlockAsync(shell, recoveryKey[..^2], expectSuccess: false);
        Assert.Contains("Anahtarda yazım hatası var. 14 grubu da kontrol edin.", shell.VisibleTexts());
        shell.Capture("kurtarma-girisi");
        await UnlockAsync(shell, recoveryKey);

        OpenSettings(shell);
        shell.ViewModel.Settings.Account.ChangePasswordCommand.Execute(null);
        shell.VisibleTexts();
        var dialog = Assert.IsType<ChangePasswordViewModel>(shell.Dialogs.Current);
        dialog.Proof.UseCommand.Execute(CredentialKind.RecoveryKey);
        dialog.Proof.Secret = recoveryKey;
        (dialog.NewPassword.Password, dialog.NewPassword.Repeated) = ("yepyeni parola", "yepyeni parola");
        shell.Capture("parola-degistir");
        shell.Click("ApplyPassword");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Contains("Ana parola değiştirildi.", shell.VisibleTexts());

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        await shell.LockOnlyAccountAsync();
        await shell.OpenOnlyAccountAsync();
        await UnlockAsync(shell, Password, expectSuccess: false);
        await UnlockAsync(shell, "yepyeni parola");
        Assert.IsType<SettingsViewModel>(shell.ViewModel.CurrentPage);
    }

    [AvaloniaFact]
    public async Task Recovery_key_is_renewed_after_proof_and_confirmation()
    {
        using var shell = await StartAsync();
        var oldKey = await CreateAccountAsync(shell);
        shell.ViewModel.Settings.Account.RenewRecoveryKeyCommand.Execute(null);
        shell.VisibleTexts();
        var dialog = Assert.IsType<RenewRecoveryKeyViewModel>(shell.Dialogs.Current);

        SecretBox(shell).Text = "yanlış parola";
        shell.Click("ShowNewKey");
        await shell.WaitAsync(() => dialog.Proof.Error is not null);
        SecretBox(shell).Text = Password;
        shell.Click("ShowNewKey");
        await shell.WaitAsync(() => dialog.Key is not null);
        Assert.NotEqual(oldKey, dialog.Key!.RecoveryKey);
        Assert.False(shell.Find<Button>("ActivateNewKey").IsEffectivelyEnabled);

        dialog.Key.IsConfirmed = true;
        shell.Click("ActivateNewKey");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Contains("Yeni kurtarma anahtarı etkin. Eskisi artık çalışmaz.", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Normal_exit_continues_without_password_but_crash_does_not()
    {
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            await AddSongAsync(shell, "Kalıcı");
            shell.ExitNormally();
        }

        using (var resumed = await StartAsync())
        {
            // Liste gösterilir; seçilen hesap parola sorulmadan açılır.
            Assert.Null(resumed.Host.Shell);
            await resumed.OpenOnlyAccountAsync();
            await resumed.WaitForLibraryAsync();
            Assert.Contains("Kalıcı", resumed.VisibleTexts());

            // Dispose, oturum bırakmadan kapanan (çöken) uygulamayı canlandırır.
        }

        using var afterCrash = await StartAsync();
        Assert.Null(afterCrash.Host.Shell);
        await afterCrash.OpenOnlyAccountAsync();
        Assert.IsType<UnlockViewModel>(afterCrash.Welcome.Step);
    }

    [AvaloniaFact]
    public async Task Locked_account_is_not_continued_after_exit()
    {
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            shell.Click("LeaveWorkspace");
            await shell.WaitForCloseAsync();
            shell.ExitNormally();
        }

        // Mulip tamamen kapandı: çıkılan hesabın anahtarı bellekle birlikte yok oldu.
        using var reopened = await StartAsync();
        Assert.Null(reopened.Host.Shell);
        await reopened.OpenOnlyAccountAsync();
        Assert.IsType<UnlockViewModel>(reopened.Welcome.Step);
    }

    /// <summary>"Beni hatırla", sol alttaki çıkış ve listedeki kilit simgesi (1.1.2).</summary>
    [AvaloniaFact]
    public async Task Remembered_account_opens_from_the_list_until_it_is_locked()
    {
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            Assert.Equal("Hesaptan çık", shell.ViewModel.LeaveText);
            shell.Click("LeaveWorkspace");
            await shell.WaitForCloseAsync();

            // Çıkış kilitlemez: Mulip açıkken hatırlanmayan hesap da parolasız açılır.
            await shell.WaitAsync(() => Row(shell).IsLockable);
            Assert.Equal((false, "Hesabın kilidi açık. Kilitlemek için tıklayın."), (Row(shell).IsLocked, Row(shell).LockText));
            await shell.OpenOnlyAccountAsync();
            await shell.WaitForLibraryAsync();
            shell.Click("LeaveWorkspace");
            await shell.WaitForCloseAsync();

            // Kilitlenince parola sorulur; kutu işaretsiz gelir.
            await shell.LockOnlyAccountAsync();
            Assert.Equal("Bu hesap kilitli. Açarken parola sorulur.", Row(shell).LockText);
            await shell.OpenOnlyAccountAsync();
            Assert.False(Assert.IsType<UnlockViewModel>(shell.Welcome.Step).Remembers);
            shell.Find<CheckBox>("RememberPassword").IsChecked = true;
            Assert.Contains(shell.VisibleTexts(), text => text.Contains("Bu bilgisayarı kullanan herkes hesabınızı açabilir.", StringComparison.Ordinal));
            shell.Capture("hatirla-kutusu");
            await UnlockAsync(shell, Password);

            // Dispose, çöken uygulamayı canlandırır; oturum belirteci kalmaz.
        }

        using var reopened = await StartAsync();
        await reopened.OpenOnlyAccountAsync();
        await reopened.WaitForLibraryAsync();
        reopened.Click("LeaveWorkspace");
        await reopened.WaitForCloseAsync();
        await reopened.WaitAsync(() => Row(reopened).IsLockable);
        Assert.False(Row(reopened).IsLocked);
        reopened.Capture("liste-kilit-acik");

        await reopened.LockOnlyAccountAsync();
        reopened.Capture("liste-kilitli");
        await reopened.OpenOnlyAccountAsync();
        Assert.True(Assert.IsType<UnlockViewModel>(reopened.Welcome.Step).Remembers);
        await UnlockAsync(reopened, Password);

        // Ayarlar'dan kapatılınca kilitli hesap yine parola sorar ve kutu işaretsiz gelir.
        OpenSettings(reopened);
        var settings = reopened.ViewModel.Settings.Account;
        await reopened.WaitAsync(() => settings.IsPasswordRemembered);
        reopened.Find<Button>("ForgetPassword").BringIntoView();
        reopened.Settle();
        reopened.Capture("hatirla-ayarlar");
        reopened.Click("ForgetPassword");
        await reopened.WaitAsync(() => !settings.IsPasswordRemembered);
        reopened.Click("LeaveWorkspace");
        await reopened.WaitForCloseAsync();
        await reopened.LockOnlyAccountAsync();
        await reopened.OpenOnlyAccountAsync();
        Assert.False(Assert.IsType<UnlockViewModel>(reopened.Welcome.Step).Remembers);

        static AccountRow Row(ShellFixture shell) => Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step).Accounts.Single();
    }

    /// <summary>Kilit simgesi önce sorar; "Tekrar gösterme" hesaba özeldir ve Ayarlar'dan geri alınır (1.1.2).</summary>
    [AvaloniaFact]
    public async Task Locking_asks_first_until_it_is_silenced()
    {
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            await LeaveAsync(shell);

            // Vazgeçilince ne hesap kilitlenir ne de "Tekrar gösterme" sayılır.
            await AskAsync(shell);
            Assert.Contains("“Ada” hesabını yeniden açmak için parolanızı girmeniz gerekecek.", shell.VisibleTexts());
            shell.Find<CheckBox>("SilenceDialog").IsChecked = true;
            shell.Capture("kilitleme-uyarisi");
            shell.Click("CancelDialog");
            await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
            Assert.False(Row(shell).IsLocked);

            await AskAsync(shell);
            Assert.False(shell.Find<CheckBox>("SilenceDialog").IsChecked);
            shell.Find<CheckBox>("SilenceDialog").IsChecked = true;
            shell.Click("ConfirmDialog");
            await shell.WaitAsync(() => Row(shell).IsLocked);

            // Kilitli hesapta simge bir şey yapmaz.
            shell.Click("LockAccount");
            Assert.False(shell.Dialogs.IsOpen);
        }

        // Seçim uygulama yeniden açılınca da geçerlidir; Ayarlar'daki kutu işaretsizdir.
        using var reopened = await StartAsync();
        await reopened.OpenOnlyAccountAsync();
        await UnlockAsync(reopened, Password);
        await LeaveAsync(reopened);
        await reopened.WaitAsync(() => Row(reopened).IsLockable);
        reopened.Click("LockAccount");
        await reopened.WaitAsync(() => Row(reopened).IsLocked);
        Assert.False(reopened.Dialogs.IsOpen);

        await reopened.OpenOnlyAccountAsync();
        await UnlockAsync(reopened, Password);
        OpenSettings(reopened);
        var box = reopened.Find<CheckBox>("AsksBeforeLocking");
        Assert.False(box.IsChecked);
        box.BringIntoView();
        box.IsChecked = true;
        reopened.Settle();
        reopened.Capture("kilitleme-ayari");
        await LeaveAsync(reopened);
        await AskAsync(reopened);

        static AccountRow Row(ShellFixture shell) => Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step).Accounts.Single();

        static async Task LeaveAsync(ShellFixture shell)
        {
            shell.Click("LeaveWorkspace");
            await shell.WaitForCloseAsync();
        }

        static async Task AskAsync(ShellFixture shell)
        {
            await shell.WaitAsync(() => Row(shell).IsLockable);
            shell.Settle();
            shell.Click("LockAccount");
            await shell.WaitAsync(() => shell.Dialogs.IsOpen);
            shell.Settle();
        }
    }

    [AvaloniaFact]
    public async Task Account_and_demo_keep_separate_songs_and_settings()
    {
        using var shell = await StartAsync();
        await CreateAccountAsync(shell);
        await AddSongAsync(shell, "Hesabın Şarkısı");
        OpenSettings(shell);
        Assert.DoesNotContain("Demo verileri", shell.VisibleTexts());
        shell.Click(shell.Find<RadioButton>("LightTheme"));
        Assert.Equal(ThemeVariant.Light, shell.Window.ActualThemeVariant);
        shell.Capture("hesap-ayarlari");

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        shell.Capture("hesap-listesi");
        await shell.OpenDemoAsync();

        Assert.Equal(ThemeVariant.Dark, shell.Window.ActualThemeVariant);
        Assert.Equal(12, shell.Library.Songs.Count);
        Assert.DoesNotContain(shell.Library.Songs, song => song.Title == "Hesabın Şarkısı");
        OpenSettings(shell);
        Assert.Contains("Demo verileri", shell.VisibleTexts());
        Assert.DoesNotContain("Güvenlik", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Missing_account_folder_can_be_located()
    {
        string folder;
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            folder = shell.Host.Account!.Folder;
        }

        var moved = Path.Combine(_root, "tasinan");
        Directory.Move(folder, moved);
        using var reopened = await StartAsync();
        Assert.Contains(reopened.VisibleTexts(), text => text.StartsWith("Klasör bulunamadı.", StringComparison.Ordinal));

        reopened.Files.Folder = _root;
        reopened.Click(ButtonWith(reopened, "Yerini Göster"));
        await reopened.WaitAsync(() => reopened.Welcome.Message is not null);
        Assert.Equal("Bu klasör bir Mulip hesabı değil.", reopened.Welcome.Message);

        reopened.Files.Folder = moved;
        reopened.Click(ButtonWith(reopened, "Yerini Göster"));
        await reopened.WaitAsync(() => reopened.Welcome.Message is null);
        reopened.Click(ButtonWith(reopened, "Aç"));
        await UnlockAsync(reopened, Password);
        Assert.Equal(moved, reopened.Host.Account!.Folder);
    }

    [AvaloniaFact]
    public async Task Lost_storage_locks_the_account_and_explains()
    {
        using var shell = await StartAsync();
        await CreateAccountAsync(shell);
        var folder = shell.Host.Account!.Folder;
        File.Delete(Path.Combine(folder, "header"));
        File.Delete(Path.Combine(folder, "Recovery", "header"));

        OpenSettings(shell);
        shell.Click(shell.Find<RadioButton>("LightTheme"));
        await shell.WaitAsync(() => shell.IsWorkspaceClosed && shell.Welcome.Message is not null);

        Assert.StartsWith("Hesap klasörüne erişilemiyor.", shell.Welcome.Message);
    }

    [AvaloniaFact]
    public async Task Damaged_files_are_repaired_or_shown_with_a_counter()
    {
        string folder;
        using (var shell = await StartAsync())
        {
            await CreateAccountAsync(shell);
            await AddSongAsync(shell, "Bir");
            await AddSongAsync(shell, "İki");
            folder = shell.Host.Account!.Folder;
        }

        foreach (var file in NewestFiles(folder, "songs"))
        {
            await File.WriteAllTextAsync(file, "bozuk", TestContext.Current.CancellationToken);
        }

        using var reopened = await StartAsync();
        await reopened.OpenOnlyAccountAsync();
        await UnlockAsync(reopened, Password);
        Assert.Contains("Kütüphane dosyası okunamadı", reopened.VisibleTexts());
        Assert.Contains("Boş Kütüphaneyle Başla", reopened.VisibleTexts());
        Assert.True(reopened.Page(AppPage.Settings).HasBadge);
        OpenSettings(reopened);
        Assert.Contains(reopened.VisibleTexts(), text => text.StartsWith("Çözülmemiş sorunlar:", StringComparison.Ordinal));
        reopened.Capture("butunluk-sorunu");

        reopened.ViewModel.SelectedNavigationItem = reopened.Page(AppPage.Library);
        reopened.Click("RestorePrevious");
        await reopened.WaitAsync(() => reopened.Library.IsReady);
        Assert.Equal("Bir", Assert.Single(reopened.Library.Songs).Title);

        OpenSettings(reopened);
        reopened.ViewModel.Settings.Integrity.CheckCommand.Execute(null);
        await reopened.WaitAsync(() => !reopened.ViewModel.Settings.Integrity.CheckCommand.IsRunning);
        Assert.False(reopened.Page(AppPage.Settings).HasBadge);
        Assert.Contains("Çözülmemiş sorun yok.", reopened.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Profile_name_is_updated_everywhere()
    {
        using var shell = await StartAsync();
        await CreateAccountAsync(shell);
        OpenSettings(shell);
        shell.Find<TextBox>("ProfileName").Text = "Ada Yeni";
        shell.Click("SaveProfile");
        await shell.WaitAsync(() => shell.ViewModel.WorkspaceName == "Ada Yeni");

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        Assert.Contains("Ada Yeni", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Welcome_language_is_remembered_and_used_for_new_accounts()
    {
        using (var shell = await StartAsync())
        {
            shell.Click("SwitchLanguage");
            Assert.Contains("Welcome to Mulip", shell.VisibleTexts());
            await shell.WaitAsync(() => File.Exists(new MulipDataPaths(_root).WelcomeSettingsFile));
        }

        using var reopened = await StartAsync();
        Assert.Contains("Create New Account", reopened.VisibleTexts());
        await CreateAccountAsync(reopened);
        Assert.Contains(reopened.VisibleTexts(), text => text.StartsWith("Your library is empty", StringComparison.Ordinal));
    }

    /// <summary>Açılış ekranında seçilen dil bütün hesaplara geçer; hesabın içinde seçilen dil yalnız orada kalır (22.12.2026, 9. madde).</summary>
    [AvaloniaFact]
    public async Task Welcome_language_reaches_every_account_and_account_language_stays_inside()
    {
        using var shell = await StartAsync();
        await CreateAccountAsync(shell);
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);

        // Hesabın dili değişir; açılış ekranı Türkçe kalır.
        shell.ViewModel.Settings.Language = UiLanguage.English;
        shell.Settle();
        Assert.Equal(UiLanguage.English, shell.Get<LocalizationService>().Language);
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);
        await OpenDemo();
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);
        await shell.Host.CloseAsync();

        // Açılış ekranında İngilizce seçilince demo da hesap da İngilizce açılır.
        shell.Settle();
        shell.Click("SwitchLanguage");
        await OpenDemo();
        Assert.Equal(UiLanguage.English, shell.Get<LocalizationService>().Language);

        // Demo Türkçeye çevrilir; açılış ekranı İngilizce kalır, demo sonraki açılışta da Türkçedir.
        shell.ViewModel.Settings.Language = UiLanguage.Turkish;
        await shell.Host.CloseAsync();
        Assert.Equal(UiLanguage.English, shell.Get<LocalizationService>().Language);
        await OpenDemo();
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);
        await shell.Host.CloseAsync();

        // Hiç açılmamış olsa da hesap, açılış ekranında sonradan seçilen dille açılır.
        shell.Settle();
        shell.Click("SwitchLanguage");
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);
        await shell.OpenOnlyAccountAsync();
        await shell.WaitForLibraryAsync();
        await shell.WaitAsync(() => shell.Host.Shell is not null);
        Assert.Equal(UiLanguage.Turkish, shell.Get<LocalizationService>().Language);

        async Task OpenDemo()
        {
            await shell.Welcome.OpenDemoAsync();
            shell.Settle();
        }
    }

    private static async Task FillCreateFormAsync(ShellFixture shell)
    {
        shell.Click("CreateAccount");
        shell.Find<CheckBox>("EncryptAccount").IsChecked = true;
        shell.Find<TextBox>("AccountNameBox").Text = "Ada";
        shell.Click("ContinueCreate");
        foreach (var secret in (string[])[Password, Backup])
        {
            foreach (var box in PasswordBoxes(shell))
            {
                box.Text = secret;
            }

            shell.Click("ContinueCreate");
        }

        await shell.CompleteCreateFormAsync();
    }

    private static async Task<string> CreateAccountAsync(ShellFixture shell)
    {
        await FillCreateFormAsync(shell);
        var key = ((RecoveryKeyViewModel)shell.Welcome.Step!).Key;
        key.IsConfirmed = true;
        shell.Click("FinishCreate");
        await shell.WaitForLibraryAsync();
        return key.RecoveryKey;
    }

    private static async Task UnlockAsync(ShellFixture shell, string secret, bool expectSuccess = true)
    {
        var unlock = Assert.IsType<UnlockViewModel>(shell.Welcome.Step);
        shell.VisibleTexts();
        SecretBox(shell).Text = secret;
        shell.Click("UnlockAccount");
        if (expectSuccess)
        {
            await shell.WaitForLibraryAsync();
        }
        else
        {
            await shell.WaitAsync(() => unlock.IsIdle);
            Assert.Null(shell.Host.Shell);
        }
    }

    private static async Task AddSongAsync(ShellFixture shell, string title)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        Assert.True((await shell.Service.AddSongAsync(new Mulip.Application.Library.SongDraft(title, "", "1:00"))).Succeeded);
        await shell.WaitAsync(() => shell.Library.Songs.Any(song => song.Title == title));
    }

    private static void OpenSettings(ShellFixture shell)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        shell.Window.GetVisualDescendants().OfType<RadioButton>().Single(button => button.Name == "LightTheme").BringIntoView();
        shell.VisibleTexts();
    }

    private static TextBox SecretBox(ShellFixture shell)
    {
        shell.VisibleTexts();
        return shell.Find<TextBox>("SecretBox");
    }

    private static TextBox[] PasswordBoxes(ShellFixture shell)
    {
        shell.VisibleTexts();
        return [.. shell.Window.GetVisualDescendants().OfType<NewPasswordView>().Where(view => view.IsEffectivelyVisible)
            .SelectMany(view => view.GetVisualDescendants().OfType<TextBox>())];
    }

    private static Button ButtonWith(ShellFixture shell, string content)
    {
        shell.VisibleTexts();
        return shell.Window.GetVisualDescendants().OfType<Button>()
            .Single(button => button.IsEffectivelyVisible && Equals(button.Content, content));
    }

    private static IEnumerable<string> NewestFiles(string folder, string name) =>
        Directory.GetFiles(folder, $"{name}.*.enc", SearchOption.AllDirectories)
            .GroupBy(Path.GetFileName)
            .MaxBy(group => File.GetLastWriteTimeUtc(group.First()))!;

    private Task<ShellFixture> StartAsync() => ShellFixture.StartAsync(root: _root, keys: _keys);
}
