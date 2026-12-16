using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>Her adım açılınca odağı ilk alana taşır; parola yazmak için tıklamak gerekmez.</summary>
public sealed partial class WelcomeView : UserControl
{
    public WelcomeView()
    {
        InitializeComponent();
        StepHost.PropertyChanged += (_, e) =>
        {
            if (e.Property == ContentControl.ContentProperty)
            {
                Dispatcher.UIThread.Post(FocusFirstField, DispatcherPriority.Loaded);
            }
        };
    }

    private void FocusFirstField() => StepHost.GetVisualDescendants().OfType<InputElement>()
        .FirstOrDefault(element => element.Classes.Contains("initial-focus"))?.Focus();
}
