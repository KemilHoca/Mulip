using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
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
        InterfaceScale.PropertyChanged += (_, e) =>
        {
            if (e.Property == LayoutTransformControl.LayoutTransformProperty)
            {
                Dispatcher.UIThread.Post(RefreshLayout, DispatcherPriority.Loaded);
            }
        };
        MainArea.AddHandler(GotFocusEvent, (_, e) => _lastFocusedInMainArea = e.Source as IInputElement);
        DialogLayer.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                Dispatcher.UIThread.Post(MoveFocusForDialog, DispatcherPriority.Loaded);
            }
        };
    }

    /// <summary>
    /// Ölçek ve yazı boyutu aynı anda değişince (ör. hesap açılırken) Avalonia bazı yazıların yerini eski genişlikte
    /// bırakıyor ve yazı kesiliyor; bu yüzden yerleşim baştan hesaplanır.
    /// </summary>
    private void RefreshLayout()
    {
        foreach (var control in InterfaceScale.GetVisualDescendants().OfType<Layoutable>())
        {
            control.InvalidateMeasure();
            control.InvalidateArrange();
        }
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
