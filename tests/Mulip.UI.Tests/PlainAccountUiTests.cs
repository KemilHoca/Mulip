using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>Şifresiz hesabın ekranları (Belge 01 §3.1, Aşama 13): sihirbaz, liste, kilit ekranı ve Ayarlar.</summary>
public sealed class PlainAccountUiTests : IDisposable
{
    private const string Password = "uygulama parolası";

    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly FakeSecureKeyStore _keys = new();

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Unencrypted_account_is_chosen_and_opens_without_a_recovery_key()
    {
        using var shell = await StartAsync();
        shell.Welcome.Look.CodeText = "#C04080";
        shell.Welcome.Look.SaveAccentCommand.Execute(null);
        shell.Click("CreateAccount");
        shell.Find<TextBox>("AccountNameBox").Text = "Ada";
        var create = Assert.IsType<CreateAccountViewModel>(shell.Welcome.Step);

        // Şifreli hesap önerilir; asıl dosyaların silinmemesi gerektiği baştan yazar (Belge 03 §5).
        Assert.True(create.Encrypt);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Eklediğiniz müzik ve videoların asıl dosyalarını silmeyin", StringComparison.Ordinal));
        Assert.False(shell.Find<StackPanel>("PlainNote").IsEffectivelyVisible);
        Assert.Equal("Adım 1 / 4", create.StageText);
        shell.Capture("yeni-hesap-sifreli");

        shell.Find<CheckBox>("EncryptAccount").IsChecked = false;
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Bu hesap şifrelenmez", StringComparison.Ordinal));
        Assert.False(shell.Find<Border>("EncryptNote").IsEffectivelyVisible);
        Assert.Equal("Adım 1 / 3", create.StageText);
        shell.Capture("yeni-hesap-sifresiz");

        shell.Click("ContinueCreate");
        Assert.True(create.IsPlainLockStage);
        Assert.Contains("Parola (isteğe bağlı)", shell.VisibleTexts());
        shell.Click("ContinueCreate");
        Assert.True(create.IsFinalStage);
        shell.Click("ContinueCreate");
        await shell.WaitForLibraryAsync();

        // Kurtarma anahtarı ekranı yoktur; hesap doğrudan açılır ve müzik eklenebilir.
        var account = Assert.IsAssignableFrom<IPlainAccount>(shell.Host.Account);
        Assert.False(account.HasPassword);
        Assert.NotNull(account.Media);
        Assert.Equal("Hesaptan çık", shell.ViewModel.LeaveText);

        // Açılış ekranında seçilen ve kaydedilen renk yeni hesapta da vardır.
        Assert.Equal("#C04080", shell.ViewModel.Settings.Appearance.Accent);
        Assert.Equal("#C04080", shell.ViewModel.Settings.Appearance.SavedSwatches.Single().Color);

        // Fotoğraf yokken baş harf, konunca hesap açılmadan listede fotoğraf görünür.
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        Assert.Equal("A", Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step).Accounts.Single().Initial);
        await shell.OpenOnlyAccountAsync();
        await shell.WaitForLibraryAsync();
        var photo = Guid.NewGuid();
        shell.Host.Account!.Artwork.Save(photo, SamplePhoto());
        Assert.Equal(AccountError.None, await shell.Host.Account.SetPhotoAsync(photo));

        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        var home = Assert.IsType<WelcomeHomeViewModel>(shell.Welcome.Step);
        await shell.WaitAsync(() => home.Accounts.Single().HasPhoto);
        await shell.WaitAsync(() => shell.Find<Panel>("AccountAvatar").GetVisualDescendants().OfType<ArtworkView>().Single().HasImage);
        Assert.True(shell.Find<StackPanel>("PlainBadge").IsEffectivelyVisible);
        Assert.Contains("Şifresiz", shell.VisibleTexts());
        Assert.False(shell.Find<Button>("LockAccount").IsVisible);
        shell.Capture("sifresiz-liste");

        // Parolasız şifresiz hesap listeden doğrudan açılır.
        await shell.OpenOnlyAccountAsync();
        await shell.WaitForLibraryAsync();
        Assert.Equal("Ada", shell.Host.Account!.Profile.Name);
    }

    [AvaloniaFact]
    public async Task Password_is_asked_and_forgotten_password_is_reset_with_the_answer()
    {
        using (var shell = await StartAsync())
        {
            await CreatePlainAsync(shell, withPassword: true);
            Assert.Equal("Hesaptan çık", shell.ViewModel.LeaveText);
            shell.ExitNormally();
        }

        using var reopened = await StartAsync();
        await reopened.OpenOnlyAccountAsync();
        var unlock = Assert.IsType<PlainUnlockViewModel>(reopened.Welcome.Step);
        Assert.True(reopened.Find<CheckBox>("RememberPlainPassword").IsEffectivelyVisible);
        reopened.Capture("hatirla-sifresiz");
        reopened.Find<TextBox>("PlainUnlockPassword").Text = "yanlış parola";
        reopened.Click("UnlockPlainAccount");
        await reopened.WaitAsync(() => unlock.PasswordError is not null);
        Assert.Null(reopened.Host.Shell);

        reopened.Click("ForgotPlainPassword");
        Assert.Contains("İlk okulum?", reopened.VisibleTexts());
        reopened.Find<TextBox>("PlainResetAnswer").Text = "yanlış";
        foreach (var box in PasswordBoxes(reopened))
        {
            box.Text = "yeni parola 12";
        }

        reopened.Click("ResetPlainPassword");
        await reopened.WaitAsync(() => unlock.AnswerError is not null);
        Assert.Contains("Cevap yanlış. Yeniden deneyin.", reopened.VisibleTexts());
        reopened.Capture("sifresiz-unuttum");

        reopened.Find<TextBox>("PlainResetAnswer").Text = " ışıklı kent ";
        reopened.Click("ResetPlainPassword");
        await reopened.WaitForLibraryAsync();
        Assert.Equal(AccountError.None, await ((IPlainAccount)reopened.Host.Account!).VerifyAsync("yeni parola 12"));
    }

    [AvaloniaFact]
    public async Task Settings_show_plain_sections_and_hide_encrypted_ones()
    {
        using var shell = await StartAsync();
        await CreatePlainAsync(shell, withPassword: false);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();

        var settings = shell.ViewModel.Settings.Account;
        Assert.True(settings.IsPlain);
        Assert.False(settings.IsEncrypted);
        Assert.True(shell.Find<Border>("PlainSecuritySettings").IsVisible);
        Assert.False(shell.Find<Button>("ChangeBackupPassword").IsEffectivelyVisible);
        Assert.False(shell.Find<Button>("RenewRecoveryKey").IsEffectivelyVisible);
        Assert.False(shell.Find<Button>("RenewMasterKey").IsEffectivelyVisible);
        Assert.Contains("Bu hesap şifresiz", shell.VisibleTexts());

        // Parola koy: soru ve cevap zorunludur.
        settings.SetPlainPasswordCommand.Execute(null);
        var dialog = Assert.IsType<PlainPasswordViewModel>(shell.Dialogs.Current);
        (dialog.Lock.Password.Password, dialog.Lock.Password.Repeated) = (Password, Password);
        shell.Click("ApplyPlainPassword");
        Assert.NotNull(dialog.Lock.QuestionError);
        (dialog.Lock.Question, dialog.Lock.Answer) = ("Soru?", "cevap");
        shell.Click("ApplyPlainPassword");
        await shell.WaitAsync(() => shell.Dialogs.Current is null);
        Assert.True(settings.HasPlainPassword);
        Assert.Equal("Hesaptan çık", shell.ViewModel.LeaveText);

        // Yedek kutusunda parola yerine uyarı görünür.
        settings.BackUpCommand.Execute(null);
        var backup = Assert.IsType<BackupDialogViewModel>(shell.Dialogs.Current);
        Assert.True(backup.IsPlain);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Şifresiz hesabın yedeği parolasızdır", StringComparison.Ordinal));
        Assert.True(shell.Find<Border>("PlainBackupWarning").IsEffectivelyVisible);
        Assert.False(shell.Find<TextBox>("BackupSecret").IsEffectivelyVisible);
        shell.Capture("sifresiz-yedek");
        backup.CancelCommand.Execute(null);
    }

    /// <summary>Hesap ve Güvenlik kartları renk listesini aşağı iter; seçili rengi göstermek için sayfa kaymamalı (1.1.1, 16. madde).</summary>
    [AvaloniaFact]
    public async Task Settings_open_at_the_top()
    {
        using var shell = await StartAsync();
        await CreatePlainAsync(shell, withPassword: false);
        shell.Window.Height = 600;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        for (var frame = 0; frame < 10; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Avalonia.Headless.AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            shell.Settle();
        }

        Assert.Equal(0, shell.Find<ScrollViewer>("Scroller").Offset.Y);
    }

    [AvaloniaFact]
    public async Task Encrypted_backup_is_not_offered_for_merging_into_a_plain_account()
    {
        using var shell = await StartAsync();
        await CreatePlainAsync(shell, withPassword: false);
        var account = shell.Host.Account!;
        var dialog = new RestoreDialogViewModel(account, shell.Get<BackupService>(), shell.Get<LocalizationService>(), shell.Files);

        dialog.Source.Use(new FakeBackup(account.Id, IsEncrypted: true));

        Assert.True(dialog.IsOtherKind);
        Assert.False(dialog.IsSameAccount);
        Assert.False(dialog.IsMerge);
        Assert.Equal(
            Mulip.Application.Backup.BackupError.DifferentKind,
            (await shell.Get<BackupService>().PrepareMergeAsync(account, dialog.Source.Backup!, TestContext.Current.CancellationToken)).Error);

        // Vazgeçilen kutu yedeği kapatır.
        dialog.CancelCommand.Execute(null);
        dialog.Dispose();
    }

    private static byte[] SamplePhoto()
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(96, 96));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.FillRectangle(Brushes.Orange, new Rect(0, 0, 96, 96));
            context.DrawEllipse(Brushes.White, null, new Point(48, 48), 24, 24);
        }

        using var stream = new MemoryStream();
        bitmap.Save(stream, PngBitmapEncoderOptions.Default);
        return stream.ToArray();
    }

    private static async Task CreatePlainAsync(ShellFixture shell, bool withPassword)
    {
        shell.Click("CreateAccount");
        shell.Find<TextBox>("AccountNameBox").Text = "Ada";
        shell.Find<CheckBox>("EncryptAccount").IsChecked = false;
        shell.Click("ContinueCreate");
        if (withPassword)
        {
            shell.Find<CheckBox>("PlainUsesPassword").IsChecked = true;
            foreach (var box in PasswordBoxes(shell))
            {
                box.Text = Password;
            }

            shell.Find<TextBox>("PlainQuestion").Text = "İlk okulum?";
            shell.Find<TextBox>("PlainAnswer").Text = "Işıklı Kent";
        }

        shell.Click("ContinueCreate");
        shell.Click("ContinueCreate");
        await shell.WaitForLibraryAsync();
    }

    private static TextBox[] PasswordBoxes(ShellFixture shell)
    {
        shell.VisibleTexts();
        return [.. shell.Window.GetVisualDescendants().OfType<NewPasswordView>().Where(view => view.IsEffectivelyVisible)
            .SelectMany(view => view.GetVisualDescendants().OfType<TextBox>())];
    }

    private Task<ShellFixture> StartAsync() => ShellFixture.StartAsync(root: _root, keys: _keys);

    private sealed record FakeBackup(Guid AccountId, bool IsEncrypted) : Mulip.Application.Backup.IBackupFile
    {
        public string AccountName => "Ada";

        public DateTimeOffset CreatedAt => DateTimeOffset.UtcNow;

        public long Size => 1;

        public void Dispose()
        {
        }
    }
}
