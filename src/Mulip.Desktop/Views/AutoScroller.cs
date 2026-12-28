using System.Diagnostics;
using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>
/// Tarayıcılardaki gibi orta tuşla otomatik kaydırma (karar: 18.12.2026). Orta tuşa basılan yerde bir işaret çıkar;
/// fare işaretten uzaklaştıkça sayfa o yöne daha hızlı kayar.
/// <list type="bullet">
/// <item>Tıklayıp bırakınca kaydırma sürer; herhangi bir tıklama, tekerlek veya Esc durdurur.</item>
/// <item>Basılı tutup sürükleyince, tuş bırakıldığında durur.</item>
/// </list>
/// </summary>
public sealed class AutoScroller
{
    /// <summary>İşaretin çevresinde kaydırmanın başlamadığı alan.</summary>
    private const double DeadZone = 12;

    /// <summary>Uzaklığın her pikseli için saniyede kayan piksel.</summary>
    private const double SpeedPerPixel = 6;

    private const double MaxSpeed = 4000;

    /// <summary>Bundan uzun basılı tutmak veya daha uzağa sürüklemek "basılı tut" sayılır.</summary>
    private static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// Kaydırma adımları düzensiz aralıklarla gelir; listede yeni satır hazırlanırken bir adım 40 ms'yi bulur. Çizim tarafı her
    /// adımı bu süreye yayar ve arada kalan kareleri kendisi doldurur (1.1.1, 14. madde).
    /// </summary>
    private static readonly TimeSpan Smoothing = TimeSpan.FromMilliseconds(40);

    /// <summary>Yayılan hareket hedefin biraz gerisindedir; satırlar görünen alanın bu kadar dışında da hazır tutulur.</summary>
    private const double RowsKept = 0.25;

    private readonly Window _window;
    private ScrollViewer? _scroller;
    private Control? _mark;
    private Point _origin;
    private Point _pointer;
    private long _pressedAt;
    private long _lastFrame;
    private bool _hasDragged;

    public AutoScroller(Window window)
    {
        _window = window;
        window.AddHandler(InputElement.PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.PointerWheelChangedEvent, (_, _) => Stop(), RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        window.Deactivated += (_, _) => Stop();
    }

    public bool IsActive => _scroller is not null;

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (IsActive)
        {
            // Kaydırma sürerken yapılan tıklama yalnız kaydırmayı durdurur, altındaki düğmeye ulaşmaz.
            Stop();
            e.Handled = true;
            return;
        }

        if (!e.GetCurrentPoint(_window).Properties.IsMiddleButtonPressed || ScrollerUnder(e.Source as Visual) is not { } scroller)
        {
            return;
        }

        _scroller = scroller;
        _origin = _pointer = e.GetPosition(_window);
        _pressedAt = _lastFrame = Stopwatch.GetTimestamp();
        _hasDragged = false;
        SetSmooth(scroller, true);
        ShowMark(CanScroll(scroller, vertical: false), CanScroll(scroller, vertical: true));
        _window.RequestAnimationFrame(_ => Step());
        e.Handled = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (IsActive && e.InitialPressMouseButton == MouseButton.Middle
            && (_hasDragged || Stopwatch.GetElapsedTime(_pressedAt) > HoldTime))
        {
            Stop();
        }
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (!IsActive)
        {
            return;
        }

        _pointer = e.GetPosition(_window);
        _hasDragged |= Point.Distance(_pointer, _origin) > DeadZone * 2;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (IsActive && e.Key == Key.Escape)
        {
            Stop();
            e.Handled = true;
        }
    }

    /// <summary>Her ekran karesinde, geçen süre ve farenin uzaklığı kadar kaydırır.</summary>
    private void Step()
    {
        if (_scroller is not { } scroller)
        {
            return;
        }

        var now = Stopwatch.GetTimestamp();
        var seconds = Math.Min(0.1, Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds);
        _lastFrame = now;
        var offset = scroller.Offset;
        var x = CanScroll(scroller, vertical: false) ? offset.X + (SpeedOf(_pointer.X - _origin.X) * seconds) : offset.X;
        var y = CanScroll(scroller, vertical: true) ? offset.Y + (SpeedOf(_pointer.Y - _origin.Y) * seconds) : offset.Y;
        scroller.Offset = new Vector(
            Math.Clamp(x, 0, Math.Max(0, scroller.Extent.Width - scroller.Viewport.Width)),
            Math.Clamp(y, 0, Math.Max(0, scroller.Extent.Height - scroller.Viewport.Height)));
        _window.RequestAnimationFrame(_ => Step());
    }

    /// <summary>İçeriğin yer değiştirmesini çizim tarafında yumuşatır veya bunu kaldırır; tekerlek ve çubuk etkilenmez.</summary>
    internal static void SetSmooth(ScrollViewer scroller, bool isSmooth)
    {
        if (scroller.Presenter?.Child is not { } content || ElementComposition.GetElementVisual(content) is not { } visual)
        {
            return;
        }

        if (content.GetSelfAndVisualDescendants().OfType<VirtualizingStackPanel>().FirstOrDefault() is { } rows)
        {
            rows.CacheLength = isSmooth ? RowsKept : 0;
        }

        if (!isSmooth)
        {
            visual.ImplicitAnimations = null;
            return;
        }

        var move = visual.Compositor.CreateVector3DKeyFrameAnimation();
        move.Target = "Offset";
        move.Duration = Smoothing;
        move.InsertExpressionKeyFrame(1, "this.FinalValue", new LinearEasing());
        var animations = visual.Compositor.CreateImplicitAnimationCollection();
        animations["Offset"] = move;
        visual.ImplicitAnimations = animations;
    }

    private static double SpeedOf(double distance)
    {
        var beyond = Math.Abs(distance) - DeadZone;
        return beyond <= 0 ? 0 : Math.Sign(distance) * Math.Min(MaxSpeed, beyond * SpeedPerPixel);
    }

    private void Stop()
    {
        if (_scroller is null)
        {
            return;
        }

        SetSmooth(_scroller, false);
        _scroller = null;
        _window.Cursor = null;
        if (_mark is { } mark && OverlayLayer.GetOverlayLayer(_window) is { } layer)
        {
            layer.Children.Remove(mark);
        }

        _mark = null;
    }

    /// <summary>Basılan yerin içindeki, gerçekten kayabilen en yakın kaydırma alanı.</summary>
    private static ScrollViewer? ScrollerUnder(Visual? visual) =>
        visual?.GetSelfAndVisualAncestors().OfType<ScrollViewer>()
            .FirstOrDefault(scroller => CanScroll(scroller, vertical: true) || CanScroll(scroller, vertical: false));

    private static bool CanScroll(ScrollViewer scroller, bool vertical) => vertical
        ? scroller.VerticalScrollBarVisibility != ScrollBarVisibility.Disabled && scroller.Extent.Height > scroller.Viewport.Height + 1
        : scroller.HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled && scroller.Extent.Width > scroller.Viewport.Width + 1;

    /// <summary>Basılan yere, kayabilen yönleri gösteren yuvarlak işaret koyar.</summary>
    private void ShowMark(bool horizontal, bool vertical)
    {
        _window.Cursor = new Cursor(horizontal && vertical ? StandardCursorType.SizeAll
            : vertical ? StandardCursorType.SizeNorthSouth : StandardCursorType.SizeWestEast);
        if (OverlayLayer.GetOverlayLayer(_window) is not { } layer)
        {
            return;
        }

        const double Size = 30;
        var arrows = new Avalonia.Controls.Shapes.Path
        {
            Data = Geometry.Parse((vertical ? "M15,5 L11,10 L19,10 Z M15,25 L11,20 L19,20 Z " : "")
                + (horizontal ? "M5,15 L10,11 L10,19 Z M25,15 L20,11 L20,19 Z" : "")),
            Fill = _window.FindResource("Brush.Text") as IBrush ?? Brushes.White,
        };
        var mark = new Border
        {
            Name = "AutoScrollMark",
            Width = Size,
            Height = Size,
            CornerRadius = new CornerRadius(Size / 2),
            Background = _window.FindResource("Brush.Surface") as IBrush,
            BorderBrush = _window.FindResource("Brush.Border") as IBrush,
            BorderThickness = new Thickness(1),
            IsHitTestVisible = false,
            Child = new Canvas { Width = Size, Height = Size, Children = { arrows }, HorizontalAlignment = HorizontalAlignment.Center },
        };
        Canvas.SetLeft(mark, _origin.X - (Size / 2));
        Canvas.SetTop(mark, _origin.Y - (Size / 2));
        layer.Children.Add(mark);
        _mark = mark;
    }
}
