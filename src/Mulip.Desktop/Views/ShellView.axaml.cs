using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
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
    private Window? _window;
    private WindowState? _stateBeforeFullScreen;

    public ShellView()
    {
        InitializeComponent();

        // Listeler Boşluk tuşunu kendileri yutar; orada da oynat/duraklat olması beklenir.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private ShellViewModel? ViewModel => DataContext as ShellViewModel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this) as Window;
        _player = ViewModel?.Player;
        _player?.PropertyChanged += OnPlayerChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _player?.PropertyChanged -= OnPlayerChanged;
        _player = null;

        // Hesap kilitlenince karşılama ekranı tam ekranda kalmasın.
        ShowFullScreen(false);
        _window = null;
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        ViewModel?.OnWindowWidthChanged(e.NewSize.Width);
    }

    /// <summary>Boşluk oynatır/duraklatır, Esc tam ekrandan çıkar. Yazı alanları ve düğmeler kendi tuşlarını önce kullanır.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || _player is not { } player)
        {
            return;
        }

        if (e.Key == Key.Escape && player.IsFullScreen)
        {
            player.LeaveFullScreenCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.KeyModifiers == KeyModifiers.Control && e.Key is Key.Z or Key.Y && e.Source is not TextBox && ViewModel is { } viewModel)
        {
            (e.Key == Key.Z ? viewModel.UndoCommand : viewModel.RedoCommand).Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Space && e.Source is not (TextBox or Button))
        {
            TogglePlay(e);
        }
    }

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
