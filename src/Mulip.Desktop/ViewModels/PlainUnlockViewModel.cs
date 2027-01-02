using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>
/// Parolalı şifresiz hesabı açar. Parola unutulursa güvenlik sorusu sorulur; doğru cevaptan sonra yeni parola konur veya
/// parola kaldırılır (Belge 01 §3.1, Aşama 13). Parola dosyaları korumaz; bu bir uygulama kilididir.
/// </summary>
public sealed partial class PlainUnlockViewModel(
    WelcomeViewModel welcome, AccountService accounts, AccountEntry account, PlainAccountCard card, LocalizationService localization)
    : WelcomeStepViewModel
{
    public string Name => account.Name;

    public string Question => card.Question ?? "";

    /// <summary>Güvenli depo yoksa "Beni hatırla" görünmez.</summary>
    public bool CanRemember { get; } = accounts.CanRememberPassword;

    /// <inheritdoc cref="UnlockViewModel.Remembers"/>
    [ObservableProperty]
    public partial bool Remembers { get; set; } = account.RemembersPassword;

    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    [ObservableProperty]
    public partial string? PasswordError { get; private set; }

    /// <summary>"Parolamı unuttum" adımı: soru, cevap ve yeni parola.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPasswordStage))]
    public partial bool IsForgotStage { get; private set; }

    public bool IsPasswordStage => !IsForgotStage;

    [ObservableProperty]
    public partial string? Answer { get; set; } = "";

    [ObservableProperty]
    public partial string? AnswerError { get; private set; }

    /// <summary>Doğru cevaptan sonra parola tamamen kaldırılsın mı?</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SetsNewPassword))]
    public partial bool RemovesPassword { get; set; }

    public bool SetsNewPassword => !RemovesPassword;

    public NewPasswordViewModel NewPassword { get; } = new(localization);

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand), nameof(ResetCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task OpenAsync()
    {
        IsBusy = true;
        welcome.IsOpening = true;
        var opened = await accounts.OpenPlainAsync(account.Id, Password);
        if (opened.Value is { } session)
        {
            Password = "";
            await welcome.EnterAsync(session, await welcome.RememberAsync(session, account, CanRemember && Remembers));
            return;
        }

        welcome.IsOpening = false;
        IsBusy = false;
        PasswordError = localization[$"Account_{opened.Error}"];
    }

    [RelayCommand]
    private void Forgot()
    {
        (Password, PasswordError, IsForgotStage) = ("", null, true);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ResetAsync()
    {
        AnswerError = string.IsNullOrWhiteSpace(Answer) ? localization["Account_AnswerRequired"] : null;
        if ((SetsNewPassword && !NewPassword.Validate()) || AnswerError is not null)
        {
            return;
        }

        IsBusy = true;
        var newPassword = SetsNewPassword ? NewPassword.Password : null;
        var error = await accounts.ResetPlainPasswordAsync(account.Id, Answer ?? "", newPassword);
        if (error != AccountError.None)
        {
            IsBusy = false;
            AnswerError = localization[$"Account_{error}"];
            return;
        }

        welcome.IsOpening = true;
        var opened = await accounts.OpenPlainAsync(account.Id, newPassword);
        Answer = "";
        NewPassword.Clear();
        if (opened.Value is { } session)
        {
            await welcome.EnterAsync(session, localization[SetsNewPassword ? "Plain_PasswordReset" : "Plain_PasswordRemoved"]);
            return;
        }

        welcome.IsOpening = false;
        IsBusy = false;
        welcome.ShowHome();
        welcome.Message = localization[$"Account_{opened.Error}"];
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        if (IsForgotStage)
        {
            (Answer, AnswerError, IsForgotStage) = ("", null, false);
            NewPassword.Clear();
            return;
        }

        Password = "";
        welcome.ShowHome();
    }
}
