using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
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
        services.AddSingleton<IPreferencesStore, JsonPreferencesStore>();

        // Application
        services.AddSingleton<PreferencesService>();

        // Desktop
        services.AddSingleton(new LocalizationService(systemCulture));
        services.AddSingleton<ThemeService>();
        services.AddSingleton<NavigationService>();
        services.AddSingleton<LibraryViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ShellViewModel>();

        return services;
    }
}
