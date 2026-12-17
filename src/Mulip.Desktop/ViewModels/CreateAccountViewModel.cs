using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Yeni parola ve tekrarı; iki alan aynı değilse veya kural sağlanmıyorsa hata gösterir.</summary>
public sealed partial class NewPasswordViewModel(LocalizationService localization) : ObservableObject
{
    [ObservableProperty]
    public partial string? Password { get; set; } = "";

    [ObservableProperty]
    public partial string? Repeated { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; private set; }

    public bool Validate()
    {
        var error = PasswordPolicy.Check(Password ?? "");
        Error = error != AccountError.None ? localization[$"Account_{error}"]
            : Password != Repeated ? localization["Create_Mismatch"]
            : null;
        return Error is null;
    }

    public void Clear() => (Password, Repeated) = ("", "");
}

public sealed partial class CreateAccountViewModel(
    WelcomeViewModel welcome,
    AccountService accounts,
    WelcomePreferences preferences,
    LocalizationService localization,
    IFilePicker files) : WelcomeStepViewModel
{
    private string? _parentFolder;

    [ObservableProperty]
    public partial string? Name { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    public NewPasswordViewModel Password { get; } = new(localization);

    public NewPasswordViewModel BackupPassword { get; } = new(localization);

    [ObservableProperty]
    public partial ThemeMode Theme { get; set; } = ThemeMode.Dark;

    public string Location => _parentFolder ?? localization["Create_DefaultLocation"];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ContinueCommand), nameof(BackCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsBusy { get; private set; }

    public bool IsIdle => !IsBusy;

    [RelayCommand]
    private async Task ChooseLocationAsync()
    {
        if (await files.PickFolderAsync(localization["Create_Location"]) is { } folder)
        {
            _parentFolder = folder;
            OnPropertyChanged(nameof(Location));
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task ContinueAsync()
    {
        NameError = string.IsNullOrWhiteSpace(Name) ? localization["Account_NameRequired"] : null;

        // Bütün alanlar birlikte sınanır; kullanıcı hataları tek seferde görür.
        if (!(Password.Validate() & BackupPassword.Validate()) || NameError is not null)
        {
            return;
        }

        IsBusy = true;
        var prepared = await accounts.PrepareAsync(
            new NewAccount(Name!, Password.Password!, BackupPassword.Password!, "")
            {
                Preferences = AppPreferences.Default with
                {
                    Theme = Theme,
                    Language = localization.Language,
                    ReduceMotion = preferences.Service.Current.ReduceMotion,
                },
            },
            _parentFolder);
        IsBusy = false;

        if (prepared.Value is { } pending)
        {
            welcome.ShowRecoveryKey(pending, Name!.Trim(), this, isRestore: false, created: () =>
            {
                Password.Clear();
                BackupPassword.Clear();
            });
        }
        else
        {
            welcome.Message = localization[$"Account_{prepared.Error}"];
        }
    }

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        Password.Clear();
        BackupPassword.Clear();
        welcome.ShowHome();
    }
}
