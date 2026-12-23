using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace Mulip.Desktop.Views;

public sealed partial class ReleaseChangesView : UserControl
{
    public ReleaseChangesView()
    {
        InitializeComponent();
        // Başka sürüm seçilince okumaya baştan başlanır.
        ChangesVersion.SelectionChanged += (_, _) => ChangesScroller.Offset = default;
    }
}

/// <summary><c>**</c> arasındaki yerleri kalın yazar.</summary>
public sealed class BoldTextBlock : TextBlock
{
    public static readonly StyledProperty<string?> MarkedProperty = AvaloniaProperty.Register<BoldTextBlock, string?>(nameof(Marked));

    public string? Marked
    {
        get => GetValue(MarkedProperty);
        set => SetValue(MarkedProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MarkedProperty)
        {
            // Tek sıradaki parçalar işaretlerin arasındadır.
            Inlines = [.. (Marked ?? string.Empty).Split("**").Select((part, index) =>
                new Run(part) { FontWeight = index % 2 == 1 ? FontWeight.SemiBold : FontWeight.Normal })];
        }
    }
}
