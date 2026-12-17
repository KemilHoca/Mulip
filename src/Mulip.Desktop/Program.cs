using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Diagnostics;
using Mulip.Desktop.Composition;
using Mulip.Desktop.Services;
using Mulip.Infrastructure.Storage;
using Mulip.Platform;

namespace Mulip.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var paths = MulipDataPaths.ForCurrentUser();

        if (!OperatingSystem.IsWindows())
        {
            // Windows'ta klasör zaten yalnız kullanıcınındır; burada da bilgisayarın öteki kullanıcıları demo'yu okuyamasın.
            Directory.CreateDirectory(paths.RootDirectory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // Tepsideki Mulip yeniden açılmak istenirse ikinci bir kopya değil, çalışan pencere görünür.
        using var instance = PlatformServices.CreateSingleInstance(paths.RootDirectory);
        if (!instance.IsFirst)
        {
            return;
        }

        using var services = new ServiceCollection()
            .AddMulip(paths, CultureInfo.CurrentUICulture)
            .AddSingleton(instance)
            .BuildServiceProvider();

        var errors = services.GetRequiredService<IErrorLog>();
        Errors.Use(errors);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            if (e.ExceptionObject is Exception exception)
            {
                errors.Write("crash", exception);
            }
        };
        TaskScheduler.UnobservedTaskException += (_, e) => errors.Write("background", e.Exception);

        // Henüz pencere yok; karşılama ekranı doğru dille açılsın diye tercihi önce okunur.
        services.GetRequiredService<WelcomePreferences>().Service.LoadAsync().GetAwaiter().GetResult();

        Configure(AppBuilder.Configure(() => new App { Services = services }))
            .StartWithClassicDesktopLifetime(args);

        // Yalnız normal kapanışta buraya gelinir; çökme veya zorla kapatma oturum bırakmaz.
        services.GetRequiredService<WorkspaceHost>().ShutDown();
    }

    /// <summary>Visual Studio'nun XAML ön izleyicisi bu metodu adıyla arar.</summary>
    public static AppBuilder BuildAvaloniaApp() => Configure(AppBuilder.Configure<App>());

    private static AppBuilder Configure(AppBuilder builder) => builder.UsePlatformDetect().LogToTrace();
}
