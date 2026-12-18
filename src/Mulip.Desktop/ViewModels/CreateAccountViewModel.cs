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

/// <summary>
/// Yeni hesap, adım adım (özellik turu, 11. madde): ad → ana parola → yedekleme parolası → görünüm ve konum. Her adımda yalnız
/// o adımın alanları sınanır; Geri bir önceki adıma döner. Son adımdan sonra kurtarma anahtarı gösterilir.
/// </summary>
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

    public const int StageCount = 4;

    /// <summary>0: ad, 1: ana parola, 2: yedekleme parolası, 3: görünüm ve konum.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameStage), nameof(IsPasswordStage), nameof(IsBackupStage), nameof(IsFinalStage))]
    [NotifyPropertyChangedFor(nameof(StageNumber), nameof(StageText), nameof(StageTitle))]
    public partial int Stage { get; private set; }

    public bool IsNameStage => Stage == 0;

    public bool IsPasswordStage => Stage == 1;

    public bool IsBackupStage => Stage == 2;

    public bool IsFinalStage => Stage == StageCount - 1;

    public int StageNumber => Stage + 1;

    public string StageText => string.Format(localization.Culture, localization["Create_Stage"], StageNumber, StageCount);

    public string StageTitle => localization[$"Create_Stage{Stage}"];

    /// <summary>Görünüm adımı açılış ekranının seçimini gösterir ve değiştirir; yeni hesap bu seçimle açılır.</summary>
    public WelcomeViewModel Welcome => welcome;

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
        if (!IsValid(Stage))
        {
            return;
        }

        if (!IsFinalStage)
        {
            Stage++;
            return;
        }

        // Önceki adımlar geri dönülüp değiştirilmiş olabilir; hepsi yeniden sınanır, sorunlu ilk adım açılır.
        if (Enumerable.Range(0, StageCount).FirstOrDefault(stage => !IsValid(stage), -1) is var invalid and >= 0)
        {
            Stage = invalid;
            return;
        }

        IsBusy = true;
        var look = preferences.Service.Current;
        var prepared = await accounts.PrepareAsync(
            new NewAccount(Name!, Password.Password!, BackupPassword.Password!, "")
            {
                Preferences = AppPreferences.Default with
                {
                    Theme = look.Theme,
                    Accent = look.Accent,
                    TintsSurfaces = look.TintsSurfaces,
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

    private bool IsValid(int stage)
    {
        switch (stage)
        {
            case 0:
                NameError = string.IsNullOrWhiteSpace(Name) ? localization["Account_NameRequired"] : null;
                return NameError is null;
            case 1:
                return Password.Validate();
            case 2:
                return BackupPassword.Validate();
            default:
                return true;
        }
    }

    partial void OnStageChanged(int value) => welcome.RefreshProgress();

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private void Back()
    {
        if (Stage > 0)
        {
            Stage--;
            return;
        }

        Password.Clear();
        BackupPassword.Clear();
        welcome.ShowHome();
    }
}
