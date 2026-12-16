using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Accounts;
using Mulip.Application.Demo;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Application.Security;
using Mulip.Application.Workspaces;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Demo;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Platform;

namespace Mulip.Desktop.Composition;

/// <summary>
/// Composition root: sözleşmelerin (ör. <see cref="ILibraryRepository"/>) hangi somut sınıfla
/// çalışacağı yalnız burada belirlenir.
/// </summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddMulip(
        this IServiceCollection services, MulipDataPaths paths, CultureInfo systemCulture)
    {
        // Uygulama boyunca tek: hesaplar, dil, pencere.
        services.AddSingleton(paths);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(_ => PlatformServices.CreateSecureKeyStore(paths.DeviceDirectory));
        services.AddSingleton(_ => PlatformServices.CreateBootIdentity());
        services.AddSingleton<IAccountVaults, AccountVaults>();
        services.AddSingleton<IAccountRegistry, JsonAccountRegistry>();
        services.AddSingleton<AccountService>();
        services.AddSingleton(_ => new WelcomePreferences(
            new PreferencesService(new JsonPreferencesStore(paths.WelcomeSettingsFile))));
        services.AddSingleton(_ => FfmpegLocation.Find(AppContext.BaseDirectory));
        services.AddSingleton<IMediaToolchain>(provider => provider.GetRequiredService<FfmpegLocation>());
        services.AddSingleton<FfmpegRunner>();
        services.AddSingleton<IMediaReader, MediaReader>();
        services.AddSingleton<IAudioConverter, AudioConverter>();
        services.AddSingleton<ILoudnessAnalyzer, LoudnessAnalyzer>();
        services.AddSingleton<IArtworkProcessor, ArtworkProcessor>();
        services.AddSingleton<IVideoConverter, VideoConverter>();
        services.AddSingleton<ImportScanner>();
        services.AddSingleton<Func<IWorkspace>>(_ => () => new DemoWorkspace(paths));

        services.AddSingleton(new LocalizationService(systemCulture));
        services.AddSingleton<ThemeService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<NotificationService>();
        services.AddSingleton<IFilePicker, FilePicker>();
        services.AddSingleton<WorkspaceHost>();
        services.AddSingleton<WelcomeViewModel>();
        services.AddSingleton<MainViewModel>();

        // Açılan her çalışma alanı için yeniden kurulur, kapanınca bırakılır.
        services.AddScoped<CurrentWorkspace>();
        services.AddScoped<IWorkspace>(provider => new ScopedWorkspace(provider.GetRequiredService<CurrentWorkspace>().Value));
        services.AddScoped<ILibraryRepository>(provider => provider.GetRequiredService<IWorkspace>().Library);
        services.AddScoped<IPreferencesStore>(provider => provider.GetRequiredService<IWorkspace>().Preferences);
        services.AddScoped<IDemoWorkspaceMarker, DemoWorkspaceMarker>();
        services.AddScoped<PreferencesService>();
        services.AddScoped(provider => new LibraryService(
            provider.GetRequiredService<ILibraryRepository>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<IWorkspace>().Media));
        services.AddScoped<ImportService>();
        services.AddScoped<IntegrityService>();
        services.AddScoped<DemoWorkspaceService>();
        services.AddScoped<NavigationService>();
        services.AddScoped<DemoResetFlow>();
        services.AddScoped<LibraryViewModel>();
        services.AddScoped<ImportViewModel>();
        services.AddScoped<TrashViewModel>();
        services.AddScoped<AccountSettingsViewModel>();
        services.AddScoped<IntegrityViewModel>();
        services.AddScoped<SettingsViewModel>();
        services.AddScoped<ShellViewModel>();

        return services;
    }

    /// <summary>
    /// DI, kendi ürettiği nesneleri kapsamla birlikte kapatır. Hesabın kapanışını
    /// <see cref="WorkspaceHost"/> yönettiği için kapsam onu doğrudan sahiplenmez.
    /// </summary>
    private sealed class ScopedWorkspace(IWorkspace inner) : IWorkspace
    {
        public bool IsDemo => inner.IsDemo;

        public ILibraryRepository Library => inner.Library;

        public IPreferencesStore Preferences => inner.Preferences;

        public IMediaStore? Media => inner.Media;

        public IWorkspaceInspector Inspector => inner.Inspector;

        public IIntegrityStore IntegrityHistory => inner.IntegrityHistory;
    }
}
