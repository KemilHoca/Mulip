using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Workspaces;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Karşılama ekranının ortasında sırayla görünen adımlar.</summary>
public abstract class WelcomeStepViewModel : ObservableObject;

/// <summary>Hesap açılmadan önceki ekran: hesap listesi, parola, yeni hesap ve demo girişi.</summary>
public sealed partial class WelcomeViewModel : ObservableObject
{
    private readonly AccountService _accounts;
    private readonly WorkspaceHost _host;
    private readonly WelcomePreferences _preferences;
    private readonly Func<IWorkspace> _createDemo;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private readonly IFilePicker _files;
    private readonly IAccountBackups _backups;
    private readonly BackupFlow _flow;

    public WelcomeViewModel(
        AccountService accounts,
        WorkspaceHost host,
        WelcomePreferences preferences,
        Func<IWorkspace> createDemo,
        DialogService dialogs,
        NotificationService notifications,
        LocalizationService localization,
        IFilePicker files,
        IAccountBackups backups,
        BackupFlow flow,
        AccountFlow accountFlow)
    {
        _accounts = accounts;
        _host = host;
        _preferences = preferences;
        _createDemo = createDemo;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;
        _files = files;
        _backups = backups;
        _flow = flow;
        _flow.SeparateAccountRequested += (_, backup) => ShowRestore().Use(backup);
        accountFlow.Deleted += (_, message) =>
        {
            ShowHome();
            Message = message;
        };
        _localization.LanguageChanged += (_, _) =>
        {
            (Step as WelcomeHomeViewModel)?.Refresh();
            Swatches = AccentSwatch.Presets(_localization);
            OnPropertyChanged(nameof(Swatch));
        };
        Swatches = AccentSwatch.Presets(_localization);
    }

    /// <summary>İlk okuma sürerken boştur.</summary>
    [ObservableProperty]
    public partial WelcomeStepViewModel? Step { get; private set; }

    /// <summary>Hesap açılırken parçacıklar dağılır.</summary>
    [ObservableProperty]
    public partial bool IsOpening { get; set; }

    [ObservableProperty]
    public partial string? Message { get; set; }

    public bool ReduceMotion
    {
        get => _preferences.Service.Current.ReduceMotion;
        set
        {
            if (value != ReduceMotion)
            {
                Update(current => current with { ReduceMotion = value });
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// Açılış ekranının teması (özellik turu, 22. madde). Ekran, parçacıklar ve arka plan ışığı tema ile vurgu rengine uyar;
    /// yeni hesap bu seçimle açılır.
    /// </summary>
    public bool IsLightTheme
    {
        get => _preferences.Service.Current.Theme == ThemeMode.Light;
        set
        {
            if (value != IsLightTheme)
            {
                Update(current => current with { Theme = value ? ThemeMode.Light : ThemeMode.Dark });
                OnPropertyChanged();
            }
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<AccentSwatch> Swatches { get; private set; }

    public AccentSwatch? Swatch
    {
        get => Swatches.FirstOrDefault(swatch => swatch.Color == _preferences.Service.Current.Accent);
        set
        {
            if (value is not null && value.Color != _preferences.Service.Current.Accent)
            {
                Update(current => current with { Accent = value.Color });
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Hesap oluşturmada ilerleme (0–1); parçacıklar her adımda bir parça ileri kayar.</summary>
    [ObservableProperty]
    public partial double Progress { get; private set; }

    public void RefreshProgress() => Progress = Step switch
    {
        CreateAccountViewModel create => (double)create.StageNumber / (CreateAccountViewModel.StageCount + 1),
        RecoveryKeyViewModel => 1,
        _ => 0,
    };

    partial void OnStepChanged(WelcomeStepViewModel? value) => RefreshProgress();

    /// <summary>Tercih hemen uygulanır; dosyaya yazma arkadan sürer.</summary>
    private void Update(Func<AppPreferences, AppPreferences> change)
    {
        _ = _preferences.Service.UpdateAsync(change);
        _host.ApplyWelcomePreferences();
    }

    public async Task StartAsync()
    {
        await _accounts.LoadAsync();
        if (await _accounts.TryResumeAsync() is { } session)
        {
            await _host.OpenAsync(session);
            return;
        }

        ShowStart();
        if (!_accounts.IsRegistryAvailable)
        {
            Message = _localization["Welcome_RegistryUnavailable"];
        }
    }

    /// <summary>Son kullanılan hesap varsa doğrudan parolasını sorar, yoksa seçenekleri gösterir.</summary>
    public void ShowStart()
    {
        Message = null;
        IsOpening = false;
        if (_accounts.Accounts.FirstOrDefault() is { LastOpenedAt: not null } last && AccountService.IsFolderAvailable(last))
        {
            ShowUnlock(last);
        }
        else
        {
            ShowHome();
        }
    }

    public void ReportStorageLost()
    {
        ShowHome();
        Message = _localization["Welcome_StorageLost"];
    }

    public void ShowHome()
    {
        Message = null;
        Step = new WelcomeHomeViewModel(this, _accounts, _dialogs, _localization, _files);
    }

    public void ShowUnlock(AccountEntry account)
    {
        Message = null;
        Step = new UnlockViewModel(this, _accounts, account, _localization);
    }

    public void ShowCreate()
    {
        Message = null;
        Step = new CreateAccountViewModel(this, _accounts, _preferences, _localization, _files);
    }

    public RestoreViewModel ShowRestore()
    {
        Message = null;
        var step = new RestoreViewModel(this, _accounts, _backups, _flow, _localization, _files);
        Step = step;
        return step;
    }

    /// <param name="created">Hesap oluşunca önceki adımın parolalarını siler.</param>
    public void ShowRecoveryKey(IPendingAccount pending, string accountName, WelcomeStepViewModel previous, bool isRestore, Action created)
    {
        Message = null;
        Step = new RecoveryKeyViewModel(this, _accounts, pending, accountName, previous, isRestore, created, _localization, _files);
    }

    public void Return(WelcomeStepViewModel step) => Step = step;

    public async Task EnterAsync(IAccountSession session, string? notice = null)
    {
        await _host.OpenAsync(session);
        IsOpening = false;
        if (notice is not null)
        {
            _notifications.ShowInfo(notice);
        }
    }

    public Task OpenDemoAsync() => _host.OpenAsync(_createDemo());

    [RelayCommand]
    private Task SwitchLanguageAsync()
    {
        var other = _localization.Language == UiLanguage.Turkish ? UiLanguage.English : UiLanguage.Turkish;
        var saving = _preferences.Service.UpdateAsync(current => current with { Language = other });
        _host.ApplyWelcomePreferences();
        return saving;
    }
}
