using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>Ekranları ve üzerlerinde açılan kutuları barındırır; kutular için klavye odağını yönetir.</summary>
public sealed partial class ShellWindow : Window
{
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
}
