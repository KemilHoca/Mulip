using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Desktop.Composition;
using Mulip.Desktop.Services;
using Mulip.Infrastructure.Storage;

namespace Mulip.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var services = new ServiceCollection()
            .AddMulip(MulipDataPaths.ForCurrentUser(), CultureInfo.CurrentUICulture)
            .BuildServiceProvider();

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
