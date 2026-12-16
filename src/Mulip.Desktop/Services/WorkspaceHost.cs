using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Accounts;
using Mulip.Application.Import;
using Mulip.Application.Library;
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
    NotificationService notifications)
{
    private readonly Dictionary<Guid, AppPage> _lastPages = [];
    private AsyncServiceScope? _scope;
    private PreferencesService? _preferences;

    public ShellViewModel? Shell { get; private set; }

    public IAccountSession? Account { get; private set; }

    public event EventHandler? Changed;

    public event EventHandler? PreferencesChanged;

    /// <summary>Açık alanda X düğmesi tepsiye mi küçültüyor? Karşılama ekranında her zaman çıkar.</summary>
    public bool ClosesToTray => _preferences?.Current.ClosesToTray == true;

    /// <summary>Hesap klasörü kaybolduğu için hesap kilitlendi.</summary>
    public event EventHandler? StorageLost;

    public void ApplyWelcomePreferences() => Apply(welcome.Service.Current);

    public async Task OpenAsync(IWorkspace workspace)
    {
        await CloseScopeAsync();

        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<CurrentWorkspace>().Value = workspace;
        _scope = scope;

        _preferences = scope.ServiceProvider.GetRequiredService<PreferencesService>();
        await _preferences.LoadAsync();
        _preferences.Changed += OnPreferencesChanged;
        Apply(_preferences.Current);

        Account = workspace as IAccountSession;
        if (Account is not null)
        {
            Account.StorageLost += OnStorageLost;
            if (_lastPages.TryGetValue(Account.Id, out var page))
            {
                scope.ServiceProvider.GetRequiredService<NavigationService>().NavigateTo(page);
            }
        }

        // Ekranı yoktur; albüm değişikliklerini kendisi izler.
        scope.ServiceProvider.GetRequiredService<AlbumGainService>();
        Shell = scope.ServiceProvider.GetRequiredService<ShellViewModel>();
        Changed?.Invoke(this, EventArgs.Empty);

        // Kütüphane arka planda yüklenir; ekran bu sırada "yükleniyor" durumunu gösterir.
        scope.ServiceProvider.GetRequiredService<LibraryViewModel>().LoadCommand.Execute(null);
    }

    /// <summary>Demo'dan çıkar veya hesabı kilitler; ana parola bir sonraki açılışta yeniden istenir.</summary>
    public async Task CloseAsync()
    {
        var account = Account;
        await CloseScopeAsync();
        if (account is not null)
        {
            await accounts.LockAsync(account);
        }

        Apply(welcome.Service.Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Uygulama normal kapanırken: oturumu hatırla, süren kaydı bitir, anahtarı bellekten sil.</summary>
    public void ShutDown()
    {
        // Süren içe aktarma önce durdurulur; dosyaları "başarısız" değil, "bekliyor" olarak kalır.
        StopBackgroundWork();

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
    }

    private async Task CloseScopeAsync()
    {
        dialogs.CloseCurrent();
        notifications.Dismiss();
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
        theme.Apply(Avalonia.Application.Current!, preferences.Theme);
        localization.Apply(preferences.Language ?? welcome.Service.Current.Language);
    }
}
