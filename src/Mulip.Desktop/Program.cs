using System.Globalization;
using Avalonia;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Preferences;
using Mulip.Desktop.Composition;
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

        // Henüz pencere yok; tercihler önce yüklenir ki uygulama doğru tema ve dille açılsın.
        services.GetRequiredService<PreferencesService>().LoadAsync().GetAwaiter().GetResult();

        Configure(AppBuilder.Configure(() => new App { Services = services }))
            .StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Visual Studio'nun XAML ön izleyicisi bu metodu adıyla arar.</summary>
    public static AppBuilder BuildAvaloniaApp() => Configure(AppBuilder.Configure<App>());

    private static AppBuilder Configure(AppBuilder builder) => builder.UsePlatformDetect().LogToTrace();
}
