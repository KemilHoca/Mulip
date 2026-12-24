using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Klavye kısayolları (karar: 24.12.2026): tam ekran, sayfalar, listeler ve sıralama.</summary>
public sealed class KeyboardUiTests
{
    private const RawInputModifiers None = RawInputModifiers.None;
    private const RawInputModifiers Alt = RawInputModifiers.Alt;
    private const RawInputModifiers Shift = RawInputModifiers.Shift;

    private static RawInputModifiers Command => OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;

    private static RawInputModifiers Song => OperatingSystem.IsMacOS() ? RawInputModifiers.Alt : RawInputModifiers.Control;

    [AvaloniaFact]
    public async Task Full_screen_keys_control_the_song()
    {
        using var shell = await OpenPlayingAsync();
        var player = shell.Player;
        Press(shell, PhysicalKey.F11);
        Assert.True(player.IsFullScreen);

        Press(shell, PhysicalKey.ArrowRight);
        Press(shell, PhysicalKey.ArrowRight);
        Assert.Equal(10, shell.Engine.Snapshot.Position.TotalSeconds);
        Press(shell, PhysicalKey.ArrowLeft);
        Assert.Equal(5, shell.Engine.Snapshot.Position.TotalSeconds);
        Press(shell, PhysicalKey.ArrowLeft);
        Press(shell, PhysicalKey.ArrowLeft);
        Assert.Equal(0, shell.Engine.Snapshot.Position.TotalSeconds);

        Press(shell, PhysicalKey.Digit9, Alt);
        Assert.Equal(100, player.Volume);
        Press(shell, PhysicalKey.Digit4, Alt);
        Assert.Equal(44, player.Volume);
        Press(shell, PhysicalKey.ArrowUp);
        Assert.Equal(49, player.Volume);
        Press(shell, PhysicalKey.ArrowDown);
        Press(shell, PhysicalKey.ArrowDown);
        Assert.Equal(39, player.Volume);
        Press(shell, PhysicalKey.M);
        Assert.True(player.IsMuted);
        Press(shell, PhysicalKey.M);
        Assert.Equal(39, player.Volume);
        Press(shell, PhysicalKey.Digit0, Alt);
        Assert.Equal(0, player.Volume);

        var first = player.Song!.Id;
        Press(shell, PhysicalKey.N);
        Assert.NotEqual(first, player.Song.Id);
        Press(shell, PhysicalKey.P);
        Assert.Equal(first, player.Song.Id);

        var wasFavorite = player.Song.IsFavorite;
        Press(shell, PhysicalKey.F);
        await shell.WaitAsync(() => player.Song.IsFavorite != wasFavorite);

        // Basılı tutulan tuş aç/kapa düğmesini durmadan çevirmez.
        shell.Window.KeyPressQwerty(PhysicalKey.S, None);
        shell.Window.KeyPressQwerty(PhysicalKey.S, None);
        shell.Window.KeyReleaseQwerty(PhysicalKey.S, None);
        Assert.True(player.IsShuffled);
        Assert.False(player.IsSmart);
        Press(shell, PhysicalKey.R);
        Assert.True(player.IsRepeating);
        Press(shell, PhysicalKey.L);
        Assert.True(player.IsFullScreenLyricsOpen);
        Press(shell, PhysicalKey.L);
        Assert.False(player.IsFullScreenLyricsOpen);

        // Menüler açan harfle kapanır.
        var canvas = shell.Find<Button>("CanvasMenu").Flyout!;
        Press(shell, PhysicalKey.C);
        Assert.True(canvas.IsOpen);
        Press(shell, PhysicalKey.C);
        Assert.False(canvas.IsOpen);
        var sleep = shell.Find<SleepTimerButton>("FullScreenSleep").GetVisualDescendants().OfType<Button>().First().Flyout!;
        Press(shell, PhysicalKey.Z);
        Assert.True(sleep.IsOpen);
        Press(shell, PhysicalKey.Z);
        Assert.False(sleep.IsOpen);

        // Tam ekranda sayfa değişmez.
        var page = shell.ViewModel.SelectedNavigationItem;
        Press(shell, PhysicalKey.ArrowDown, Alt);
        Assert.Same(page, shell.ViewModel.SelectedNavigationItem);
        Press(shell, PhysicalKey.F11);
        Assert.False(player.IsFullScreen);
    }

    [AvaloniaFact]
    public async Task Queue_opened_with_q_is_browsed_and_arranged_in_full_screen()
    {
        using var shell = await OpenPlayingAsync();
        Press(shell, PhysicalKey.F11);
        Press(shell, PhysicalKey.Q);
        await shell.WaitAsync(() => Focused(shell) is ListBoxItem { DataContext: QueueRow });
        var volume = shell.Player.Volume;
        var (second, third) = (shell.Player.Queue[1].Id, shell.Player.Queue[2].Id);
        Assert.Equal(second, FocusedRow(shell));
        Press(shell, PhysicalKey.ArrowDown);
        Assert.Equal(third, FocusedRow(shell));
        Assert.Equal(volume, shell.Player.Volume);

        Press(shell, PhysicalKey.ArrowUp, Command | Shift);
        Assert.Equal([third, second], shell.Player.Queue.Skip(1).Take(2).Select(row => row.Id));
        Assert.Equal(third, FocusedRow(shell));

        Press(shell, PhysicalKey.ArrowRight);
        Assert.Equal(5, shell.Engine.Snapshot.Position.TotalSeconds);
        Press(shell, PhysicalKey.Q);
        Assert.False(shell.Player.IsFullScreenQueueOpen);
        shell.Settle();
        Press(shell, PhysicalKey.ArrowDown);
        Assert.Equal(volume - 5, shell.Player.Volume);
    }

    /// <summary>Hata: 24.12.2026. Satır taşınınca odak kayboluyor, ikinci basış bir şey yapmıyordu.</summary>
    [AvaloniaFact]
    public async Task Queue_row_moves_on_every_press_and_keeps_the_focus()
    {
        using var shell = await OpenPlayingAsync();
        shell.OpenQueue();
        var list = shell.Find<ListBox>("QueueList");
        Assert.True(RowFocus.Set(list, 1));
        var moved = shell.Player.Queue[1].Id;
        for (var place = 2; place < 4; place++)
        {
            Press(shell, PhysicalKey.ArrowDown, Command | Shift);
            Assert.Equal(moved, shell.Player.Queue[place].Id);
            Assert.Equal(moved, FocusedRow(shell));
        }

        for (var press = 0; press < 5; press++)
        {
            Press(shell, PhysicalKey.ArrowUp, Command | Shift);
        }

        // Çalan şarkının önüne geçmez.
        Assert.Equal(moved, shell.Player.Queue[1].Id);
        Press(shell, PhysicalKey.Delete);
        Assert.DoesNotContain(shell.Player.Queue, row => row.Id == moved);
        Assert.Equal(shell.Player.Queue[1].Id, FocusedRow(shell));
    }

    [AvaloniaFact]
    public async Task Pages_panels_and_playback_have_keys()
    {
        using var shell = await OpenPlayingAsync();
        var model = shell.ViewModel;
        Press(shell, PhysicalKey.ArrowDown, Alt);
        Assert.Same(shell.Page(AppPage.Artists), model.SelectedNavigationItem);
        Press(shell, PhysicalKey.ArrowUp, Alt);
        Press(shell, PhysicalKey.ArrowUp, Alt);
        Assert.Same(shell.Page(AppPage.Search), model.SelectedNavigationItem);
        shell.Settle();

        // Arama kutusunda oklar ve rakamlar yazıya aittir, sayfa kısayolları çalışır.
        shell.Find<TextBox>("SearchBox").Focus();
        var song = shell.Player.Song!.Id;
        var volume = shell.Player.Volume;
        Press(shell, PhysicalKey.ArrowRight, Song);
        Press(shell, PhysicalKey.ArrowUp, Command);
        Press(shell, PhysicalKey.Digit2, Alt);
        Assert.Equal((song, volume), (shell.Player.Song.Id, shell.Player.Volume));
        Press(shell, PhysicalKey.Digit3, Command);
        Assert.Same(shell.Page(AppPage.Library), model.SelectedNavigationItem);
        shell.Settle();

        Press(shell, PhysicalKey.F6);
        Assert.True(shell.Find<ListBox>("SongList").IsKeyboardFocusWithin || shell.Find<ListBox>("NavigationList").IsKeyboardFocusWithin);
        while (!shell.Find<ListBox>("SongList").IsKeyboardFocusWithin)
        {
            Press(shell, PhysicalKey.F6);
        }

        Press(shell, PhysicalKey.F6);
        Assert.True(shell.Find<Grid>("SidePanel").IsKeyboardFocusWithin);
        Press(shell, PhysicalKey.F6);
        Assert.True(shell.Find<Button>("PlayPause").IsFocused);
        Press(shell, PhysicalKey.F6);
        Assert.True(shell.Find<ListBox>("NavigationList").IsKeyboardFocusWithin);
        Press(shell, PhysicalKey.F6, Shift);
        Assert.True(shell.Find<Button>("PlayPause").IsFocused);

        Press(shell, PhysicalKey.ArrowRight, Song);
        Assert.NotEqual(song, shell.Player.Song.Id);
        Press(shell, PhysicalKey.ArrowRight, Shift);
        Assert.Equal(5, shell.Engine.Snapshot.Position.TotalSeconds);
        Press(shell, PhysicalKey.ArrowUp, Command);
        Assert.Equal(volume + 5, shell.Player.Volume);
        Press(shell, PhysicalKey.S, Command);
        Assert.True(shell.Player.IsShuffled);

        var tab = model.SelectedTab;
        Press(shell, PhysicalKey.Tab, RawInputModifiers.Control);
        Assert.NotSame(tab, model.SelectedTab);
        Press(shell, PhysicalKey.Tab, RawInputModifiers.Control | Shift);
        Assert.Same(tab, model.SelectedTab);
        Press(shell, PhysicalKey.P, Command);
        Assert.False(model.IsSidePanelOpen);
        var isExpanded = model.IsNavigationExpanded;
        Press(shell, PhysicalKey.B, Command);
        Assert.NotEqual(isExpanded, model.IsNavigationExpanded);
        Press(shell, PhysicalKey.Comma, Command);
        Assert.Same(shell.Page(AppPage.Settings), model.SelectedNavigationItem);
    }

    [AvaloniaFact]
    public async Task List_keys_queue_edit_and_open_the_menu()
    {
        using var shell = await OpenPlayingAsync();
        var list = shell.Find<ListBox>("SongList");
        var place = list.Items.ToList().FindLastIndex(item => item is SongRow { CanPlay: true });
        Assert.True(RowFocus.Set(list, place));
        var chosen = shell.Library.SelectedSong!.Title;
        Press(shell, PhysicalKey.Enter, Shift);
        Assert.Equal(chosen, shell.Player.Queue[1].Title);
        var count = shell.Player.Queue.Count;
        Press(shell, PhysicalKey.Enter, Command);
        Assert.Equal((count + 1, chosen), (shell.Player.Queue.Count, shell.Player.Queue[^1].Title));

        Press(shell, PhysicalKey.F10, Shift);
        Assert.True(list.ContextMenu!.IsOpen);
        list.ContextMenu.Close();
        shell.Settle();

        Assert.True(RowFocus.Set(list, place));
        Press(shell, PhysicalKey.F2);
        await shell.WaitAsync(() => shell.Dialogs.IsOpen);

        // Düzenleme kutusu açıkken kısayollar şarkıya ve sayfalara ulaşmaz.
        var (song, page) = (shell.Player.Song!.Id, shell.ViewModel.SelectedNavigationItem);
        Press(shell, PhysicalKey.ArrowRight, Song);
        Press(shell, PhysicalKey.ArrowDown, Alt);
        Press(shell, PhysicalKey.F11);
        Assert.Equal(song, shell.Player.Song.Id);
        Assert.Same(page, shell.ViewModel.SelectedNavigationItem);
        Assert.False(shell.Player.IsFullScreen);

        // Kaydedince liste yenilenir; klavye aynı satırdan sürer.
        shell.Find<TextBox>("TitleBox").Text = chosen + " 2";
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        await shell.WaitAsync(() => (Focused(shell) as ListBoxItem)?.DataContext is SongRow row && row.Title == chosen + " 2");
        Press(shell, PhysicalKey.ArrowUp);
        Assert.NotEqual(chosen + " 2", shell.Library.SelectedSong!.Title);
        Assert.True(list.IsKeyboardFocusWithin);
    }

    private static async Task<ShellFixture> OpenPlayingAsync()
    {
        var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.Settle();
        shell.Engine.TrackLength = TimeSpan.FromSeconds(100);
        var ids = shell.Library.Songs.Where(song => song.CanPlay).Select(song => song.Id).ToList();
        shell.Library.List.Actions.Play([.. ids], ids[0]);
        shell.Player.Volume = 80;
        shell.Settle();
        Assert.True(shell.Player.Queue.Count >= 4, $"Kuyruk: {shell.Player.Queue.Count}");
        return shell;
    }

    private static void Press(ShellFixture shell, PhysicalKey key, RawInputModifiers modifiers = None)
    {
        shell.Window.KeyPressQwerty(key, modifiers);
        shell.Window.KeyReleaseQwerty(key, modifiers);
        shell.Settle();
    }

    private static IInputElement? Focused(ShellFixture shell) => shell.Window.FocusManager?.GetFocusedElement();

    private static Guid? FocusedRow(ShellFixture shell) => ((Focused(shell) as ListBoxItem)?.DataContext as QueueRow)?.Id;
}
