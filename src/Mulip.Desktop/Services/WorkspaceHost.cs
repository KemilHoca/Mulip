using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Accounts;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Notifications;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Preferences;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.Desktop.Services;

/// <summary>Açık çalışma alanını DI kapsamına tanıtır. Kapsam dışında değer taşımaz.</summary>
public sealed class CurrentWorkspace
{
    private IWorkspace? _value;

    public IWorkspace Value
    {
        get => _value ?? throw new InvalidOperationException("Açık çalışma alanı yok.");
        set => _value = value;
    }
}

/// <summary>Hesap açılmadan önceki ekranın tercihleri (dil ve hareket).</summary>
public sealed class WelcomePreferences(PreferencesService service)
{
    public PreferencesService Service { get; } = service;
}

/// <summary>
/// Demo veya bir hesabı açar ve kapatır. Her açılış ayrı bir DI kapsamıdır; kapanınca kütüphane, ekranlar ve
/// anahtar birlikte bırakılır, böylece bir hesabın verisi diğerine taşınamaz.
/// </summary>
public sealed class WorkspaceHost(
    IServiceScopeFactory scopes,
    AccountService accounts,
    WelcomePreferences welcome,
    ThemeService theme,
    LocalizationService localization,
    DialogService dialogs,
    NotificationService notifications,
    WindowPlacementService window)
{
    private readonly Dictionary<Guid, AppPage> _lastPages = [];
    private AsyncServiceScope? _scope;
    private PreferencesService? _preferences;
    private IAccount? _locked;
    private bool _isShuttingDown;

    public ShellViewModel? Shell { get; private set; }

    public IAccount? Account { get; private set; }

    /// <summary>Hesap kilitliyken süren iş (yedekleme, birleştirme); yoksa <c>null</c>.</summary>
    public LockedOperationViewModel? Operation { get; private set; }

    public event EventHandler? Changed;

    public event EventHandler? PreferencesChanged;

    /// <summary>Kullanıcı bilgi bildirimlerini görmek istiyor mu?</summary>
    public bool ShowsInfoNotices => _preferences?.Current.ShowsInfoNotices == true;

    /// <summary>Açık alanda X düğmesi tepsiye mi küçültüyor? Karşılama ekranında her zaman çıkar.</summary>
    public bool ClosesToTray => _preferences?.Current.ClosesToTray == true;

    /// <summary>Hesap klasörü kaybolduğu için hesap kilitlendi.</summary>
    public event EventHandler? StorageLost;

    /// <summary>Açılış ekranının görünümü; bir alan açıksa veya açılıyorsa onun görünümüne karışılmaz.</summary>
    public void ApplyWelcomePreferences()
    {
        if (_scope is null)
        {
            Apply(welcome.Service.Current);
        }
    }

    public async Task OpenAsync(IWorkspace workspace)
    {
        try
        {
            await OpenScopeAsync(workspace);
        }
        catch (ObjectDisposedException) when (_isShuttingDown)
        {
            // Uygulama, hesap açılırken kapandı (ör. yedek biter bitmez). Ekran kurulmaz; hesabın anahtarı bellekten silinir.
            if (workspace is IAccount account)
            {
                await account.DisposeAsync();
            }
        }
    }

    private async Task OpenScopeAsync(IWorkspace workspace)
    {
        await CloseScopeAsync();
        ObjectDisposedException.ThrowIf(_isShuttingDown, this);

        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentWorkspace>().Value = workspace;
        _scope = scope;

        _preferences = scope.ServiceProvider.GetRequiredService<PreferencesService>();
        await _preferences.LoadAsync();
        await ShareSavedAccentsAsync(_preferences);
        await FollowWelcomeLanguageAsync(_preferences);
        _preferences.Changed += OnPreferencesChanged;
        Apply(_preferences.Current);
        notifications.Use(scope.ServiceProvider.GetRequiredService<NotificationLog>(), _preferences);
        var wasFullScreen = await window.OpenAsync(workspace.Documents);

        Account = workspace as IAccount;
        if (Account is not null)
        {
            Account.StorageLost += OnStorageLost;
            if (_lastPages.TryGetValue(Account.Id, out var page))
            {
                scope.ServiceProvider.GetRequiredService<NavigationService>().StartAt(page);
            }
        }

        // Ekranı yoktur; albüm değişikliklerini kendisi izler.
        scope.ServiceProvider.GetRequiredService<AlbumGainService>();
        Shell = scope.ServiceProvider.GetRequiredService<ShellViewModel>();
        Changed?.Invoke(this, EventArgs.Empty);

        // Kütüphane arka planda yüklenir; ekran bu sırada "yükleniyor" durumunu gösterir.
        var loading = scope.ServiceProvider.GetRequiredService<LibraryViewModel>().LoadCommand;
        loading.Execute(null);
        if (wasFullScreen && loading.ExecutionTask is { } task)
        {
            _ = RestoreFullScreenAsync(task, Shell);
        }
    }

    /// <summary>
    /// Kaydedilen renkler bu bilgisayarda ortaktır. Hesabın kendi tercihlerinde duranlar ortak listeye taşınır; yer kalmadıysa hesapta bekler.
    /// </summary>
    private async Task ShareSavedAccentsAsync(PreferencesService account)
    {
        if (account.Current.SavedAccents is not { Count: > 0 } own)
        {
            return;
        }

        await welcome.Service.UpdateAsync(current => current with { SavedAccents = [.. current.SavedAccents, .. own] });
        if (welcome.Service.Problem == PreferencesProblem.None)
        {
            var shared = welcome.Service.Current.SavedAccents;
            await account.UpdateAsync(current => current with { SavedAccents = [.. own.Where(color => !shared.Contains(color))] });
        }
    }

    /// <summary>
    /// Açılış ekranında seçilen dil bütün hesaplara geçer (karar: 22.12.2026). Hesabın içinden sonradan seçilen dil yalnız o
    /// hesapta kalır: hangisi daha yeniyse o geçerlidir. Açılış ekranında hiç dil seçilmediyse hesabın dili değişmez.
    /// </summary>
    private async Task FollowWelcomeLanguageAsync(PreferencesService account)
    {
        if (welcome.Service.Current.Language is { } language && ChosenAt(welcome.Service) is { } chosen
            && !(ChosenAt(account) >= chosen))
        {
            await account.UpdateAsync(current => current with { Language = language });
        }

        static DateTimeOffset? ChosenAt(PreferencesService preferences) =>
            preferences.Current.ChangedAt?.TryGetValue(nameof(AppPreferences.Language), out var time) == true ? time : null;
    }

    private async Task RestoreFullScreenAsync(Task loading, ShellViewModel shell)
    {
        // Yükleme hatasını komutun kendisi bildirir; burada yalnız bitmesi beklenir.
        await loading.ConfigureAwait(ConfigureAwaitOptions.ContinueOnCapturedContext | ConfigureAwaitOptions.SuppressThrowing);
        if (loading.IsCompletedSuccessfully && Shell == shell && shell.Player.EnterFullScreenCommand.CanExecute(null))
        {
            shell.Player.EnterFullScreenCommand.Execute(null);
        }
    }

    /// <summary>Demo'dan çıkar veya hesabı kapatır.</summary>
    /// <param name="staysUnlocked">Çıkış düğmesi: Mulip açık kaldıkça hesap yeniden açılırken parola sorulmaz. Değilse hesap kilitlenir.</param>
    public async Task CloseAsync(bool staysUnlocked = false)
    {
        var account = Account;
        try
        {
            await CloseScopeAsync();
        }
        finally
        {
            // Kapanan ekranlardan biri hata verse de hesap kapanır.
            if (account is not null)
            {
                await (staysUnlocked ? accounts.SignOutAsync(account) : accounts.LockAsync(account));
            }

            Apply(welcome.Service.Current);
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Kütüphaneyi ve oynatıcıyı kapatır, işi yalnız başına çalıştırır ve hesabı yeniden açar. Anahtar bu sırada bellekte
    /// kaldığı için parola yeniden sorulmaz.
    /// </summary>
    /// <param name="session">Kilidi açılmış ama ekranı kurulmamış hesap; boşsa açık hesap.</param>
    public Task RunLockedAsync(LockedOperationViewModel operation, Func<IAccount, Task> run, IAccount? session = null) =>
        RunAndReplaceAsync(
            operation,
            async account =>
            {
                await run(account);
                return account;
            },
            session);

    /// <summary><see cref="RunLockedAsync"/> gibidir; iş, hesabın oturumunu değiştirebilir veya hesabı silebilir.</summary>
    /// <param name="run">Açılacak oturumu verir; hesap silindiyse <c>null</c> ve karşılama ekranına dönülür.</param>
    public async Task RunAndReplaceAsync(
        LockedOperationViewModel operation, Func<IAccount, Task<IAccount?>> run, IAccount? session = null)
    {
        if ((session ?? Account) is not { } account || Operation is not null)
        {
            return;
        }

        StopBackgroundWork();
        if (_scope is { } scope)
        {
            await scope.ServiceProvider.GetRequiredService<IntegrityService>().StopAsync();
        }

        await CloseScopeAsync();
        var isLost = false;
        IAccount? result = account;
        account.StorageLost += OnLost;
        (Operation, _locked) = (operation, account);
        Changed?.Invoke(this, EventArgs.Empty);
        try
        {
            result = await run(account);
        }
        finally
        {
            account.StorageLost -= OnLost;
            (Operation, _locked) = (null, null);
            if (_isShuttingDown)
            {
                // Hesap kapatıldı; yeniden açılmaz.
            }
            else if (result is null)
            {
                _lastPages.Remove(account.Id);
                Apply(welcome.Service.Current);
                Changed?.Invoke(this, EventArgs.Empty);
            }
            else if ((isLost && result == account) || !Directory.Exists(result.Folder))
            {
                // Harici disk çıkarıldı: boş bir kütüphane gösterilmez, hesap kilitlenir (Belge 03 §18).
                await accounts.LockAsync(result);
                Apply(welcome.Service.Current);
                Changed?.Invoke(this, EventArgs.Empty);
                StorageLost?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                await OpenAsync(result);
                if (!_isShuttingDown)
                {
                    await accounts.RememberAsync(result);
                }
            }
        }

        void OnLost(object? sender, EventArgs e) => isLost = true;
    }

    /// <summary>Uygulama normal kapanırken: oturumu hatırla, süren kaydı bitir, anahtarı bellekten sil.</summary>
    public void ShutDown()
    {
        _isShuttingDown = true;
        if (Operation is { } operation && _locked is { } locked)
        {
            // Süren iş durur ve artıklarını siler; hesap ya eski ya yeni hâliyle kalır.
            operation.Cancel();
            operation.Work.ContinueWith(_ => { }, TaskScheduler.Default).Wait(TimeSpan.FromSeconds(30));
            locked.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
            return;
        }

        // Süren içe aktarma önce durdurulur; dosyaları "başarısız" değil, "bekliyor" olarak kalır.
        StopBackgroundWork();

        window.CloseAsync(Shell?.Player.IsFullScreen == true).Wait(TimeSpan.FromSeconds(5));

        // Konum ve kuyruk, hesabın anahtarı silinmeden önce kaydedilir.
        _scope?.ServiceProvider.GetRequiredService<PlaybackService>().DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));

        if (Account is { } account)
        {
            account.RememberForNextStart();
            account.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(5));
        }
    }

    public void StopBackgroundWork()
    {
        _scope?.ServiceProvider.GetRequiredService<ImportService>().Dispose();
        _scope?.ServiceProvider.GetRequiredService<VideoImportService>().Dispose();
        _scope?.ServiceProvider.GetRequiredService<AlbumGainService>().Stop();
        _scope?.ServiceProvider.GetRequiredService<MusicExportService>().Stop();
    }

    private async Task CloseScopeAsync()
    {
        dialogs.CloseCurrent();
        notifications.Dismiss();
        notifications.Use(null, null);
        await window.CloseAsync(Shell?.Player.IsFullScreen == true);
        if (Account is { } account)
        {
            account.StorageLost -= OnStorageLost;
            if (_scope is { } accountScope)
            {
                _lastPages[account.Id] = accountScope.ServiceProvider.GetRequiredService<NavigationService>().MenuPage;
            }
        }

        if (_preferences is not null)
        {
            _preferences.Changed -= OnPreferencesChanged;
        }

        var scope = _scope;
        (_scope, _preferences, Shell, Account) = (null, null, null, null);
        if (scope is not null)
        {
            await scope.Value.DisposeAsync();
            ArtworkView.ClearCache();
        }
    }

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        Apply(((PreferencesService)sender!).Current);
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnStorageLost(object? sender, EventArgs e) => Dispatcher.UIThread.Post(async () =>
    {
        if (ReferenceEquals(sender, Account))
        {
            await CloseAsync();
            StorageLost?.Invoke(this, EventArgs.Empty);
        }
    });

    private void Apply(AppPreferences preferences)
    {
        theme.Apply(Avalonia.Application.Current!, preferences);
        localization.Apply(preferences.Language ?? welcome.Service.Current.Language);
    }
}
