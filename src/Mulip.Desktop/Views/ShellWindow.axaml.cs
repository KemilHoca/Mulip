using Avalonia.Controls;
using Avalonia.Input;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yalnız fare/klavye/pencere olaylarını ViewModel'e iletir; iş mantığı içermez.</summary>
public sealed partial class ShellWindow : Window
{
    private const double KeyboardResizeStep = 16;

    public ShellWindow() => InitializeComponent();

    private ShellViewModel? ViewModel => DataContext as ShellViewModel;

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ViewModel?.OnWindowWidthChanged(e.NewSize.Width);
    }

    // Tutamaç panelin sol kenarındadır: sola sürüklemek paneli genişletir.
    private void OnSidePanelDrag(object? sender, VectorEventArgs e) => ViewModel?.ResizeSidePanel(-e.Vector.X);

    private void OnSidePanelDragCompleted(object? sender, VectorEventArgs e) => _ = ViewModel?.SaveSidePanelWidthAsync();

    private void OnSidePanelKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Left or Key.Right))
        {
            return;
        }

        ViewModel?.ResizeSidePanel(e.Key == Key.Left ? KeyboardResizeStep : -KeyboardResizeStep);
        _ = ViewModel?.SaveSidePanelWidthAsync();
        e.Handled = true;
    }
}
