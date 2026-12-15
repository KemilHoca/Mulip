using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Demo;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Infrastructure.Demo;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Desktop.Composition;

/// <summary>
/// Composition root: sözleşmelerin (ör. <see cref="IPreferencesStore"/>) hangi somut sınıfla
/// çalışacağı yalnız burada belirlenir.
/// </summary>
public static class ServiceRegistration
{
    public static IServiceCollection AddMulip(
        this IServiceCollection services, MulipDataPaths paths, CultureInfo systemCulture)
    {
        // Infrastructure
        services.AddSingleton(paths);
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IPreferencesStore, JsonPreferencesStore>();
        services.AddSingleton<ILibraryRepository, JsonLibraryRepository>();
        services.AddSingleton<IDemoWorkspaceMarker, DemoWorkspaceMarker>();

        // Application
        services.AddSingleton<PreferencesService>();
        services.AddSingleton<LibraryService>();
        services.AddSingleton<DemoWorkspaceService>();

        // Desktop
        services.AddSingleton(new LocalizationService(systemCulture));
        services.AddSingleton<ThemeService>();
        services.AddSingleton<NavigationService>();
        services.AddSingleton<DialogService>();
        services.AddSingleton<NotificationService>();
        services.AddSingleton<DemoResetFlow>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<TrashViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ShellViewModel>();

        return services;
    }
}
