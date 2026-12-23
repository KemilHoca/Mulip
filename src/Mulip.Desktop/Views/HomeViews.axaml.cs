using Avalonia.Controls;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

public sealed partial class HomeView : UserControl
{
    public HomeView() => InitializeComponent();

    /// <summary>Sayfa kaldırılmaz, gizlenir (bkz. ShellView); yeniden açılınca baştan başlar.</summary>
    public void OnShown()
    {
        foreach (var indicator in this.GetVisualDescendants().OfType<PlayingIndicator>())
        {
            indicator.Resume();
        }

        foreach (var scroller in this.GetVisualDescendants().OfType<ScrollViewer>())
        {
            scroller.Offset = default;
        }
    }
}

public sealed partial class ShelfPageView : UserControl
{
    public ShelfPageView() => InitializeComponent();
}

public sealed partial class HomeSettingsView : UserControl
{
    public HomeSettingsView() => InitializeComponent();
}
