using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Yalnız fare/klavye/boyut olaylarını ViewModel'e iletir; iş mantığı içermez.</summary>
public sealed partial class ShellView : UserControl
{
    private const double KeyboardResizeStep = 16;

    /// <summary>Sağ panelde sekme içeriğinin yana kayma payı.</summary>
    private const double TabSlide = 56;

    private PlayerViewModel? _player;
    private VideoPlayerViewModel? _video;
    private PictureInPictureWindow? _pictureInPicture;
    private Window? _window;
    private WindowState? _stateBeforeFullScreen;

    /// <summary>Basılan Boşluk oynatmaya gitti; bırakılması da düğmeye ulaşmamalı.</summary>
    private bool _isSpaceTaken;

    public ShellView()
    {
        InitializeComponent();

        // Sağ panelde sekme değişince içerik, seçilen sekmenin durduğu yönden kayarak gelir (özellik turu 2, 3. madde).
        SidePanelTabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == SidePanelTabs && e.RemovedItems is [SidePanelTabItem old, ..] && e.AddedItems is [SidePanelTabItem chosen, ..]
                && old.Kind != chosen.Kind
                && SidePanelTabs.GetVisualDescendants().OfType<ContentPresenter>()
                    .FirstOrDefault(presenter => presenter.Name == "PART_SelectedContentHost") is { } content)
            {
                PageEntrance.Play(content, new Vector(PlaceOf(chosen) < PlaceOf(old) ? -TabSlide : TabSlide, 0));
            }
        };

        HomeHost.PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && HomeHost.IsVisible)
            {
                HomeHost.GetVisualDescendants().OfType<HomeView>().FirstOrDefault()?.OnShown();
            }
        };

        int PlaceOf(SidePanelTabItem tab) => ViewModel?.Tabs.ToList().FindIndex(other => other.Kind == tab.Kind) ?? -1;

        // Farenin yan tuşları altındaki düğme veya listeye ulaşmadan yakalanır; açık kutular kabuğun dışında olduğu için etkilenmez.
        AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnPointerPressedAnywhere, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(LinkedTextBlock.OpenedEvent, (_, e) => ViewModel?.OpenLink(e.Link));
    }

    private ShellViewModel? ViewModel => DataContext as ShellViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        _window?.KeyDown += OnWindowKeyDown;

        // Boşluk, düğme veya listeye ulaşmadan pencerede yakalanır; açık kutularda da aynı işi yapar.
        _window?.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        // Alt + ok da burada yakalanır: odak hiçbir denetimde değilken pencere Alt'lı tuşları kendisi tüketiyor.
        _window?.AddHandler(KeyDownEvent, OnNavigationKey, RoutingStrategies.Tunnel);
        _window?.AddHandler(KeyDownEvent, OnShortcutKey, RoutingStrategies.Tunnel);
        _window?.AddHandler(KeyUpEvent, OnShortcutKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        _window?.Deactivated += OnWindowDeactivated;
        AddMenuKey();
        _window?.AddHandler(KeyUpEvent, OnPreviewKeyUp, RoutingStrategies.Tunnel);
        _player = ViewModel?.Player;
        _player?.PropertyChanged += OnPlayerChanged;
        _video = ViewModel?.Video;
        _video?.PropertyChanged += OnVideoChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _player?.PropertyChanged -= OnPlayerChanged;
        _player = null;
        _video?.PropertyChanged -= OnVideoChanged;
        _video = null;
        ShowPictureInPicture(null);

        // Hesap kilitlenince karşılama ekranı tam ekranda kalmasın.
        UpdateFullScreen();
        _window?.KeyDown -= OnWindowKeyDown;
        _window?.RemoveHandler(KeyDownEvent, OnPreviewKeyDown);
        _window?.RemoveHandler(KeyDownEvent, OnNavigationKey);
        _window?.RemoveHandler(KeyDownEvent, OnShortcutKey);
        _window?.RemoveHandler(KeyUpEvent, OnShortcutKeyUp);
        _window?.Deactivated -= OnWindowDeactivated;
        _heldKey = null;
        _window?.RemoveHandler(KeyUpEvent, OnPreviewKeyUp);
        _isSpaceTaken = false;
        _window = null;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ViewModel?.OnWindowWidthChanged(e.NewSize.Width);
    }

    /// <summary>Hiçbir denetim seçili değilken tuşlar pencereye gider; kısayollar o zaman da çalışır.</summary>
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (!e.Handled && ReferenceEquals(e.Source, _window))
        {
            OnKeyDown(e);
        }
    }

    /// <summary>Esc tam ekrandan çıkar; geri al, ara ve yardım kısayolları. Yazı alanları kendi tuşlarını önce kullanır.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _player is not { } player)
        {
            return;
        }

        if (e.Key == Key.Escape && _video is { IsFullScreen: true } video)
        {
            video.ToggleFullScreenCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && player.IsFullScreen)
        {
            player.LeaveFullScreenCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Source is not TextBox && ViewModel is { } viewModel && Matches(keys => keys.Undo))
        {
            viewModel.UndoCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Source is not TextBox && ViewModel is { } model && Matches(keys => keys.Redo))
        {
            model.RedoCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.F && e.KeyModifiers == (Shortcuts?.CommandModifiers ?? KeyModifiers.Control) && ViewModel is { IsCovered: false } shell)
        {
            shell.OpenSearchCommand.Execute(null);
            Dispatcher.UIThread.Post(() => this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(box => box.Name == "SearchBox")?.Focus(), DispatcherPriority.Loaded);
            e.Handled = true;
        }
        else if (e.Key == Key.F1 && ViewModel is { IsCovered: false } main)
        {
            main.OpenHelpCommand.Execute(null);
            e.Handled = true;
        }

        bool Matches(Func<PlatformHotkeyConfiguration, List<KeyGesture>> select) =>
            Shortcuts is { } keys && select(keys).Any(gesture => gesture.Matches(e));
    }

    /// <summary>Farenin geri ve ileri tuşları, tarayıcıdaki gibi (özellik turu 2, 21. madde).</summary>
    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        var button = e.GetCurrentPoint(this).Properties.PointerUpdateKind;
        if (button is PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed)
        {
            ViewModel?.Go(isForward: button == PointerUpdateKind.XButton2Pressed);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Boş bir yere tıklamak listelerdeki seçimi bırakır (1.1.1, 8. madde). Düğmeler, yazı alanları, satırlar, kaydırma çubukları,
    /// sütun başlığı ve oynatıcı çubuğu boş yer değildir. İçe aktarmada seçim düzenleme bölümünü belirlediği için korunur.
    /// </summary>
    private void OnPointerPressedAnywhere(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Source is not Visual source || !this.IsVisualAncestorOf(source)
            || source.GetSelfAndVisualAncestors().TakeWhile(visual => visual != this).Any(IsUsed))
        {
            return;
        }

        foreach (var list in this.GetVisualDescendants().OfType<ListBox>().Where(list => list.Classes.Contains("rows") && list.Name != "ImportList").ToList())
        {
            list.UnselectAll();
        }

        static bool IsUsed(Visual visual) => visual is ListBoxItem or ScrollBar or Thumb or SongColumnsPanel or Border { Name: "PlayerArea" }
            or InputElement { Focusable: true } and not (ListBox or ScrollViewer);
    }

    /// <summary>
    /// Alt + Sol/Sağ (macOS'ta Cmd) ve klavyenin geri/ileri tuşları. macOS'ta Cmd + ok yazı alanının başına ve sonuna gider. Üstte bir kutu açıkken sayfa değişmez.
    /// </summary>
    private void OnNavigationKey(object? sender, KeyEventArgs e)
    {
        if (!IsEffectivelyEnabled || !(ReferenceEquals(e.Source, _window) || (e.Source is Visual source && this.IsVisualAncestorOf(source))))
        {
            return;
        }

        var modifier = OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Alt;
        var isArrow = e.Key is Key.Left or Key.Right && e.KeyModifiers == modifier
            && !(OperatingSystem.IsMacOS() && e.Source is TextBox);
        if (!e.Handled && (isArrow || e.Key is Key.BrowserBack or Key.BrowserForward))
        {
            ViewModel?.Go(isForward: e.Key is Key.Right or Key.BrowserForward);
            e.Handled = true;
        }
    }

    /// <summary>Windows ve Linux'ta Ctrl, macOS'ta Cmd ile çalışan kısayollar.</summary>
    private static PlatformHotkeyConfiguration? Shortcuts => Avalonia.Application.Current?.PlatformSettings?.HotkeyConfiguration;

    /// <summary>
    /// Boşluk her yerde yalnız oynatır/duraklatır (özellik turu 2, 10. madde): odaktaki düğmeye basmaz, düğmeler Enter ile çalışır.
    /// Yazı alanında boşluk yazılır; çoklu seçim yapılan içe aktarma listesinde satır seçer.
    /// </summary>
    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None || e.Source is TextBox
            || (e.Source as Visual)?.FindAncestorOfType<ListBox>()?.Classes.Contains("space-selects") == true)
        {
            return;
        }

        (_isSpaceTaken, e.Handled) = (true, true);

        // Açık video varken Boşluk onu yönetir.
        if (_video is { IsOpen: true, PictureInPicture: null } video)
        {
            video.TogglePlayCommand.Execute(null);
        }
        else if (_player?.TogglePlayCommand.CanExecute(null) == true)
        {
            _player.TogglePlayCommand.Execute(null);
        }
    }

    private void OnPreviewKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && _isSpaceTaken)
        {
            (_isSpaceTaken, e.Handled) = (false, true);
        }
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsFullScreen))
        {
            UpdateFullScreen();
            FocusPlayButton();
        }
    }

    private void OnVideoChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VideoPlayerViewModel.Mode) or nameof(VideoPlayerViewModel.Session) && _video is { } video)
        {
            // Müzik tam ekrandayken açılan video kapanınca ekran oraya döner.
            UpdateFullScreen();
            ShowPictureInPicture(video.PictureInPicture);
        }
    }

    private void ShowPictureInPicture(VideoPlayerViewModel? video)
    {
        if (video is null)
        {
            var window = _pictureInPicture;
            _pictureInPicture = null;
            window?.Close();
        }
        else if (_pictureInPicture is null && _window is { } owner)
        {
            var window = new PictureInPictureWindow { DataContext = video, FontFamily = owner.FontFamily };
            window.PlaceNear(owner);
            _pictureInPicture = window;

            // Pencere başka yolla kapatılırsa (Alt+F4) video da kapanır.
            window.Closed += (_, _) =>
            {
                if (_pictureInPicture == window)
                {
                    _pictureInPicture = null;
                    video.CloseCommand.Execute(null);
                }
            };
            window.Show();
        }
    }

    /// <summary>
    /// Video her zaman, müzik ise ayar açıkken bütün ekranı kaplar. Ayar kapalıyken oynatıcı pencerenin içinde açılır ve pencerenin
    /// durumu değişmez.
    /// </summary>
    private void UpdateFullScreen()
    {
        var isFullScreen = _video?.IsFullScreen == true || _player is { IsFullScreen: true, UsesWholeScreen: true };
        if (_window is not { } window || isFullScreen == _stateBeforeFullScreen.HasValue)
        {
            return;
        }

        (window.WindowState, _stateBeforeFullScreen) = isFullScreen
            ? (WindowState.FullScreen, window.WindowState)
            : (_stateBeforeFullScreen!.Value, (WindowState?)null);
        FocusPlayButton();
    }

    /// <summary>Odak, ekrandaki karşılık gelen düğmeye geçer; klavye kullanan kişi yerini kaybetmez.</summary>
    private void FocusPlayButton() => Dispatcher.UIThread.Post(
        () => this.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => button.Name == (ViewModel?.IsCovered == true ? "FullScreenPlayPause" : "EnterFullScreen"))?.Focus(),
        DispatcherPriority.Loaded);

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
