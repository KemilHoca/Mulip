using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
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

    private PlayerViewModel? _player;
    private VideoPlayerViewModel? _video;
    private PictureInPictureWindow? _pictureInPicture;
    private Window? _window;
    private WindowState? _stateBeforeFullScreen;

    public ShellView()
    {
        InitializeComponent();

        // Listeler Boşluk tuşunu kendileri yutar; orada da oynat/duraklat olması beklenir.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);

        // Sağ panelde sekme değişince içerik sayfa geçişindeki gibi belirir.
        SidePanelTabs.SelectionChanged += (_, e) =>
        {
            if (e.Source == SidePanelTabs && e.RemovedItems.Count > 0
                && SidePanelTabs.GetVisualDescendants().OfType<ContentPresenter>()
                    .FirstOrDefault(presenter => presenter.Name == "PART_SelectedContentHost") is { } content)
            {
                PageEntrance.Play(content);
            }
        };
    }

    private ShellViewModel? ViewModel => DataContext as ShellViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        _window?.KeyDown += OnWindowKeyDown;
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
        ShowFullScreen(false);
        _window?.KeyDown -= OnWindowKeyDown;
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

    /// <summary>Boşluk oynatır/duraklatır, Esc tam ekrandan çıkar. Yazı alanları ve düğmeler kendi tuşlarını önce kullanır.</summary>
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
        else if (e.Key == Key.Space && e.Source is not (TextBox or Button))
        {
            TogglePlay(e);
        }

        bool Matches(Func<PlatformHotkeyConfiguration, List<KeyGesture>> select) =>
            Shortcuts is { } keys && select(keys).Any(gesture => gesture.Matches(e));
    }

    /// <summary>Windows ve Linux'ta Ctrl, macOS'ta Cmd ile çalışan kısayollar.</summary>
    private static PlatformHotkeyConfiguration? Shortcuts => Avalonia.Application.Current?.PlatformSettings?.HotkeyConfiguration;

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space && (e.Source as ListBoxItem)?.FindAncestorOfType<ListBox>() is { } list
            && !list.Classes.Contains("space-selects"))
        {
            TogglePlay(e);
        }
    }

    private void TogglePlay(KeyEventArgs e)
    {
        // Açık video varken Boşluk onu yönetir.
        if (_video is { IsOpen: true, PictureInPicture: null } video)
        {
            video.TogglePlayCommand.Execute(null);
            e.Handled = true;
            return;
        }

        if (_player?.TogglePlayCommand.CanExecute(null) == true)
        {
            _player.TogglePlayCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlayerViewModel.IsFullScreen))
        {
            ShowFullScreen(_player!.IsFullScreen);
        }
    }

    private void OnVideoChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(VideoPlayerViewModel.Mode) or nameof(VideoPlayerViewModel.Session) && _video is { } video)
        {
            // Müzik tam ekrandayken açılan video kapanınca ekran oraya döner.
            ShowFullScreen(video.IsFullScreen || _player?.IsFullScreen == true);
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

    private void ShowFullScreen(bool isFullScreen)
    {
        if (_window is not { } window || isFullScreen == _stateBeforeFullScreen.HasValue)
        {
            return;
        }

        (window.WindowState, _stateBeforeFullScreen) = isFullScreen
            ? (WindowState.FullScreen, window.WindowState)
            : (_stateBeforeFullScreen!.Value, (WindowState?)null);

        // Odak, ekrandaki karşılık gelen düğmeye geçer; klavye kullanan kişi yerini kaybetmez.
        Dispatcher.UIThread.Post(
            () => this.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => button.Name == (isFullScreen ? "FullScreenPlayPause" : "EnterFullScreen"))?.Focus(),
            DispatcherPriority.Loaded);
    }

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
