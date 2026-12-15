using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yalnız fare/klavye/pencere olaylarını ViewModel'e iletir; iş mantığı içermez.</summary>
public sealed partial class ShellWindow : Window
{
    private const double KeyboardResizeStep = 16;

    private IInputElement? _lastFocusedInMainArea;

    public ShellWindow()
    {
        InitializeComponent();
        MainArea.AddHandler(GotFocusEvent, (_, e) => _lastFocusedInMainArea = e.Source as IInputElement);
        DialogLayer.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                Dispatcher.UIThread.Post(MoveFocusForDialog, DispatcherPriority.Loaded);
            }
        };
    }

    private ShellViewModel? ViewModel => DataContext as ShellViewModel;

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ViewModel?.OnWindowWidthChanged(e.NewSize.Width);
    }

    /// <summary>Kutu açılınca odağı içine, kapanınca önceki yerine taşır.</summary>
    private void MoveFocusForDialog()
    {
        if (DialogLayer.IsVisible)
        {
            DialogHost.GetVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(element => element.Classes.Contains("initial-focus"))?.Focus();
        }
        else
        {
            _lastFocusedInMainArea?.Focus();
        }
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
