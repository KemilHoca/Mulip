using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Mulip.Desktop.Views;

/// <summary>
/// Şarkı konumu çubuğu. Sürüklerken çalan konum tutamacı geri çekmez; yeni konum yalnız bırakınca uygulanır.
/// </summary>
public sealed class SeekSlider : Slider
{
    public static readonly StyledProperty<double> PositionProperty =
        AvaloniaProperty.Register<SeekSlider, double>(nameof(Position));

    public static readonly StyledProperty<ICommand?> SeekCommandProperty =
        AvaloniaProperty.Register<SeekSlider, ICommand?>(nameof(SeekCommand));

    private bool _isDragging;

    public SeekSlider()
    {
        (SmallChange, LargeChange) = (5, 15);
        AddHandler(PointerPressedEvent, (_, _) => _isDragging = true, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, (_, _) => FinishDragging(), RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, (_, _) => FinishDragging(), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>Çalan konum.</summary>
    public double Position
    {
        get => GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    /// <summary>Kullanıcının seçtiği saniyeyle çağrılır.</summary>
    public ICommand? SeekCommand
    {
        get => GetValue(SeekCommandProperty);
        set => SetValue(SeekCommandProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(Slider);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (!_isDragging && (change.Property == PositionProperty || change.Property == MaximumProperty))
        {
            SetCurrentValue(ValueProperty, Position);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        var before = Value;
        base.OnKeyDown(e);
        if (Value != before)
        {
            SeekCommand?.Execute(Value);
        }
    }

    private void FinishDragging()
    {
        if (_isDragging)
        {
            _isDragging = false;
            SeekCommand?.Execute(Value);
        }
    }
}
