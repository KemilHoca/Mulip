using Avalonia;
using Avalonia.Controls;

namespace Mulip.Desktop.Views;

public sealed partial class NewPasswordView : UserControl
{
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<NewPasswordView, string?>(nameof(Label));

    public static readonly StyledProperty<string?> HintProperty =
        AvaloniaProperty.Register<NewPasswordView, string?>(nameof(Hint));

    public NewPasswordView() => InitializeComponent();

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string? Hint
    {
        get => GetValue(HintProperty);
        set => SetValue(HintProperty, value);
    }
}
