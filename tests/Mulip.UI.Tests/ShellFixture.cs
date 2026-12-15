using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop;
using Mulip.Desktop.Composition;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Infrastructure.Storage;

namespace Mulip.UI.Tests;

/// <summary>Ana pencereyi gerçek DI kaydıyla, yalnız bellekte tutulan tercihlerle açar.</summary>
internal sealed class ShellFixture : IDisposable
{
    private readonly ServiceProvider _services;

    private ShellFixture(MemoryPreferencesStore store, ServiceProvider services, ShellWindow window)
    {
        Store = store;
        _services = services;
        Window = window;
    }

    public MemoryPreferencesStore Store { get; }

    public ShellWindow Window { get; }

    public ShellViewModel ViewModel => (ShellViewModel)Window.DataContext!;

    public static async Task<ShellFixture> OpenAsync(
        string systemCulture = "tr-TR", PreferencesLoadResult? stored = null, double width = 1240)
    {
        var store = new MemoryPreferencesStore(
            stored ?? new(AppPreferences.Default, PreferencesLoadStatus.NotFound));
        var services = new ServiceCollection()
            .AddMulip(new MulipDataPaths("kullanilmaz"), CultureInfo.GetCultureInfo(systemCulture))
            .AddSingleton<IPreferencesStore>(store)
            .BuildServiceProvider();
        await services.GetRequiredService<PreferencesService>().LoadAsync(TestContext.Current.CancellationToken);

        var window = ((App)Avalonia.Application.Current!).CreateMainWindow(services);
        window.Width = width;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return new ShellFixture(store, services, window);
    }

    public T Find<T>(string name) where T : Control =>
        Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);

    public string[] VisibleTexts()
    {
        Dispatcher.UIThread.RunJobs();
        return [.. Window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text ?? "")];
    }

    /// <summary>MULIP_SCREENSHOT_DIR tanımlıysa görünümü gözle kontrol için PNG olarak kaydeder.</summary>
    public void Capture(string name)
    {
        var frame = Window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("MULIP_SCREENSHOT_DIR") is { Length: > 0 } directory)
        {
            frame.Save(Path.Combine(directory, $"{name}.png"), PngBitmapEncoderOptions.Default);
        }
    }

    public void Dispose()
    {
        Window.Close();
        _services.Dispose();
    }
}

internal sealed class MemoryPreferencesStore(PreferencesLoadResult initial) : IPreferencesStore
{
    public AppPreferences? Saved { get; private set; }

    public Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(initial);

    public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default)
    {
        Saved = preferences;
        return Task.CompletedTask;
    }
}
