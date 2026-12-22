using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Küçült, büyüt ve kapat düğmeleri (özellik turu 2, 17. madde). İşletim sisteminin başlık çubuğu yerine pencerenin sağ üstünde
/// durur ve temanın renklerini kullanır. Tam ekranda gizlenir.
/// </summary>
public sealed partial class WindowButtons : UserControl
{
    private Window? _window;

    public WindowButtons()
    {
        InitializeComponent();

        // Windows 11'in yerleşim menüsü, büyüt düğmesinin üstünde beklenince bununla açılır.
        WindowDecorationProperties.SetElementRole(WindowMaximize, WindowDecorationsElementRole.MaximizeButton);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        _window?.PropertyChanged += OnWindowChanged;
        if (OperatingSystem.IsWindows() && _window is not null)
        {
            Win32Properties.AddWndProcHookCallback(_window, OnWindowMessage);
        }

        ShowState();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _window?.PropertyChanged -= OnWindowChanged;
        if (OperatingSystem.IsWindows() && _window is not null)
        {
            Win32Properties.RemoveWndProcHookCallback(_window, OnWindowMessage);
        }

        _window = null;
    }

    private void OnWindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == Window.WindowStateProperty)
        {
            ShowState();
        }
    }

    /// <summary>
    /// Pencerenin görünmez boyutlandırma kenarı (yaklaşık 8 piksel) düğmelerin üstünden geçer ve en köşedeki tıklamayı yutar.
    /// Windows "burası neresi?" diye sorduğunda düğmelerin tamamı düğme olarak bildirilir.
    /// </summary>
    private IntPtr OnWindowMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const uint HitTest = 0x0084;
        const int Client = 1;
        const int MaximizeButton = 9;
        if (message != HitTest || _window is null)
        {
            return IntPtr.Zero;
        }

        var place = lParam.ToInt64();
        var button = ButtonAt(_window.PointToClient(new PixelPoint((short)place, (short)(place >> 16))));
        handled = button is not null;
        return button is null ? IntPtr.Zero : button == WindowMaximize ? MaximizeButton : Client;
    }

    /// <summary>Noktadaki düğme; üstünü başka bir şey (ör. giriş animasyonu) örtüyorsa boştur.</summary>
    public Button? ButtonAt(Point point) =>
        (_window?.InputHitTest(point) as Visual)?.FindAncestorOfType<Button>(includeSelf: true) is { } button && this.IsVisualAncestorOf(button) ? button : null;

    private void ShowState()
    {
        var isMaximized = _window?.WindowState == WindowState.Maximized;
        MaximizeIcon.IsVisible = !isMaximized;
        RestoreIcon.IsVisible = isMaximized;
        var text = this.GetResourceObservable(isMaximized ? "Str.Common_WindowRestore" : "Str.Common_WindowMaximize");
        WindowMaximize[!ToolTip.TipProperty] = text.ToBinding();
        WindowMaximize[!AutomationProperties.NameProperty] = text.ToBinding();
        IsVisible = _window?.WindowState != WindowState.FullScreen;
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => _window?.WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximized(_window);

    private void OnCloseClick(object? sender, RoutedEventArgs e) => (_window as ShellWindow)?.CloseByUser();

    public static void ToggleMaximized(Window? window) =>
        window?.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
