using System.Diagnostics;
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
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Notifications;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Security;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Preferences;
using Mulip.Desktop;
using Mulip.Desktop.Composition;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>
/// Ana pencereyi gerçek DI kaydıyla açar. Veriler geçici klasördeki gerçek dosyalardadır. Demo tercihleri,
/// güvenli depo ve klasör seçme penceresi testte taklit edilir.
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

    /// <summary>Demo alanının tercihleri.</summary>
    public MemoryPreferencesStore Store { get; }

    /// <summary>Kısayolların ana tuşu, uygulamanın okuduğu ayardan. Test ortamında macOS'ta da Ctrl'dir; gerçek Mac'te Cmd olur.</summary>
    public static RawInputModifiers CommandKey =>
        (RawInputModifiers)(Avalonia.Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers ?? KeyModifiers.Control);

    public ShellWindow Window { get; }

    public MainViewModel Main => (MainViewModel)Window.DataContext!;

    public WorkspaceHost Host => _services.GetRequiredService<WorkspaceHost>();

    public T Get<T>() where T : notnull => _services.GetRequiredService<T>();

    public DialogService Dialogs => Main.Dialogs;

    public LibraryService Service => Library.List.Actions.Library;

    public FakeFilePicker Files => (FakeFilePicker)_services.GetRequiredService<IFilePicker>();

    /// <summary>Testte ses çıkmaz; zaman <see cref="FakePlaybackEngine.Advance"/> ile ilerler.</summary>
    public FakePlaybackEngine Engine => (FakePlaybackEngine)_services.GetRequiredService<IPlaybackEngine>();

    public FakeVideoPlayerFactory VideoPlayers => (FakeVideoPlayerFactory)_services.GetRequiredService<IVideoPlayerFactory>();

    public FakeSystem System => (FakeSystem)_services.GetRequiredService<ISystemMediaControls>();

    public FakeInterfaceSounds Sounds => (FakeInterfaceSounds)_services.GetRequiredService<IInterfaceSounds>();

    public FakeLinks Links => (FakeLinks)_services.GetRequiredService<IExternalLinks>();

    public IErrorLog ErrorLog => _services.GetRequiredService<IErrorLog>();

    public SystemIntegration Integration => _services.GetRequiredService<SystemIntegration>();

    public PlayerViewModel Player => ViewModel.Player;

    public ShellViewModel ViewModel => Host.Shell ?? throw new InvalidOperationException("Açık çalışma alanı yok.");

    public NavigationItemViewModel Page(AppPage page) => ViewModel.NavigationItems.Single(item => item.Page == page);

    public LibraryViewModel Library => ViewModel.Library;

    public TrashViewModel Trash => ViewModel.Trash;

    /// <summary>Karşılama ekranından demo'ya girer.</summary>
    public static async Task<ShellFixture> OpenAsync(
        string systemCulture = "tr-TR", PreferencesLoadResult? stored = null, string? root = null, AppPage page = AppPage.Library, bool hints = false)
    {
        var shell = await StartAsync(systemCulture, stored, root, hints: hints);
        await shell.OpenDemoAsync(page);
        return shell;
    }

    /// <summary>Uygulamayı açar ve ilk ekranın gelmesini bekler.</summary>
    /// <param name="keys">Aynı bilgisayarda yeniden açılışı denemek için önceki açılışın güvenli deposu.</param>
    public static async Task<ShellFixture> StartAsync(
        string systemCulture = "tr-TR", PreferencesLoadResult? stored = null, string? root = null, FakeSecureKeyStore? keys = null, bool hints = false)
    {
        var ownedRoot = root is null ? Directory.CreateTempSubdirectory("mulip-test-").FullName : null;
        var paths = new MulipDataPaths(root ?? ownedRoot!);
        var store = new MemoryPreferencesStore(
            stored ?? new(AppPreferences.Default, PreferencesLoadStatus.NotFound));
        var system = new FakeSystem();
        var services = new ServiceCollection()
            .AddMulip(paths, CultureInfo.GetCultureInfo(systemCulture))
            .AddSingleton<ISecureKeyStore>(keys ?? new FakeSecureKeyStore())
            .AddSingleton<IBootIdentity>(new FakeBootIdentity())
            .AddSingleton<IFilePicker>(new FakeFilePicker())
            .AddSingleton<IInterfaceSounds>(new FakeInterfaceSounds())
            .AddSingleton<IExternalLinks>(new FakeLinks())
            .AddSingleton(new HintOptions { IsEnabled = hints })
            .AddSingleton<IPlaybackEngine>(new FakePlaybackEngine())
            .AddSingleton<IVideoPlayerFactory>(new FakeVideoPlayerFactory())
            .AddSingleton<ISystemMediaControls>(system)
            .AddSingleton<IPowerEvents>(system)
            .AddSingleton<ISingleInstance>(system)
            .AddSingleton<Func<IWorkspace>>(() => new DemoWithMemoryPreferences(new DemoWorkspace(paths), store))
            .BuildServiceProvider();
        await services.GetRequiredService<WelcomePreferences>().Service.LoadAsync(TestContext.Current.CancellationToken);

        var window = ((App)Avalonia.Application.Current!).CreateMainWindow(services);
        window.Show();
        var shell = new ShellFixture(store, services, window, ownedRoot);
        await shell.WaitAsync(() => shell.Host.Shell is not null || shell.Welcome.Step is not null);
        return shell;
    }

    public WelcomeViewModel Welcome => _services.GetRequiredService<WelcomeViewModel>();

    /// <summary>
    /// Açılışta liste her zaman görünür (Aşama 13); listedeki tek hesabın Aç düğmesine basar ve sonraki adımı (kilit ekranı veya
    /// açılan hesap) bekler.
    /// </summary>
    public async Task OpenOnlyAccountAsync()
    {
        await WaitAsync(() => Welcome.Step is WelcomeHomeViewModel);
        Click("OpenAccount");
        await WaitAsync(() => Host.Shell is not null || Welcome.Step is not WelcomeHomeViewModel || Welcome.Message is not null);
    }

    /// <summary>Hesaptan çıkmak kilitlemez; listedeki kilit simgesine basılır ve sonraki açılış parola sorar.</summary>
    public async Task LockOnlyAccountAsync()
    {
        await WaitAsync(() => Row().IsLockable);
        Assert.False(Row().IsLocked);
        Click("LockAccount");
        await WaitAsync(() => Dialogs.IsOpen);
        Settle();
        Click("ConfirmDialog");
        await WaitAsync(() => Row().IsLocked);

        AccountRow Row() => Assert.IsType<WelcomeHomeViewModel>(Welcome.Step).Accounts.Single();
    }

    /// <param name="page">Uygulama ana ekranla açılır; testlerin çoğu kütüphanede başlar.</param>
    public async Task OpenDemoAsync(AppPage page = AppPage.Library)
    {
        Click("OpenDemo");
        await WaitForLibraryAsync();
        ViewModel.SelectedNavigationItem = Page(page);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Kütüphanenin ve ardından gelen ilk bütünlük kontrolünün bitmesini bekler.</summary>
    public Task WaitForLibraryAsync() =>
        WaitAsync(() => Host.Shell is { } shell && !shell.Library.IsLoading && !shell.Library.LoadCommand.IsRunning);

    /// <summary>
    /// Demo veya hesap kapandı ve ekranı da gitti mi? Kapanırken alan önce bırakılır, ekran biraz sonra değişir; yalnız alana bakan test
    /// arada eski ekranı görebilir (24.12.2026, GitHub).
    /// </summary>
    public bool IsWorkspaceClosed
    {
        get
        {
            if (Host.Shell is not null)
            {
                return false;
            }

            Settle();
            return !Window.GetVisualDescendants().OfType<ShellView>().Any();
        }
    }

    public Task WaitForCloseAsync() => WaitAsync(() => IsWorkspaceClosed);

    /// <summary>Pencereyi kapatıp uygulamadan çıkmaya karşılık gelir; oturum hatırlanır.</summary>
    public void ExitNormally()
    {
        Window.Close();
        Host.ShutDown();
    }

    /// <summary>
    /// Dosya işlemi veya arama gecikmesi gibi arka plan işlerinin sonucunu bekler. Durum oluşur oluşmaz sürer; sınır yalnız takılan
    /// işi yakalar. GitHub'ın diski arada çok yavaşladığı için sınır geniştir (hesap kurma 8 saniyeyi aştı, 23.12.2026).
    /// </summary>
    public async Task WaitAsync(Func<bool> condition, [CallerArgumentExpression(nameof(condition))] string text = "")
    {
        var waited = Stopwatch.StartNew();
        while (!condition())
        {
            Assert.True(
                waited.Elapsed < TimeSpan.FromSeconds(45),
                $"Beklenen durum oluşmadı: {text} (açılış adımı: {Welcome.Step?.GetType().Name}, açılıyor: {Welcome.IsOpening}, ileti: {Welcome.Message})");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Settle();
    }

    /// <summary>Bekleyen işleri ve yerleşimi bitirir. Animasyon sürerken yerleşim bir sonraki kareyi bekler.</summary>
    public void Settle()
    {
        for (var pass = 0; pass < 3; pass++)
        {
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        }

        Dispatcher.UIThread.RunJobs();
    }

    public void Click(Control control)
    {
        // Satırdaki şarkı, sanatçı ve albüm adları kendi sayfasını açar; satır süresinden, kart resminden tıklanır.
        var left = control switch
        {
            ListBoxItem { DataContext: SongRow } when control.Bounds.Width > control.Bounds.Height * 3 => control.Bounds.Width - 30,
            ListBoxItem { DataContext: CollectionCard } => 25,
            _ => control.Bounds.Width / 2,
        };

        // Denetim, çizilen karede gerçekten o noktaya gelene kadar beklenir.
        Point? center = null;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            Settle();
            var previous = center;
            center = control.TranslatePoint(new(left, control.Bounds.Height / 2), Window);

            // Kayarak gelen düğmeye (ör. bildirimdeki "Geri al") yerine oturunca basılır.
            if (center is { } point && point == previous && Window.InputHitTest(point) is Visual hit && (hit == control || control.IsVisualAncestorOf(hit)))
            {
                break;
            }

            Thread.Sleep(10);
        }

        Window.MouseDown(center!.Value, MouseButton.Left);
        Window.MouseUp(center.Value, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Düğme görünür alanın dışındaysa kullanıcı gibi önce ona kaydırır.</summary>
    public void Click(string buttonName)
    {
        Settle();
        var button = Find<Button>(buttonName);
        button.BringIntoView();
        Click(button);
    }

    /// <summary>Sağ panelin Kuyruk sekmesini açar.</summary>
    public void OpenQueue()
    {
        ViewModel.SelectedTab = ViewModel.Tabs.First(tab => tab.Kind == Core.Preferences.SidePanelTab.Queue);
        Settle();
    }

    public T Find<T>(string name) where T : Control =>
        Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && !IsInHiddenHome(control));

    /// <summary>Ana Ekran, başka sayfadayken gizli bekler; adları o sırada ekrandaki sayfanınkiyle karışmaz.</summary>
    public static bool IsInHiddenHome(Visual control) =>
        control.GetVisualAncestors().Any(parent => parent is ContentControl { Name: "HomeHost", IsVisible: false });

    public string[] VisibleTexts()
    {
        Settle();
        return [.. Window.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text ?? "")];
    }

    /// <summary>MULIP_SCREENSHOT_DIR tanımlıysa görünümü gözle kontrol için PNG olarak kaydeder.</summary>
    /// <summary>Yeni hesap formunu adım adım sonuna dek ilerletir ve kurtarma anahtarı ekranını bekler.</summary>
    public async Task CompleteCreateFormAsync()
    {
        for (var stage = 0; stage < CreateAccountViewModel.EncryptedStageCount && Welcome.Step is CreateAccountViewModel { IsIdle: true }; stage++)
        {
            Click("ContinueCreate");
        }

        if (Welcome.Step is CreateAccountViewModel { IsIdle: true } stuck)
        {
            Assert.Fail($"Form {stuck.Stage + 1}. adımda kaldı: {stuck.NameError} {stuck.Password.Error} {stuck.BackupPassword.Error}");
        }

        await WaitAsync(() => Welcome.Step is RecoveryKeyViewModel);
    }

    public void Capture(string name)
    {
        // Sayfa geçişi (0,2 sn) bitmeden alınan görüntü soluk çıkar.
        for (var wait = 0; wait < 30 && Window.GetVisualDescendants().OfType<Control>()
            .Any(host => host.Name is "PageHost" or "MainArea" && host.Opacity < 1); wait++)
        {
            Thread.Sleep(20);
            Settle();
        }

        var frame = Window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        if (Environment.GetEnvironmentVariable("MULIP_SCREENSHOT_DIR") is { Length: > 0 } directory)
        {
            frame.Save(Path.Combine(directory, $"{name}.png"), PngBitmapEncoderOptions.Default);
        }
    }

    /// <summary>Çökme gibi davranır: oturum belirteci bırakmadan kapanır.</summary>
    public void Dispose()
    {
        Window.Close();
        Host.StopBackgroundWork();
        Host.Account?.DisposeAsync().AsTask().Wait(TestContext.Current.CancellationToken);
        _services.DisposeAsync().AsTask().Wait(TestContext.Current.CancellationToken);
        if (_ownedRoot is not null)
        {
            DeleteFolder(_ownedRoot);
        }
    }

    /// <summary>"Çökme" anında süren son kayıt bitene kadar klasör birkaç kez denenir.</summary>
    public static void DeleteFolder(string path)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);
                return;
            }
            catch (IOException) when (attempt < 40)
            {
                Thread.Sleep(50);
            }
        }
    }
}

internal sealed class MemoryPreferencesStore(PreferencesLoadResult initial) : IPreferencesStore
{
    public AppPreferences? Saved { get; private set; }

    public Task<PreferencesLoadResult> LoadAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(Saved is { } saved ? new PreferencesLoadResult(saved, PreferencesLoadStatus.Loaded) : initial);

    public Task SaveAsync(AppPreferences preferences, CancellationToken cancellationToken = default)
    {
        Saved = preferences;
        return Task.CompletedTask;
    }
}

internal sealed class FakeInterfaceSounds : IInterfaceSounds
{
    public List<(NoticeLevel Level, int Volume)> Played { get; } = [];

    public void Play(NoticeLevel level, int volume) => Played.Add((level, volume));
}

internal sealed class FakeLinks : IExternalLinks
{
    public List<Uri> Opened { get; } = [];

    public Task<bool> OpenAsync(Uri address)
    {
        Opened.Add(address);
        return Task.FromResult(true);
    }
}

internal sealed class FakeFilePicker : IFilePicker
{
    public string? Folder { get; set; }

    public string? SavedText { get; private set; }

    public IReadOnlyList<string> AudioFiles { get; set; } = [];

    public string? Image { get; set; }

    public Task<IReadOnlyList<string>> PickAudioAsync(string title, IReadOnlyCollection<string> extensions, IReadOnlyCollection<string> videos) =>
        Task.FromResult(AudioFiles);

    /// <summary>Seçilen söz dosyası ve dışa aktarma hedefi.</summary>
    public string? Lyrics { get; set; }

    public string? LyricsTarget { get; set; }

    public IReadOnlyList<string> Videos { get; set; } = [];

    public string? Backup { get; set; }

    /// <summary>Yedek veya dışa aktarılan müzik için seçilen yer.</summary>
    public string? Target { get; set; }

    public string? SuggestedName { get; private set; }

    public Task<string?> PickBackupAsync(string title) => Task.FromResult(Backup);

    public Task<string?> PickTargetAsync(string title, string suggestedName, string extension)
    {
        SuggestedName = $"{suggestedName}.{extension}";
        return Task.FromResult(Target);
    }

    public Task<string?> PickLyricsAsync(string title) => Task.FromResult(Lyrics);

    public Task<string?> PickLyricsTargetAsync(string title, string suggestedName, bool prefersLrc) => Task.FromResult(LyricsTarget);

    public Task<IReadOnlyList<string>> PickVideosAsync(string title, bool allowsMany) => Task.FromResult(Videos);

    public Task<string?> PickImageAsync(string title) => Task.FromResult(Image);

    public Task<string?> PickFolderAsync(string title) => Task.FromResult(Folder);

    /// <summary>Dışa aktarılan son dosya.</summary>
    public (string Name, string Extension, byte[] Content)? SavedFile { get; private set; }

    public async Task<bool?> SaveFileAsync(string title, string suggestedName, string extension, Func<Task<byte[]>> create)
    {
        SavedFile = (suggestedName, extension, await create());
        return true;
    }

    public Task<bool?> SaveTextAsync(string title, string suggestedName, string content)
    {
        SavedText = content;
        return Task.FromResult<bool?>(true);
    }
}

internal sealed class DemoWithMemoryPreferences(DemoWorkspace demo, IPreferencesStore preferences) : IWorkspace
{
    public bool IsDemo => true;

    public ILibraryRepository Library => demo.Library;

    public IPreferencesStore Preferences => preferences;

    public IMediaStore Media => demo.Media;

    public IFileStore Artwork => demo.Artwork;

    public IFileStore Lyrics => demo.Lyrics;

    public IVideoStore Videos => demo.Videos;

    public IWorkspaceInspector Inspector => demo.Inspector;

    public IIntegrityStore IntegrityHistory => demo.IntegrityHistory;

    public IPlaybackStateStore PlaybackState => demo.PlaybackState;

    public IDocumentStore Documents => demo.Documents;
}

/// <summary>Medya kutusu, uyku bildirimi ve ikinci açılışın taklidi.</summary>
internal sealed class FakeSystem : ISystemMediaControls, IPowerEvents, ISingleInstance
{
    public event EventHandler<MediaCommand>? CommandReceived;

    public event EventHandler<TimeSpan>? SeekRequested;

    public event EventHandler? Suspending;

    public event EventHandler? ActivationRequested;

    public MediaDisplay? Shown { get; private set; }

    public bool IsFirst => true;

    public void Attach(nint window)
    {
    }

    public void Show(MediaDisplay? display) => Shown = display;

    public void Press(MediaCommand command) => Send(() => CommandReceived?.Invoke(this, command));

    public void SeekTo(TimeSpan position) => Send(() => SeekRequested?.Invoke(this, position));

    public void Suspend() => Send(() => Suspending?.Invoke(this, EventArgs.Empty));

    public void OpenAgain() => Send(() => ActivationRequested?.Invoke(this, EventArgs.Empty));

    public void Dispose()
    {
    }

    /// <summary>Gerçek sistemdeki gibi başka bir iş parçacığından bildirir.</summary>
    private static void Send(Action action)
    {
        Task.Run(action).Wait();
        Dispatcher.UIThread.RunJobs();
    }
}
