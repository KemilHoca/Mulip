using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>
/// Klavye kısayolları (karar: 24.12.2026; Belge 01 §18). Müzik kısayolları her sayfada Ctrl ile, tam ekranda tek harfle çalışır.
/// Yazı alanında harfler ve oklar yazıya aittir. Kullanıcıya gösterilen liste <c>Resources/Guide.*.md</c> dosyalarındadır.
/// </summary>
public sealed partial class ShellView
{
    private const double SeekStep = 5;
    private const int VolumeStep = 5;

    /// <summary>Basılı tutulan tuş; aç/kapa kısayolları tuş bırakılana kadar yinelenmez.</summary>
    private Key? _heldKey;

    /// <param name="Repeats">Tuş basılı tutulunca sürer (ses, sarma).</param>
    private sealed record Shortcut(Action Run, bool Repeats = false);

    /// <summary>Windows ve Linux'ta Ctrl, macOS'ta Cmd.</summary>
    internal static KeyModifiers CommandKey => Shortcuts?.CommandModifiers ?? KeyModifiers.Control;

    /// <summary>Önceki/sonraki şarkı. macOS'ta Cmd + ok sayfalar arasında gezdiği için Option kullanılır.</summary>
    private static KeyModifiers SongKey => OperatingSystem.IsMacOS() ? KeyModifiers.Alt : KeyModifiers.Control;

    /// <summary>Sağ tık menüsünü menü tuşu gibi Shift + F10 da açar; Avalonia bunu her sistemde tanımlamaz.</summary>
    private static void AddMenuKey()
    {
        var gesture = new KeyGesture(Key.F10, KeyModifiers.Shift);
        if (Shortcuts is { } shortcuts && !shortcuts.OpenContextMenu.Contains(gesture))
        {
            shortcuts.OpenContextMenu.Add(gesture);
        }
    }

    private void OnShortcutKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || !IsEffectivelyEnabled || ViewModel is not { } shell)
        {
            return;
        }

        if ((ReferenceEquals(e.Source, _window) || (e.Source is Visual source && this.IsVisualAncestorOf(source)))
            && FindShortcut(shell, e) is { } shortcut)
        {
            e.Handled = true;
            if (shortcut.Repeats || _heldKey != e.Key)
            {
                _heldKey = e.Key;
                shortcut.Run();
            }
        }
    }

    private Shortcut? FindShortcut(ShellViewModel shell, KeyEventArgs e)
    {
        if (shell.Video.IsFullScreen)
        {
            return VideoShortcut(shell.Video, e);
        }

        if (shell.Player.IsFullScreen)
        {
            return FullScreenShortcut(shell.Player, e) ?? PlaybackShortcut(shell, e);
        }

        var isInVideo = shell.Video.Inline is not null && e.Source is Visual source && VideoHost.IsVisualAncestorOf(source);
        return (isInVideo ? VideoShortcut(shell.Video, e) : null) ?? PlaybackShortcut(shell, e) ?? PageShortcut(shell, e);
    }

    /// <summary>Müzik tam ekrandayken tek tuşla çalışanlar.</summary>
    private Shortcut? FullScreenShortcut(PlayerViewModel player, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None || e.Source is TextBox)
        {
            return null;
        }

        return e.Key switch
        {
            Key.Left or Key.Right or Key.Up or Key.Down when IsInside<ComboBox>(e) => null,
            Key.Right => new(() => player.SeekBy(SeekStep), Repeats: true),
            Key.Left => new(() => player.SeekBy(-SeekStep), Repeats: true),

            // Klavyeyle açılan kuyrukta satırlar arasında gezilir; fareyle tıklanan satır okları almaz.
            Key.Up or Key.Down when (e.Source as ListBoxItem)?.Classes.Contains(":focus-visible") == true => null,
            Key.Up => new(() => player.ChangeVolume(VolumeStep), Repeats: true),
            Key.Down => new(() => player.ChangeVolume(-VolumeStep), Repeats: true),
            Key.N => Run(player.NextCommand),
            Key.P => Run(player.PreviousCommand),
            Key.F => Run(player.ToggleFavoriteCommand),
            Key.S => Run(player.CycleShuffleCommand),
            Key.R => Run(player.CycleRepeatCommand),
            Key.M => Run(player.ToggleMuteCommand),
            Key.L => Run(player.ToggleFullScreenLyricsCommand),
            Key.Q => new(() => ToggleFullScreenQueue(player)),
            Key.C => new(() => OpenMenu("CanvasMenu")),
            Key.Z => new(() => OpenMenu("FullScreenSleep")),
            _ => null,
        };
    }

    /// <summary>Tam ekranda ve sayfalarda aynı olan müzik kısayolları.</summary>
    private static Shortcut? PlaybackShortcut(ShellViewModel shell, KeyEventArgs e)
    {
        var player = shell.Player;
        if (e.KeyModifiers == KeyModifiers.None)
        {
            return e.Key != Key.F11 ? null
                : shell.Video.IsOpen && shell.Video.PictureInPicture is null ? Run(shell.Video.ToggleFullScreenCommand)
                : Run(player.IsFullScreen ? player.LeaveFullScreenCommand : player.EnterFullScreenCommand);
        }

        if (e.KeyModifiers == CommandKey)
        {
            switch (e.Key)
            {
                case Key.S:
                    return Run(player.CycleShuffleCommand);
                case Key.R:
                    return Run(player.CycleRepeatCommand);
                case Key.M:
                    return Run(player.ToggleMuteCommand);
                case Key.D:
                    return Run(player.ToggleFavoriteCommand);
            }
        }

        if (e.Source is TextBox)
        {
            return null;
        }

        if (e.KeyModifiers == SongKey && e.Key is Key.Left or Key.Right)
        {
            return Run(e.Key == Key.Right ? player.NextCommand : player.PreviousCommand);
        }

        if (e.KeyModifiers == CommandKey && e.Key is Key.Up or Key.Down && !IsPickingRows(e))
        {
            return new(() => player.ChangeVolume(e.Key == Key.Up ? VolumeStep : -VolumeStep), Repeats: true);
        }

        // Kart ızgarasında Shift + ok seçimi genişletir.
        if (e.KeyModifiers == KeyModifiers.Shift && e.Key is Key.Left or Key.Right && !IsInside<VirtualizingTilePanel>(e))
        {
            return new(() => player.SeekBy(e.Key == Key.Right ? SeekStep : -SeekStep), Repeats: true);
        }

        return e.KeyModifiers == KeyModifiers.Alt && DigitOf(e.Key) is { } digit ? new(() => player.Volume = VolumeOf(digit)) : null;
    }

    /// <summary>Tam ekran video ve odak videodayken uygulama içi video.</summary>
    private static Shortcut? VideoShortcut(VideoPlayerViewModel video, KeyEventArgs e)
    {
        if (e.Source is TextBox)
        {
            return null;
        }

        if (e.KeyModifiers == KeyModifiers.Alt && DigitOf(e.Key) is { } digit)
        {
            return new(() => video.Volume = VolumeOf(digit));
        }

        return e.KeyModifiers != KeyModifiers.None ? null : e.Key switch
        {
            Key.Right => new(() => video.SeekBy(SeekStep), Repeats: true),
            Key.Left => new(() => video.SeekBy(-SeekStep), Repeats: true),
            Key.Up => new(() => video.Volume += VolumeStep, Repeats: true),
            Key.Down => new(() => video.Volume -= VolumeStep, Repeats: true),
            Key.M => Run(video.ToggleMuteCommand),
            Key.F or Key.F11 => Run(video.ToggleFullScreenCommand),
            _ => null,
        };
    }

    /// <summary>Sayfalar ve paneller arasında gezinme.</summary>
    private Shortcut? PageShortcut(ShellViewModel shell, KeyEventArgs e)
    {
        // Seçim kutusunda Alt + Aşağı listeyi açar.
        if (e.KeyModifiers == KeyModifiers.Alt && e.Key is Key.Up or Key.Down && !IsInside<ComboBox>(e))
        {
            return new(() => shell.StepPage(e.Key == Key.Up ? -1 : 1), Repeats: true);
        }

        // Sekme tuşu macOS'ta da Control iledir; Cmd + Tab sistemindir.
        if (e.Key == Key.Tab && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.Control)
        {
            return new(() => shell.StepTab(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1));
        }

        if (e.Key == Key.F6 && (e.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None)
        {
            return new(() => FocusNextArea(e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1));
        }

        if (e.KeyModifiers != CommandKey)
        {
            return null;
        }

        return e.Key switch
        {
            Key.B => Run(shell.ToggleNavigationCommand),
            Key.P => Run(shell.ToggleSidePanelCommand),
            Key.OemComma => new(() => shell.SelectedNavigationItem = shell.NavigationItems.First(item => item.Page == AppPage.Settings)),
            _ when DigitOf(e.Key) is > 0 and var number => new(() => shell.SelectedNavigationItem = shell.NavigationItems[number - 1]),
            _ => null,
        };
    }

    private void OnShortcutKeyUp(object? sender, KeyEventArgs e)
    {
        if (e.Key == _heldKey)
        {
            _heldKey = null;
        }
    }

    /// <summary>Pencereden çıkınca tuşun bırakıldığı görülmez.</summary>
    private void OnWindowDeactivated(object? sender, EventArgs e) => _heldKey = null;

    private static Shortcut Run(ICommand command) => new(() =>
    {
        if (command.CanExecute(null))
        {
            command.Execute(null);
        }
    });

    /// <summary>On rakam sesi eşit böler: 0 sessiz, 9 yüzde 100.</summary>
    private static int VolumeOf(int digit) => (int)Math.Round(digit * 100 / 9.0);

    private static int? DigitOf(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => key - Key.D0,
        >= Key.NumPad0 and <= Key.NumPad9 => key - Key.NumPad0,
        _ => null,
    };

    private static bool IsInside<T>(KeyEventArgs e) where T : Visual => (e.Source as Visual)?.FindAncestorOfType<T>(includeSelf: true) is not null;

    /// <summary>İçe aktarma listesinde Ctrl + ok seçimi bozmadan gezer.</summary>
    private static bool IsPickingRows(KeyEventArgs e) =>
        (e.Source as Visual)?.FindAncestorOfType<ListBox>(includeSelf: true)?.Classes.Contains("space-selects") == true;

    private Button? MenuButton(string name) => this.GetVisualDescendants().OfType<Control>().FirstOrDefault(control => control.Name == name) switch
    {
        Button button => button,
        SleepTimerButton { Content: Button button } => button,
        _ => null,
    };

    /// <summary>
    /// Tam ekranda Canvas ve uyku menüsü, açan harfle kapanır. Menü ayrı bir katmandadır; içindeyken basılan tuş ana pencereye
    /// ulaşmadığı için orada da dinlenir.
    /// </summary>
    private void OpenMenu(string name)
    {
        if (MenuButton(name) is not { Flyout: { } flyout } button)
        {
            return;
        }

        if (flyout.IsOpen)
        {
            flyout.Hide();
            return;
        }

        var opener = _heldKey;
        flyout.ShowAt(button);
        Dispatcher.UIThread.Post(() => ListenInMenu(flyout, opener), DispatcherPriority.Loaded);
    }

    private void ListenInMenu(FlyoutBase flyout, Key? opener)
    {
        if (!flyout.IsOpen || _window?.FocusManager?.GetFocusedElement() is not Visual focused
            || focused.GetSelfAndVisualAncestors().OfType<InputElement>().FirstOrDefault(element => element is PopupRoot or OverlayPopupHost) is not { } menu)
        {
            return;
        }

        menu.AddHandler(KeyUpEvent, OnShortcutKeyUp, RoutingStrategies.Tunnel, handledEventsToo: true);
        menu.AddHandler(
            KeyDownEvent,
            (_, e) =>
            {
                if (e.Key != opener || e.KeyModifiers != KeyModifiers.None || e.Source is TextBox)
                {
                    return;
                }

                e.Handled = true;
                if (_heldKey != e.Key)
                {
                    _heldKey = e.Key;
                    flyout.Hide();
                }
            },
            RoutingStrategies.Tunnel);
    }

    /// <summary>Klavyeyle açılan kuyruğun ilk sıradaki şarkısı seçilir; kapanınca odak oynat düğmesine döner.</summary>
    private void ToggleFullScreenQueue(PlayerViewModel player)
    {
        player.ToggleFullScreenQueueCommand.Execute(null);
        Dispatcher.UIThread.Post(
            () =>
            {
                if (this.GetVisualDescendants().OfType<FullScreenPlayerView>().FirstOrDefault() is not { } view)
                {
                    return;
                }

                if (!player.IsFullScreenQueueOpen)
                {
                    view.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == "FullScreenPlayPause")?.Focus();
                }
                else if (view.GetVisualDescendants().OfType<ListBox>().FirstOrDefault(list => list.Name == "QueueList") is { } queue)
                {
                    RowFocus.Set(queue, Math.Min(1, queue.ItemCount - 1));
                }
            },
            DispatcherPriority.Loaded);
    }

    /// <summary>F6: menü, sayfa, sağ panel ve oynatıcı arasında gezer (Windows ve tarayıcılardaki gibi).</summary>
    private void FocusNextArea(int step)
    {
        Control[] areas = [NavigationList, VideoHost.IsVisible ? VideoHost : PageHost, SidePanel, PlayerBar];
        var focused = _window?.FocusManager?.GetFocusedElement() as Visual;
        var from = Array.FindIndex(areas, area => focused is not null && (area == focused || area.IsVisualAncestorOf(focused)));
        if (from < 0)
        {
            from = step > 0 ? 0 : areas.Length;
        }

        for (var tried = 1; tried <= areas.Length; tried++)
        {
            if (FocusArea(areas[(((from + (step * tried)) % areas.Length) + areas.Length) % areas.Length]))
            {
                return;
            }
        }
    }

    /// <summary>Alanda liste varsa seçili (yoksa ilk) satırına, yoksa ilk denetime odaklanır.</summary>
    private bool FocusArea(Control area)
    {
        if (!area.IsEffectivelyVisible)
        {
            return false;
        }

        if (area == PlayerBar)
        {
            return PlayerBar.GetVisualDescendants().OfType<Button>().First(button => button.Name == "PlayPause").Focus(NavigationMethod.Directional);
        }

        var list = area as ListBox ?? area.GetVisualDescendants().OfType<ListBox>()
            .FirstOrDefault(list => list is { ItemCount: > 0, IsEffectivelyVisible: true, IsEffectivelyEnabled: true } && !list.Classes.Contains("swatches"));
        if (list is not null)
        {
            var first = list.Items.ToList().FindIndex(item => item is not SongGroup);
            if (RowFocus.Set(list, list.SelectedIndex >= 0 ? list.SelectedIndex : first))
            {
                return true;
            }
        }

        return area.GetVisualDescendants().OfType<InputElement>()
            .Where(element => element is { Focusable: true, IsTabStop: true, IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
            .Any(element => element.Focus(NavigationMethod.Directional));
    }
}
