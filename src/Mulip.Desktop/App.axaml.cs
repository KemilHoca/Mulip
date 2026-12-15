using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.Desktop;

public sealed partial class App : Avalonia.Application
{
    /// <summary>XAML ön izleyicisinde boştur.</summary>
    public IServiceProvider? Services { get; init; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (Services is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = CreateMainWindow(Services);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Tema ve dili tercihlere bağlar, sonra ana pencereyi oluşturur.</summary>
    public ShellWindow CreateMainWindow(IServiceProvider services)
    {
        var preferences = services.GetRequiredService<PreferencesService>();
        var theme = services.GetRequiredService<ThemeService>();
        var localization = services.GetRequiredService<LocalizationService>();

        localization.AttachTo(this);
        ApplyPreferences();
        preferences.Changed += (_, _) => ApplyPreferences();

        // Kütüphane arka planda yüklenir; pencere bu sırada "yükleniyor" durumunu gösterir.
        services.GetRequiredService<LibraryViewModel>().LoadCommand.Execute(null);

        return new ShellWindow { DataContext = services.GetRequiredService<ShellViewModel>() };

        void ApplyPreferences()
        {
            theme.Apply(this, preferences.Current.Theme);
            localization.Apply(preferences.Current.Language);
        }
    }
}
