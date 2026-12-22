using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.Desktop;

public sealed partial class App : Avalonia.Application
{
    /// <summary>XAML ön izleyicisinde boştur.</summary>
    public IServiceProvider? Services { get; init; }

    static App() => ClickThrough.SetToolTipDefaults();

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (Services is not null && ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = CreateMainWindow(Services);
            window.PlaySplash();
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>Dil ve temayı bağlar, pencereyi oluşturur ve başlangıç ekranını yükler.</summary>
    public ShellWindow CreateMainWindow(IServiceProvider services)
    {
        services.GetRequiredService<LocalizationService>().AttachTo(this);
        services.GetRequiredService<WorkspaceHost>().ApplyWelcomePreferences();

        var main = services.GetRequiredService<MainViewModel>();
        main.StartCommand.Execute(null);
        var window = new ShellWindow { DataContext = main };
        services.GetRequiredService<WindowPlacementService>().Attach(window);
        services.GetRequiredService<SystemIntegration>().Attach(window);
        return window;
    }
}
