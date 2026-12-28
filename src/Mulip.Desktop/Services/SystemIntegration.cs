using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform;
using Avalonia.Threading;
using Mulip.Application.Playback;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Platform;

namespace Mulip.Desktop.Services;

/// <summary>
/// Oynatıcıyı işletim sistemine bağlar: medya tuşları ve medya kutusu, sistem tepsisi, uyku ve ikinci açılış.
/// Olaylar başka iş parçacıklarından gelebildiği için hepsi arayüz iş parçacığına aktarılır.
/// </summary>
public sealed class SystemIntegration(
    WorkspaceHost host,
    ISystemMediaControls media,
    IPowerEvents power,
    ISingleInstance instance,
    LocalizationService localization,
    ThemeService theme) : IDisposable
{
    private const int VolumeStep = 10;

    private Window? _window;
    private PlayerViewModel? _player;
    private TrayIcon? _tray;

    /// <summary>
    /// Renk, hesap açılırken değişir. O sırada uygulama bir saniyeden uzun meşgul kalırsa Windows yeni simgeyi alamaz ve görev
    /// çubuğunda eskisini bırakır (22.12.2026'da ölçüldü); bu yüzden simge, uygulama boşa çıkınca birkaç kez daha verilir.
    /// </summary>
    private readonly DispatcherTimer _icon = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
    private int _iconRepeats;

    /// <summary>Tepsi simgesinin menüsü; tepsi kapalıyken boştur.</summary>
    public NativeMenu? TrayMenu => _tray?.Menu;

    /// <summary>Tepsiye küçülünce görünen kısa bildirim; görünmüyorsa boştur.</summary>
    public TrayNoticeWindow? TrayNotice { get; private set; }

    public void Attach(Window window)
    {
        _window = window;
        if (window.TryGetPlatformHandle() is { HandleDescriptor: "HWND" } handle)
        {
            PlatformServices.ShowWindowIconInTaskbar(handle.Handle);
        }

        ShowIcon();
        theme.AccentChanged += (_, _) =>
        {
            ShowIcon();
            RepeatIcon();
        };
        _icon.Tick += (_, _) =>
        {
            _icon.IsEnabled = --_iconRepeats > 0;
            ShowIcon();
        };
        window.Opened += OnOpened;
        window.Closing += OnClosing;

        host.Changed += (_, _) => OnWorkspaceChanged();
        host.PreferencesChanged += (_, _) => RefreshTray();
        localization.LanguageChanged += (_, _) => RefreshTray();

        media.CommandReceived += (_, command) => Post(() => Handle(command));
        media.SeekRequested += (_, position) => Post(() => _player?.SeekCommand.Execute(position.TotalSeconds));
        power.Suspending += (_, _) => Post(() =>
        {
            _player?.Handle(MediaCommand.Pause);
            host.Shell?.Video.Pause();
        });
        instance.ActivationRequested += (_, _) => Post(ShowWindow);
    }

    private void ShowIcon()
    {
        _window!.Icon = AppIcon.Create(theme.Accent);
        _tray?.Icon = _window.Icon;
    }

    private void RepeatIcon()
    {
        _iconRepeats = 3;
        _icon.Stop();
        _icon.Start();
    }

    public void Dispose()
    {
        _icon.Stop();
        media.Show(null);
        RemoveTray();
    }

    /// <summary>Video açıkken medya tuşları onu yönetir.</summary>
    private void Handle(MediaCommand command)
    {
        if (host.Shell?.Video is { IsOpen: true } video)
        {
            video.Handle(command);
        }
        else
        {
            _player?.Handle(command);
        }
    }

    private static void Post(Action action) => Dispatcher.UIThread.Post(action);

    private void OnOpened(object? sender, EventArgs e)
    {
        _window!.Opened -= OnOpened;
        RepeatIcon();
        if (_window.TryGetPlatformHandle() is { } handle)
        {
            media.Attach(handle.Handle);
        }
    }

    /// <summary>X düğmesi, kullanıcı seçtiyse tepsiye küçültür. Bilgisayar kapanırken pencere her zaman kapanır.</summary>
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        var isByUser = !e.IsProgrammatic || _window is ShellWindow { IsClosingByUser: true };
        if (_tray is not null && e.CloseReason == WindowCloseReason.WindowClosing && isByUser)
        {
            e.Cancel = true;
            if (host.Shell?.Video is { PictureInPicture: null } video)
            {
                // Görünmeyen video arkada oynamaz; küçük pencere açık kalır.
                video.Pause();
            }

            _window!.Hide();
            if (host.ShowsInfoNotices)
            {
                ShowTrayNotice();
            }
        }
    }

    private void ShowTrayNotice()
    {
        TrayNotice?.Close();
        var notice = new TrayNoticeWindow { FontFamily = _window!.FontFamily };
        TrayNotice = notice;
        notice.PointerPressed += (_, _) => ShowWindow();
        notice.Closed += (_, _) =>
        {
            if (TrayNotice == notice)
            {
                TrayNotice = null;
            }
        };
        notice.Show();
    }

    private void ShowWindow()
    {
        TrayNotice?.Close();
        if (_window is not { } window)
        {
            return;
        }

        window.Show();
        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }

    private void OnWorkspaceChanged()
    {
        _player?.PropertyChanged -= OnPlayerChanged;
        _player = host.Shell?.Player;
        _player?.PropertyChanged += OnPlayerChanged;
        RefreshMedia();
        RefreshTray();
    }

    private void OnPlayerChanged(object? sender, PropertyChangedEventArgs e)
    {
        RefreshMedia();
        if (string.IsNullOrEmpty(e.PropertyName))
        {
            RefreshTrayTexts();
        }
    }

    private void RefreshMedia() => media.Show(_player is { Song: { } song } player
        ? new MediaDisplay(
            song.Title, song.AllArtists, song.Artwork?.PublicPath, player.IsPlaying, player.NextCommand.CanExecute(null),
            TimeSpan.FromSeconds(player.PositionSeconds), TimeSpan.FromSeconds(player.DurationSeconds))
        : null);

    private void RefreshTray()
    {
        if (!host.ClosesToTray)
        {
            if (_tray is not null)
            {
                // Tepsi simgesi kalkarken gizli pencere ulaşılamaz kalmasın.
                RemoveTray();
                ShowWindow();
            }

            return;
        }

        if (_tray is null)
        {
            // Menü baştan verilir ve bir daha değiştirilmez, yalnız içi yenilenir: Avalonia'nın macOS kodu simgenin menüsü başka bir
            // menüyle değişince hata fırlatıyor ve uygulama demo açılırken çöküyordu (24.12.2026).
            _tray = new TrayIcon { Icon = _window!.Icon, ToolTipText = "Mulip", IsVisible = true, Menu = [] };
            _tray.Clicked += (_, _) => ShowWindow();

            // Simge uygulamanın listesine eklenmezse Avalonia onu işletim sistemine hiç göndermez.
            TrayIcon.SetIcons(Avalonia.Application.Current!, [_tray]);
        }

        var items = _tray.Menu!.Items;
        items.Clear();
        foreach (var item in new NativeMenuItemBase[]
        {
            Item("Tray_Open", ShowWindow),
            new NativeMenuItemSeparator(),
            Item("Player_Play", () => _player?.TogglePlayCommand.Execute(null)),
            Item("Player_Previous", () => _player?.PreviousCommand.Execute(null)),
            Item("Player_Next", () => _player?.NextCommand.Execute(null)),
            new NativeMenuItemSeparator(),
            Item("Tray_VolumeUp", () => _player?.ChangeVolume(VolumeStep)),
            Item("Tray_VolumeDown", () => _player?.ChangeVolume(-VolumeStep)),
            Item("Player_Mute", () => _player?.ToggleMuteCommand.Execute(null)),
            new NativeMenuItemSeparator(),
            CloseToTrayItem(),
            Item("Tray_Exit", Exit),
        })
        {
            items.Add(item);
        }

        RefreshTrayTexts();
    }

    private void RefreshTrayTexts()
    {
        if (_tray?.Menu is not { } menu || _player is not { } player)
        {
            return;
        }

        var items = menu.Items.OfType<NativeMenuItem>().Where(item => item is not NativeMenuItemSeparator).ToList();
        (items[1].Header, items[1].IsEnabled) = (player.PlayText, player.HasSong);
        items[2].IsEnabled = player.HasSong;
        items[3].IsEnabled = player.NextCommand.CanExecute(null);
        items[6].Header = player.MuteText;
        _tray.ToolTipText = player.Song is { } song ? $"Mulip · {song.Title}" : "Mulip";
    }

    private NativeMenuItem Item(string key, Action action)
    {
        var item = new NativeMenuItem(localization[key]);
        item.Click += (_, _) => action();
        return item;
    }

    /// <summary>
    /// "X ile tepsiye küçült": işareti kaldırınca Ayarlar'daki seçenek kapanır, simge kalkar ve pencere açılır (23.12.2026, 10. madde).
    /// </summary>
    private NativeMenuItem CloseToTrayItem()
    {
        var item = Item("Tray_CloseToTray", () => host.Shell?.Settings.ClosesToTray = false);
        (item.ToggleType, item.IsChecked) = (MenuItemToggleType.CheckBox, true);
        return item;
    }

    private void RemoveTray()
    {
        TrayNotice?.Close();
        if (_tray is not { } tray)
        {
            return;
        }

        _tray = null;
        if (Avalonia.Application.Current is { } application)
        {
            TrayIcon.GetIcons(application)?.Remove(tray);
        }

        tray.Dispose();
    }

    private static void Exit() =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
}
