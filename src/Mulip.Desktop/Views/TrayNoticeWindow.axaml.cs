using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace Mulip.Desktop.Views;

/// <summary>
/// Mulip tepsiye küçülünce tepsinin yanında 2 saniye görünen küçük bildirim. İşletim sisteminin bildirim aracı kullanılmaz: orada
/// süre seçilemez ve bildirim merkezinde kalır. Klavye odağını almaz.
/// </summary>
public sealed partial class TrayNoticeWindow : Window
{
    /// <summary>Ekranda kalma süresi (karar: 23.12.2026).</summary>
    public static readonly TimeSpan Shown = TimeSpan.FromSeconds(2);

    private bool _isAtTop;
    private IDisposable? _timer;

    public TrayNoticeWindow() => InitializeComponent();

    /// <summary>
    /// Bildirimin sol üst köşesi. Tepsi, çalışma alanının dışında kalan çubuktadır: çubuk üstteyse (macOS, bazı Linux masaüstleri)
    /// sağ üst, değilse sağ alt köşe.
    /// </summary>
    public static PixelPoint PlaceIn(PixelRect screen, PixelRect workingArea, PixelSize size) => new(
        workingArea.Right - size.Width, IsAtTop(screen, workingArea) ? workingArea.Y : workingArea.Bottom - size.Height);

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        if ((Screens.Primary ?? Screens.All.FirstOrDefault()) is { } screen)
        {
            _isAtTop = IsAtTop(screen.Bounds, screen.WorkingArea);
            Position = PlaceIn(screen.Bounds, screen.WorkingArea, PixelSize.FromSize(ClientSize, screen.Scaling));
        }

        PageEntrance.Play(Card, Slide);
        _timer = DispatcherTimer.RunOnce(Leave, Shown);
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer?.Dispose();
        base.OnClosed(e);
    }

    private static bool IsAtTop(PixelRect screen, PixelRect workingArea) =>
        workingArea.Y > screen.Y && workingArea.Bottom >= screen.Bottom;

    /// <summary>Tepsinin durduğu kenardan gelir ve oraya gider.</summary>
    private Vector Slide => new(0, _isAtTop ? -24 : 24);

    private void Leave()
    {
        if (RowShift.IsMotionReduced(Card))
        {
            Close();
            return;
        }

        PageEntrance.Leave(Card, Slide);
        _timer = DispatcherTimer.RunOnce(Close, PageEntrance.Duration + TimeSpan.FromMilliseconds(20));
    }
}
