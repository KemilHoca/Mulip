using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed partial class UnlockViewModel(
    WelcomeViewModel welcome, AccountService accounts, AccountEntry account, LocalizationService localization) : WelcomeStepViewModel
{
    public string Name => account.Name;

    public CredentialViewModel Credential { get; } = new(localization);

    /// <summary>Güvenli depo yoksa "Beni hatırla" görünmez.</summary>
    public bool CanRemember { get; } = accounts.CanRememberPassword;

    /// <summary>"Beni hatırla": işaretliyse uygulama veya bilgisayar kapansa da bu hesapta parola sorulmaz (1.1.2).</summary>
    [ObservableProperty]
    public partial bool Remembers { get; set; } = account.RemembersPassword;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OpenCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task OpenAsync()
    {
        IsBusy = true;
        welcome.IsOpening = true;
        var opened = await accounts.OpenAsync(account.Id, Credential.ToCredential());
        if (opened.Value is { } session)
        {
            var notice = Credential.IsPassword ? null : localization["Unlock_AfterRecovery"];
            Credential.Clear();
            notice = await welcome.RememberAsync(session, account, CanRemember && Remembers) ?? notice;
            await welcome.EnterAsync(session, notice);
            return;
        }

        welcome.IsOpening = false;
        IsBusy = false;
        Credential.ShowError(opened.Error);
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back() => welcome.ShowHome();
}
