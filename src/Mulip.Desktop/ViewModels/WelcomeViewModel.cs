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
    private readonly BackupService _backups;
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
        BackupService backups,
        BackupFlow flow,
        AccountFlow accountFlow,
        ThemeService theme)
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
        Look = new AppearanceViewModel(preferences.Service, preferences, localization, theme);
        preferences.Service.Changed += (_, _) =>
        {
            // Özel renk paleti tercihi kendisi yazar; ekran hemen o renge geçer.
            _host.ApplyWelcomePreferences();
            OnPropertyChanged(nameof(Swatch));
        };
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

    /// <summary>Alttaki düğmeyle açılan renk paleti.</summary>
    public AppearanceViewModel Look { get; }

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
        CreateAccountViewModel create => (double)create.StageNumber / (create.StageCount + (create.IsPlain ? 0 : 1)),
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

    /// <summary>
    /// Açılışta hesap listesi her zaman gösterilir (Belge 01 §3.1, Aşama 13): bilgisayarda birden çok hesap olabilir ve
    /// hangisinin açılacağını kullanıcı seçer. Uygulama normal kapatıldıysa seçilen şifreli hesap parola sorulmadan açılır.
    /// </summary>
    public async Task StartAsync()
    {
        await _accounts.LoadAsync();
        IsOpening = false;
        ShowHome();
        if (!_accounts.IsRegistryAvailable)
        {
            Message = _localization["Welcome_RegistryUnavailable"];
        }
    }

    /// <summary>
    /// Hesaptan çıkılınca, hesap kilitlenince veya demo'dan çıkılınca hesap listesi gösterilir (karar: 21.12.2026); kullanıcı başka bir
    /// hesaba da geçmek isteyebilir.
    /// </summary>
    public void ShowStart()
    {
        IsOpening = false;
        ShowHome();
    }

    /// <summary>
    /// Listeden seçilen hesabı açar. Hatırlanan hesap ("Beni hatırla") ve uygulama normal kapatıldıysa şifreli hesap parola
    /// sorulmadan açılır; değilse parola istenir. Parolasız şifresiz hesap doğrudan, parolalı olanı kilit ekranıyla açılır.
    /// </summary>
    public async Task OpenAccountAsync(AccountEntry account)
    {
        Message = null;
        if (account.IsEncrypted)
        {
            IsOpening = true;
            if (await _accounts.TryResumeAsync(account.Id) is { } session)
            {
                await EnterAsync(session);
                return;
            }

            IsOpening = false;
            ShowUnlock(account);
            return;
        }

        var (error, card) = await _accounts.ReadPlainAsync(account.Id);
        if (card is null)
        {
            Message = _localization[$"Account_{error}"];
            return;
        }

        if (card.HasPassword)
        {
            IsOpening = true;
            if (await _accounts.TryResumePlainAsync(account.Id) is { } remembered)
            {
                await EnterAsync(remembered);
                return;
            }

            IsOpening = false;
            Step = new PlainUnlockViewModel(this, _accounts, account, card, _localization);
            return;
        }

        IsOpening = true;
        var opened = await _accounts.OpenPlainAsync(account.Id, password: null);
        if (opened.Value is { } plain)
        {
            await EnterAsync(plain);
            return;
        }

        IsOpening = false;
        Message = _localization[$"Account_{opened.Error}"];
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

    public async Task EnterAsync(IAccount session, string? notice = null)
    {
        await _host.OpenAsync(session);
        IsOpening = false;
        if (notice is not null)
        {
            _notifications.ShowInfo(notice);
        }
    }

    /// <summary>Parola ekranındaki "Beni hatırla" seçimini uygular.</summary>
    /// <returns>Uygulanamadıysa gösterilecek mesaj.</returns>
    public async Task<string?> RememberAsync(IAccount session, AccountEntry account, bool remembers) =>
        (!remembers && !account.RemembersPassword) || await _accounts.SetPasswordRememberedAsync(session, remembers)
            ? null
            : _localization[remembers ? "Remember_Failed" : "Remember_NotForgotten"];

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
