using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Mulip.Application.Diagnostics;
using Mulip.Application.Storage;

namespace Mulip.Desktop.Services;

/// <param name="X">Ekran pikseli; hangi ekranda olduğu da buradan anlaşılır.</param>
/// <param name="Width">Ekran ölçeğinden bağımsız genişlik.</param>
/// <param name="IsFullScreen">Uygulama kapanırken tam ekran oynatıcı açıktı.</param>
public sealed record WindowPlacement(int X, int Y, double Width, double Height, bool IsMaximized, bool IsFullScreen = false)
{
    /// <summary>Pencerenin tutulabilmesi için ekranda kalması gereken en küçük başlık parçası.</summary>
    private const int GrabWidth = 120;
    private const int GrabHeight = 40;

    /// <summary>Pencerenin ilk açılıştaki boyutu (ShellWindow.axaml).</summary>
    private const double StandardWidth = 1240;
    private const double StandardHeight = 780;

    /// <summary>
    /// Pencereyi bağlı ekranlardan birine sığdırır. Kayıtlı ekran artık yoksa ana ekranın ortasına alınır.
    /// </summary>
    public WindowPlacement FitTo(IReadOnlyList<ScreenArea> screens)
    {
        if (screens.Count == 0)
        {
            return this;
        }

        var screen = screens.FirstOrDefault(IsReachableOn);
        var isReachable = screen is not null;
        screen ??= screens.FirstOrDefault(item => item.IsPrimary) ?? screens[0];
        var area = screen.WorkingArea;
        var (fullWidth, fullHeight) = (area.Width / screen.Scaling, area.Height / screen.Scaling);
        if (!IsFullScreen && X < area.X && Y < area.Y && Width >= fullWidth - 1 && Height >= fullHeight - 1)
        {
            // Büyütülmüş pencerenin ölçüsü "normal" diye kaydedilmiş; küçültünce ekrandan taşmasın.
            var (standardWidth, standardHeight) = (Math.Min(StandardWidth, fullWidth * 0.9), Math.Min(StandardHeight, fullHeight * 0.9));
            return new(
                area.X + (int)((fullWidth - standardWidth) * screen.Scaling / 2), area.Y + (int)((fullHeight - standardHeight) * screen.Scaling / 2),
                standardWidth, standardHeight, IsMaximized: true);
        }

        var width = Math.Min(Width, fullWidth);
        var height = Math.Min(Height, fullHeight);
        var (pixelWidth, pixelHeight) = ((int)(width * screen.Scaling), (int)(height * screen.Scaling));
        return this with
        {
            Width = width,
            Height = height,
            X = isReachable ? X : area.X + ((area.Width - pixelWidth) / 2),
            Y = isReachable ? Y : area.Y + ((area.Height - pixelHeight) / 2),
        };
    }

    public bool IsValid() => double.IsFinite(Width) && double.IsFinite(Height) && Width >= 1 && Height >= 1;

    private bool IsReachableOn(ScreenArea screen)
    {
        var title = new PixelRect(X, Y, (int)(Width * screen.Scaling), GrabHeight).Intersect(screen.WorkingArea);
        return title.Width >= GrabWidth && title.Height >= GrabHeight / 2;
    }
}

public sealed record ScreenArea(PixelRect WorkingArea, double Scaling, bool IsPrimary);

/// <summary>
/// Pencerenin yerini ve boyutunu hatırlar. Her hesabın kendi kaydı vardır; hesap açılmadan önce bu bilgisayardaki son yer
/// kullanılır, böylece pencere açılışta sıçramaz.
/// </summary>
/// <param name="device">Hesaplardan bağımsız, yalnız pencere ölçüsü taşıyan kayıt.</param>
public sealed class WindowPlacementService(IDocumentStore device)
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1.5);

    private readonly DispatcherTimer _save = new() { Interval = SaveDelay };
    private Window? _window;
    private IDocumentStore? _account;
    private WindowPlacement? _current;
    private WindowPlacement? _saved;
    private bool _isTrackPending;

    /// <summary>Büyütülmüş pencere küçültülünce alınacak yer; hesap açılırken pencere oynamasın diye o ana bırakılır.</summary>
    private WindowPlacement? _restore;

    public void Attach(Window window)
    {
        _window = window;
        if (Read(device) is { } placement)
        {
            Apply(placement);
        }

        window.PositionChanged += (_, _) => Track();
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty && window.WindowState == WindowState.Normal && _restore is { } restore)
            {
                _restore = null;
                MoveTo(window, restore);
            }

            if (e.Property == Window.WindowStateProperty || e.Property == TopLevel.ClientSizeProperty)
            {
                Track();
            }
        };
        window.Opened += (_, _) => Track();
        _save.Tick += (_, _) =>
        {
            _save.Stop();
            _ = SaveAsync(_account, _current);
        };
    }

    /// <returns>Açılan alan kapanırken tam ekran oynatıcı açık mıydı?</returns>
    public async Task<bool> OpenAsync(IDocumentStore account)
    {
        _account = account;
        _saved = null;
        var placement = await ReadAsync(account);
        if (placement is not null)
        {
            _saved = placement;
            Apply(placement);
        }

        return placement?.IsFullScreen == true;
    }

    /// <summary>Alan kapanmadan önceki son kayıt. Arayüz iş parçacığı beklerken de bitebilir.</summary>
    public Task CloseAsync(bool isFullScreen)
    {
        TrackPending();
        _save.Stop();
        var account = _account;
        _account = null;
        return SaveAsync(account, _current is null ? null : _current with { IsFullScreen = isFullScreen });
    }

    private void Apply(WindowPlacement placement)
    {
        if (_window is not { } window)
        {
            return;
        }

        var fitted = placement.FitTo([.. window.Screens.All.Select(screen => new ScreenArea(screen.WorkingArea, screen.Scaling, screen.IsPrimary))]);
        _restore = null;
        if (fitted.IsMaximized && window is { IsVisible: true, WindowState: WindowState.Normal or WindowState.Maximized } && IsOnScreenOf(window, fitted))
        {
            // Büyük açılacak pencere önce küçültülmez; yoksa hesap açılırken küçülüp yeniden büyür.
            _current = fitted with { IsFullScreen = false };
            window.WindowState = WindowState.Maximized;
            _restore = fitted;
            return;
        }

        if (window.WindowState != WindowState.Normal)
        {
            window.WindowState = WindowState.Normal;
        }

        window.WindowStartupLocation = WindowStartupLocation.Manual;
        MoveTo(window, fitted);
        _current = fitted with { IsFullScreen = false };
        if (fitted.IsMaximized)
        {
            window.WindowState = WindowState.Maximized;
        }
    }

    private static void MoveTo(Window window, WindowPlacement placement)
    {
        window.Position = new PixelPoint(placement.X, placement.Y);
        (window.Width, window.Height) = (placement.Width, placement.Height);
    }

    /// <summary>Hesabın yeri, pencerenin şu an durduğu ekranda mı? Değilse pencere o ekrana taşınmalıdır.</summary>
    private static bool IsOnScreenOf(Window window, WindowPlacement placement) =>
        window.Screens.ScreenFromWindow(window) is { } screen
        && screen.WorkingArea.Contains(new PixelPoint(
            placement.X + (int)(placement.Width * screen.Scaling / 2), placement.Y + (int)(placement.Height * screen.Scaling / 2)));

    /// <summary>
    /// Büyütülürken yeni ölçü, "büyütüldü" bilgisinden önce gelebilir. İkisi de yerine otursun diye kayıt bir sonraki işe bırakılır.
    /// </summary>
    private void Track()
    {
        if (!_isTrackPending)
        {
            _isTrackPending = true;
            Dispatcher.UIThread.Post(TrackPending);
        }
    }

    /// <summary>Ekranı kaplayan pencerenin eski yeri korunur; küçültünce oraya döner.</summary>
    private void TrackPending()
    {
        if (!_isTrackPending)
        {
            return;
        }

        _isTrackPending = false;
        if (_window is not { IsVisible: true } window || window.WindowState is WindowState.Minimized or WindowState.FullScreen)
        {
            return;
        }

        var isMaximized = window.WindowState == WindowState.Maximized;
        var next = isMaximized && _current is { } normal
            ? normal with { IsMaximized = true }
            : new WindowPlacement(window.Position.X, window.Position.Y, window.ClientSize.Width, window.ClientSize.Height, isMaximized);
        if (next != _current && next.IsValid())
        {
            _current = next;
            _save.Stop();
            _save.Start();
        }
    }

    private async Task SaveAsync(IDocumentStore? account, WindowPlacement? placement)
    {
        if (placement is null || placement == _saved)
        {
            return;
        }

        _saved = placement;
        foreach (var store in new[] { account, device }.OfType<IDocumentStore>())
        {
            try
            {
                await store.SaveAsync(DocumentNames.Window, placement).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Errors.Report("window", exception);
            }
        }
    }

    private static WindowPlacement? Read(IDocumentStore store) => ReadAsync(store).GetAwaiter().GetResult();

    private static async Task<WindowPlacement?> ReadAsync(IDocumentStore store)
    {
        try
        {
            return await store.ReadAsync<WindowPlacement>(DocumentNames.Window).ConfigureAwait(false) is { } placement && placement.IsValid()
                ? placement
                : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Pencerenin yeri önemli bir veri değildir; varsayılan yerde açılır ve sonra yeniden yazılır.
            return null;
        }
    }
}
