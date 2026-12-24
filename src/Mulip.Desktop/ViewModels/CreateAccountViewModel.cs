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

/// <summary>Sihirbazın adımları. Şifresiz hesapta parola, yedekleme parolası ve kurtarma anahtarı yoktur.</summary>
public enum CreateStage
{
    Name,
    Password,
    BackupPassword,

    /// <summary>Şifresiz hesap: isteğe bağlı parola ve güvenlik sorusu (Aşama 13).</summary>
    PlainLock,
    Look,
}

/// <summary>
/// Yeni hesap, adım adım (özellik turu, 11. madde): ad → ana parola → yedekleme parolası → görünüm ve konum. Her adımda yalnız
/// o adımın alanları sınanır; Geri bir önceki adıma döner. Son adımdan sonra kurtarma anahtarı gösterilir.
/// Ad adımında "Hesabı şifrele" işaretli değilse (Belge 01 §3.1; şimdilik varsayılan budur) yol şudur: ad → isteğe bağlı parola ve
/// güvenlik sorusu → görünüm ve konum; hesap kurulunca doğrudan açılır.
/// </summary>
public sealed partial class CreateAccountViewModel(
    WelcomeViewModel welcome,
    AccountService accounts,
    WelcomePreferences preferences,
    LocalizationService localization,
    IFilePicker files) : WelcomeStepViewModel
{
    private static readonly CreateStage[] EncryptedStages = [CreateStage.Name, CreateStage.Password, CreateStage.BackupPassword, CreateStage.Look];
    private static readonly CreateStage[] PlainStages = [CreateStage.Name, CreateStage.PlainLock, CreateStage.Look];

    private string? _parentFolder;

    [ObservableProperty]
    public partial string? Name { get; set; } = "";

    [ObservableProperty]
    public partial string? NameError { get; private set; }

    /// <summary>
    /// Şifreli hesaplara müzik eklenemediği sürece işaretsiz başlar, işaretlenince bunu söyleyen uyarı görünür. Şifreli müzik
    /// gelince yeniden işaretli başlayacak ve uyarı kalkacak (karar: 24.12.2026).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlain), nameof(StageCount), nameof(StageText))]
    public partial bool Encrypt { get; set; }

    public bool IsPlain => !Encrypt;

    public NewPasswordViewModel Password { get; } = new(localization);

    public NewPasswordViewModel BackupPassword { get; } = new(localization);

    public PlainLockViewModel PlainLock { get; } = new(localization, isOptional: true);

    /// <summary>Şifreli yolda adım sayısı; testler sihirbazı bu kadar adımda bitirir.</summary>
    public const int EncryptedStageCount = 4;

    private CreateStage[] Stages => Encrypt ? EncryptedStages : PlainStages;

    public int StageCount => Stages.Length;

    /// <summary>Adımın sırası; adımın türü <see cref="Current"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Current), nameof(IsNameStage), nameof(IsPasswordStage), nameof(IsBackupStage), nameof(IsPlainLockStage), nameof(IsFinalStage))]
    [NotifyPropertyChangedFor(nameof(StageNumber), nameof(StageText), nameof(StageTitle))]
    public partial int Stage { get; private set; }

    public CreateStage Current => Stages[Stage];

    public bool IsNameStage => Current == CreateStage.Name;

    public bool IsPasswordStage => Current == CreateStage.Password;

    public bool IsBackupStage => Current == CreateStage.BackupPassword;

    public bool IsPlainLockStage => Current == CreateStage.PlainLock;

    public bool IsFinalStage => Current == CreateStage.Look;

    public int StageNumber => Stage + 1;

    public string StageText => string.Format(localization.Culture, localization["Create_Stage"], StageNumber, StageCount);

    public string StageTitle => localization[Current switch
    {
        CreateStage.Name => "Create_Stage0",
        CreateStage.Password => "Create_Stage1",
        CreateStage.BackupPassword => "Create_Stage2",
        CreateStage.PlainLock => "Create_StagePlain",
        _ => "Create_Stage3",
    }];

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
        if (!IsValid(Current))
        {
            return;
        }

        if (!IsFinalStage)
        {
            Stage++;
            return;
        }

        // Önceki adımlar geri dönülüp değiştirilmiş olabilir; hepsi yeniden sınanır, sorunlu ilk adım açılır.
        if (Enumerable.Range(0, StageCount).FirstOrDefault(stage => !IsValid(Stages[stage]), -1) is var invalid and >= 0)
        {
            Stage = invalid;
            return;
        }

        var look = preferences.Service.Current;
        var chosen = AppPreferences.Default with
        {
            Theme = look.Theme,
            Accent = look.Accent,
            TintsSurfaces = look.TintsSurfaces,
            Language = localization.Language,
            ReduceMotion = preferences.Service.Current.ReduceMotion,
        };
        if (IsPlain)
        {
            await CreatePlainAsync(chosen);
            return;
        }

        IsBusy = true;
        var prepared = await accounts.PrepareAsync(new NewAccount(Name!, Password.Password!, BackupPassword.Password!, "") { Preferences = chosen }, _parentFolder);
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

    /// <summary>Şifresiz hesabın kurtarma anahtarı yoktur; kurulunca doğrudan açılır.</summary>
    private async Task CreatePlainAsync(AppPreferences chosen)
    {
        if (PlainLock.Validate() is not { } plainLock)
        {
            Stage = Array.IndexOf(Stages, CreateStage.PlainLock);
            return;
        }

        IsBusy = true;
        welcome.IsOpening = true;
        var created = await accounts.CreatePlainAsync(new NewPlainAccount(Name!.Trim(), plainLock) { Preferences = chosen }, _parentFolder);
        PlainLock.Clear();
        if (created.Value is { } account)
        {
            await welcome.EnterAsync(account);
            return;
        }

        welcome.IsOpening = false;
        IsBusy = false;
        welcome.Message = localization[$"Account_{created.Error}"];
    }

    private bool IsValid(CreateStage stage)
    {
        switch (stage)
        {
            case CreateStage.Name:
                NameError = string.IsNullOrWhiteSpace(Name) ? localization["Account_NameRequired"] : null;
                return NameError is null;
            case CreateStage.Password:
                return Password.Validate();
            case CreateStage.BackupPassword:
                return BackupPassword.Validate();
            case CreateStage.PlainLock:
                return PlainLock.Validate() is not null;
            default:
                return true;
        }
    }

    partial void OnStageChanged(int value) => welcome.RefreshProgress();

    /// <summary>Yol değişince öbür yolun girilmiş parolaları bellekte bırakılmaz.</summary>
    partial void OnEncryptChanged(bool value)
    {
        Password.Clear();
        BackupPassword.Clear();
        PlainLock.Clear();
        welcome.RefreshProgress();
    }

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
        PlainLock.Clear();
        welcome.ShowHome();
    }
}
