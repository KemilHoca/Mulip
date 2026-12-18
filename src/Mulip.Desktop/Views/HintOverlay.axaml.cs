using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Hafif karartma; yalnız işaret edilen denetimin üzeri aydınlık kalır.</summary>
public sealed class Spotlight : Control
{
    public static readonly StyledProperty<IBrush?> ShadeProperty = AvaloniaProperty.Register<Spotlight, IBrush?>(nameof(Shade));

    public static readonly StyledProperty<IBrush?> RingProperty = AvaloniaProperty.Register<Spotlight, IBrush?>(nameof(Ring));

    public static readonly StyledProperty<Rect?> TargetProperty = AvaloniaProperty.Register<Spotlight, Rect?>(nameof(Target));

    static Spotlight() => AffectsRender<Spotlight>(ShadeProperty, RingProperty, TargetProperty);

    public IBrush? Shade
    {
        get => GetValue(ShadeProperty);
        set => SetValue(ShadeProperty, value);
    }

    public IBrush? Ring
    {
        get => GetValue(RingProperty);
        set => SetValue(RingProperty, value);
    }

    /// <summary>İşaret edilen alan; boşsa bütün ekran kararır.</summary>
    public Rect? Target
    {
        get => GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var area = new Rect(Bounds.Size);
        if (Target is not { } target)
        {
            context.FillRectangle(Shade ?? Brushes.Transparent, area);
            return;
        }

        context.DrawGeometry(Shade, null, new CombinedGeometry(
            GeometryCombineMode.Exclude, new RectangleGeometry(area), new RectangleGeometry(target, 10, 10)));
        context.DrawRectangle(null, new Pen(Ring, 2), target, 10, 10);
    }
}

/// <summary>Yardım balonunu, işaret ettiği denetimin yanına yerleştirir.</summary>
public sealed partial class HintOverlay : UserControl
{
    private const double Gap = 12;

    private HintsViewModel? _hints;
    private IInputElement? _previousFocus;
    private Control? _target;
    private bool _isAttached;
    private int _frame;

    public HintOverlay() => InitializeComponent();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        _hints = DataContext as HintsViewModel;
        _hints?.PropertyChanged += OnHintChanged;
        LayoutUpdated += OnLayoutUpdated;
        _isAttached = true;
        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(OnFrame);
        Dispatcher.UIThread.Post(() => NextHint.Focus(), DispatcherPriority.Loaded);
    }

    /// <summary>
    /// Sayfa geçişinde hedef denetim süzülerek yerine gelir; bu, yerleşimi değiştirmediği için LayoutUpdated gelmez.
    /// Çerçeve kaymasın diye balon açıkken her ekran karesinde yeniden yerleştirilir.
    /// </summary>
    private void OnFrame(TimeSpan time)
    {
        if (!_isAttached)
        {
            return;
        }

        // Hedefi bulunamayan balonda arama her karede değil, saniyede birkaç kez yapılır.
        if (_target is not null || ++_frame % 15 == 0)
        {
            Place();
        }

        TopLevel.GetTopLevel(this)?.RequestAnimationFrame(OnFrame);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        LayoutUpdated -= OnLayoutUpdated;
        _isAttached = false;
        _target = null;
        _hints?.PropertyChanged -= OnHintChanged;
        _hints = null;
        _previousFocus?.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            _hints?.CloseCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnHintChanged(object? sender, PropertyChangedEventArgs e) => Place();

    private void OnLayoutUpdated(object? sender, EventArgs e) => Place();

    private void Place()
    {
        if (_hints is null || Bounds.Width <= 0)
        {
            return;
        }

        var target = FindTarget(_hints.Target);
        if (Light.Target != target)
        {
            Light.Target = target;
        }

        var size = Balloon.Bounds.Size;
        var margin = new Thickness(
            Clamp(target is { } at ? Beside(at, size).X : (Bounds.Width - size.Width) / 2, Bounds.Width - size.Width),
            Clamp(target is { } on ? Beside(on, size).Y : (Bounds.Height - size.Height) / 2, Bounds.Height - size.Height), 0, 0);
        if (Balloon.Margin != margin)
        {
            Balloon.Margin = margin;
        }
    }

    /// <summary>Yer varsa altına, yoksa üstüne; uzun denetimlerde yanına.</summary>
    private Point Beside(Rect target, Size size)
    {
        if (target.Bottom + Gap + size.Height <= Bounds.Height)
        {
            return new Point(target.Left, target.Bottom + Gap);
        }

        if (target.Top - Gap - size.Height >= 0)
        {
            return new Point(target.Left, target.Top - Gap - size.Height);
        }

        return target.Right + Gap + size.Width <= Bounds.Width
            ? new Point(target.Right + Gap, target.Top + Gap)
            : new Point(target.Right - size.Width - Gap, target.Top + Gap);
    }

    private static double Clamp(double value, double max) => Math.Round(Math.Clamp(value, Gap, Math.Max(Gap, max - Gap)));

    private Rect? FindTarget(string name)
    {
        // Bulunan denetim saklanır; her karede bütün ekranı yeniden aramak gereksiz yük olurdu.
        if (_target is not { } control || control.Name != name || !control.IsEffectivelyVisible || control.Bounds.Width <= 0
            || TopLevel.GetTopLevel(control) is null)
        {
            control = _target = this.FindAncestorOfType<ShellView>()?.GetVisualDescendants().OfType<Control>()
                .FirstOrDefault(item => item.Name == name && item.IsEffectivelyVisible && item.Bounds.Width > 0);
        }

        if (control?.TranslatePoint(default, this) is not { } corner)
        {
            return null;
        }

        var area = new Rect(corner, control.Bounds.Size).Inflate(4).Intersect(new Rect(Bounds.Size).Deflate(2));
        return area.Width > 8 && area.Height > 8 ? area : null;
    }
}
