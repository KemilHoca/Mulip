using Avalonia;
using Avalonia.Headless;
using Mulip.Desktop;
using Mulip.UI.Tests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Mulip.UI.Tests;

public static class TestAppBuilder
{
    // Gerçek çizim (Skia) açık; böylece yazı tipi ve yerleşim de denenir.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
