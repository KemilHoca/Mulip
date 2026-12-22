using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Mulip.Desktop.Views;

/// <summary>Ekranları ve üzerlerinde açılan kutuları barındırır; kutular için klavye odağını yönetir.</summary>
public sealed partial class ShellWindow : Window
{
    /// <summary>Pencerenin üstünde, tutup taşımaya yarayan boş alanın yüksekliği.</summary>
    private const double DragHeight = 48;

    /// <summary>
    /// Windows'ta başlık çubuğu kaldırılır, düğmeleri uygulama çizer. Linux'ta sistemin çubuğu kaldırılamıyor (22.12.2026'da WSL'de
    /// denendi, düğmeler iki kat göründü); macOS'ta ise denenmedi. İkisinde de sistemin çubuğu kalır.
    /// </summary>
    public static bool DrawsOwnButtons { get; } = OperatingSystem.IsWindows();

    private IInputElement? _lastFocusedInMainArea;

    /// <summary>Orta tuşla otomatik kaydırma.</summary>
    public AutoScroller AutoScroll { get; }

    public ShellWindow()
    {
        InitializeComponent();
        if (DrawsOwnButtons)
        {
            ExtendClientAreaToDecorationsHint = true;
            WindowDrawnDecorations.SetTitleBarDecorations(this, TitleBarDecorations.None);
            Resources["Padding.SidePanel"] = new Thickness(20, 40, 20, 20);
            Resources["Padding.Notice"] = new Thickness(16, 6, 150, 6);
            AddHandler(PointerPressedEvent, OnTopPressed);
        }
        else
        {
            WindowArea.Children.Remove(OwnButtons);
        }

        // Ekranı kaplayan pencerenin kenarı ekranın dışına taşar; içerik o kadar içeri alınır.
        WindowArea[!MarginProperty] = this[!OffScreenMarginProperty];
        InterfaceScale.PropertyChanged += (_, e) =>
        {
            if (e.Property == LayoutTransformControl.LayoutTransformProperty)
            {
                Dispatcher.UIThread.Post(RefreshLayout, DispatcherPriority.Loaded);
            }
        };
        MainArea.AddHandler(GotFocusEvent, (_, e) => _lastFocusedInMainArea = e.Source as IInputElement);
        AutoScroll = new AutoScroller(this);
        PageEntrance.Attach(MainArea);
        DialogLayer.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty)
            {
                Dispatcher.UIThread.Post(MoveFocusForDialog, DispatcherPriority.Loaded);
            }
        };
    }

    /// <summary>
    /// Pencereyi uygulamanın kendi X düğmesi kapatıyor. Avalonia bunu programın kapatması sayar; oysa kullanıcının isteğidir ve
    /// "tepsiye küçült" ayarı geçerlidir.
    /// </summary>
    public bool IsClosingByUser { get; private set; }

    public void CloseByUser()
    {
        IsClosingByUser = true;
        Close();
        IsClosingByUser = false;
    }

    /// <summary>Süren giriş animasyonu; yoksa <c>null</c>.</summary>
    public SplashScreen? Splash { get; private set; }

    /// <summary>
    /// Giriş animasyonunu bütün pencerenin üstünde oynatır; hareket azaltma açıksa oynatmaz. Yalnız uygulama başlarken çağrılır:
    /// tepsiden geri gelen pencere zaten açıktır.
    /// </summary>
    public void PlaySplash()
    {
        if (Splash is not null || RowShift.IsMotionReduced(this))
        {
            return;
        }

        ParticleField? field = null;
        var splash = new SplashScreen(this.TryFindResource("Brush.Accent", ActualThemeVariant, out var accent) && accent is IBrush brush ? brush : Brushes.White);
        splash.Uncovering = Uncover;

        // Siyahın altında kalan ekran, dağılma yaklaşana kadar boşuna çizilmez.
        InterfaceScale.Opacity = 0;
        Splash = splash;
        WindowArea.Children.Add(splash);
        AddHandler(KeyDownEvent, SkipSplash, RoutingStrategies.Tunnel);
        splash.Finished += (_, _) =>
        {
            RemoveHandler(KeyDownEvent, SkipSplash);
            WindowArea.Children.Remove(splash);
            InterfaceScale.Opacity = 1;
            field?.IsHeld = false;
            Splash = null;
        };

        IReadOnlyList<Speck> Uncover()
        {
            InterfaceScale.Opacity = 1;
            UpdateLayout();
            field = MainArea.GetVisualDescendants().OfType<ParticleField>().FirstOrDefault();
            if (field?.TransformToVisual(splash) is not { } place)
            {
                return [];
            }

            field.IsHeld = true;
            return [.. field.Snapshot().Select(speck => speck with { Place = speck.Place.Transform(place), Radius = speck.Radius * place.M11 })];
        }

        void SkipSplash(object? sender, KeyEventArgs e)
        {
            splash.Skip();
            e.Handled = true;
        }
    }

    /// <summary>
    /// Üstteki boş alandan tutunca pencere taşınır, çift tıklayınca büyür veya eski boyuna döner. Düğme, liste ve yazı alanları
    /// basışı kendileri kullandığı için buraya gelmez.
    /// </summary>
    private void OnTopPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || WindowState == WindowState.FullScreen || e.GetPosition(this).Y > DragHeight || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed
            || (e.Source as Visual)?.GetSelfAndVisualAncestors().Any(visual => visual is Button or ListBoxItem or TextBox or Thumb or LinkedTextBlock or ScrollBar) == true)
        {
            return;
        }

        e.Handled = true;
        if (e.ClickCount == 2)
        {
            WindowButtons.ToggleMaximized(this);
        }
        else if (e.ClickCount == 1)
        {
            BeginMoveDrag(e);
        }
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
