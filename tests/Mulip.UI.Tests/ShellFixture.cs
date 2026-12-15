using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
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

/// <summary>
/// Ana pencereyi gerçek DI kaydıyla açar. Kütüphane geçici klasördeki gerçek JSON dosyasında,
/// tercihler bellekte tutulur.
/// </summary>
internal sealed class ShellFixture : IDisposable
{
    private readonly ServiceProvider _services;
    private readonly string? _ownedRoot;

    private ShellFixture(MemoryPreferencesStore store, ServiceProvider services, ShellWindow window, string? ownedRoot)
    {
        _ownedRoot = ownedRoot;
        Store = store;
        _services = services;
        Window = window;
    }

    public MemoryPreferencesStore Store { get; }

    public ShellWindow Window { get; }

    public ShellViewModel ViewModel => (ShellViewModel)Window.DataContext!;

    public static async Task<ShellFixture> OpenAsync(
        string systemCulture = "tr-TR", PreferencesLoadResult? stored = null, string? root = null)
    {
        var ownedRoot = root is null ? Directory.CreateTempSubdirectory("mulip-test-").FullName : null;
        var store = new MemoryPreferencesStore(
            stored ?? new(AppPreferences.Default, PreferencesLoadStatus.NotFound));
        var services = new ServiceCollection()
            .AddMulip(new MulipDataPaths(root ?? ownedRoot!), CultureInfo.GetCultureInfo(systemCulture))
            .AddSingleton<IPreferencesStore>(store)
            .BuildServiceProvider();
        await services.GetRequiredService<PreferencesService>().LoadAsync(TestContext.Current.CancellationToken);

        var window = ((App)Avalonia.Application.Current!).CreateMainWindow(services);
        window.Show();
        var shell = new ShellFixture(store, services, window, ownedRoot);
        await shell.WaitAsync(() => !shell.Library.IsLoading);
        return shell;
    }

    public LibraryViewModel Library => _services.GetRequiredService<LibraryViewModel>();

    public TrashViewModel Trash => _services.GetRequiredService<TrashViewModel>();

    /// <summary>Dosya işlemi veya arama gecikmesi gibi arka plan işlerinin sonucunu bekler.</summary>
    public async Task WaitAsync(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string text = "")
    {
        for (var attempt = 0; !condition(); attempt++)
        {
            Assert.True(attempt < 500, $"Beklenen durum oluşmadı: {text}");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Dispatcher.UIThread.RunJobs();
    }

    public void Click(Control control)
    {
        Dispatcher.UIThread.RunJobs();
        var center = control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), Window)!.Value;
        Window.MouseDown(center, MouseButton.Left);
        Window.MouseUp(center, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    public void Click(string buttonName) => Click(Find<Button>(buttonName));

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
        if (_ownedRoot is not null)
        {
            Directory.Delete(_ownedRoot, recursive: true);
        }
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
