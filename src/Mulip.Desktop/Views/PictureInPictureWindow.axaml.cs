using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Diğer pencerelerin üstünde duran küçük video. Boş yerinden tutulup taşınır.</summary>
public sealed partial class PictureInPictureWindow : Window
{
    private const int ScreenMargin = 24;

    public PictureInPictureWindow() => InitializeComponent();

    /// <summary>Verilen pencerenin bulunduğu ekranın sağ altında açılır.</summary>
    public void PlaceNear(Window owner)
    {
        if ((owner.Screens.ScreenFromWindow(owner) ?? owner.Screens.Primary) is { } screen)
        {
            var size = PixelSize.FromSize(new Size(Width, Height), screen.Scaling);
            Position = new PixelPoint(
                screen.WorkingArea.Right - size.Width - ScreenMargin, screen.WorkingArea.Bottom - size.Height - ScreenMargin);
        }
    }

    protected override void OnPointerEntered(PointerEventArgs e)
    {
        base.OnPointerEntered(e);
        Controls.IsVisible = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Controls.IsVisible = IsActive && IsKeyboardFocusWithin;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.Handled && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        Controls.IsVisible = true;
        if (!e.Handled && e.Key is Key.Escape or Key.Space && DataContext is VideoPlayerViewModel video)
        {
            (e.Key == Key.Escape ? video.TogglePictureInPictureCommand : video.TogglePlayCommand).Execute(null);
            e.Handled = true;
        }
    }
}
