using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Application.Playback;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>Oynatıcıyı kullanıcı gibi gerçek düğmelerle kullanır; motor ses çıkarmayan taklittir.</summary>
public sealed class PlayerUiTests
{
    [AvaloniaFact]
    public async Task Double_click_plays_and_bar_panel_and_row_show_the_song()
    {
        using var shell = await ShellFixture.OpenAsync();
        Assert.Contains("Çalmak için bir şarkının kapağına basın", shell.VisibleTexts());
        Assert.False(shell.Find<Button>("PlayPause").IsEffectivelyEnabled);
        shell.Capture("oynatici-bos");

        DoubleClickRow(shell, 2);
        Advance(shell, 5);

        Assert.True(shell.Player.IsPlaying);
        Assert.Equal("İlk Işık", shell.Find<TextBlock>("PlayerTitle").Text);
        Assert.Contains("0:05", shell.VisibleTexts());
        Assert.Equal(["İlk Işık", "Şehrin Şarkısı"], shell.Player.Queue.Select(row => row.Title));
        await shell.WaitAsync(() => Artworks(shell).Count(view => view.HasImage) >= 6);
        shell.Capture("oynatici-calan");

        shell.OpenQueue();
        shell.Capture("oynatici-kuyruk");
        Assert.Contains("2 şarkı", shell.VisibleTexts());

        // Sayfa değişimi çalmayı kesmez.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        Advance(shell, 1);
        Assert.True(shell.Player.IsPlaying);
        shell.Capture("oynatici-ayarlar");
    }

    [AvaloniaFact]
    public async Task Buttons_control_playback()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectRow(shell, 0);
        shell.Click("PlaySong");
        Assert.True(shell.Player.IsPlaying);

        shell.Click("PlayPause");
        Assert.True(shell.Engine.IsPaused);
        shell.Click("PlayPause");
        Assert.False(shell.Engine.IsPaused);

        shell.Click("Next");
        shell.Click("Next");
        Assert.Equal("İlk Işık", shell.Player.Song!.Title);
        shell.Click("Previous");
        Assert.Equal("Sessiz Harita", shell.Player.Song.Artist);

        shell.Click("Shuffle");
        Assert.True(shell.Player.IsShuffled);
        shell.Click("Repeat");
        shell.Click("Repeat");
        Assert.True(shell.Player.IsRepeatingOne);
        shell.Click("Mute");
        Assert.True(shell.Engine.IsMuted);
        shell.Capture("oynatici-dugmeler");
    }

    [AvaloniaFact]
    public async Task Seek_bar_moves_only_when_released_and_volume_follows_the_slider()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Engine.TrackLength = TimeSpan.FromSeconds(100);
        DoubleClickRow(shell, 0);
        Advance(shell, 10);

        var bar = shell.Find<SeekSlider>("SeekBar");
        var thumb = bar.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single();
        var from = thumb.TranslatePoint(new(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), shell.Window)!.Value;
        var to = bar.TranslatePoint(new(bar.Bounds.Width / 2, bar.Bounds.Height / 2), shell.Window)!.Value;
        shell.Window.MouseDown(from, MouseButton.Left);
        shell.Window.MouseMove(to);
        Advance(shell, 1);
        Assert.Equal(11, shell.Engine.Snapshot.Position.TotalSeconds);
        Assert.InRange(bar.Value, 45, 55);

        shell.Window.MouseUp(to, MouseButton.Left);
        Assert.InRange(shell.Engine.Snapshot.Position.TotalSeconds, 45, 55);

        // Daha kısa bir şarkıya geçmek, konum çubuğunu "kullanıcı sardı" gibi yorumlatmaz.
        shell.Engine.TrackLength = TimeSpan.FromSeconds(20);
        shell.Click("Next");
        Advance(shell, 1);
        Assert.Equal(1, shell.Engine.Snapshot.Position.TotalSeconds);
        bar.Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.Equal(6, shell.Engine.Snapshot.Position.TotalSeconds);

        shell.Find<Slider>("Volume").Value = 30;
        Assert.Equal(30, shell.Engine.Volume);
    }

    [AvaloniaFact]
    public async Task Song_without_a_file_is_explained()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectRow(shell, 5);
        Assert.False(shell.Find<Button>("PlaySong").IsEffectivelyEnabled);

        DoubleClickRow(shell, 5);

        Assert.False(shell.Player.IsPlaying);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Bu kaydın müzik dosyası yok.", StringComparison.Ordinal));
        shell.Capture("oynatici-dosyasiz");
    }

    [AvaloniaFact]
    public async Task Keyboard_plays_pauses_and_types_spaces_in_the_search_box()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectRow(shell, 1);
        shell.Find<ListBox>("SongList").ContainerFromIndex(1)!.Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        Assert.True(shell.Player.IsPlaying);

        shell.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.False(shell.Player.IsPlaying);

        shell.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);

        shell.Find<TextBox>("SearchBox").Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        shell.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.False(shell.Player.IsPlaying);

        // Odak bir düğmedeyken de oynatır; düğmeye basmaz (özellik turu 2, 10. madde).
        var fullScreen = shell.Find<Button>("EnterFullScreen");
        Assert.True(fullScreen.Focus());
        shell.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        shell.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.True(shell.Player.IsPlaying);
        Assert.False(shell.Player.IsFullScreen);

        // Açık bir kutunun düğmesi de Boşluk ile çalışmaz.
        _ = shell.ViewModel.Statistics.OpenYearCommand.ExecuteAsync(null);
        shell.Settle();
        Assert.True(shell.Dialogs.IsOpen);
        var cancel = shell.Window.GetVisualDescendants().OfType<Button>().First(button => button.IsCancel && button.IsEffectivelyVisible);
        Assert.True(cancel.Focus());
        shell.Window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
        shell.Window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
        Assert.False(shell.Player.IsPlaying);
        Assert.True(shell.Dialogs.IsOpen);
    }

    [AvaloniaFact]
    public async Task Queue_is_reordered_by_dragging_and_edited_with_buttons()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 0);
        shell.OpenQueue();
        var list = shell.Find<ListBox>("QueueList");
        Point Handle(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new(12, 20), shell.Window)!.Value;

        // Çalan şarkı en başta sabittir; sıradakiler taşınır.
        var playing = shell.Player.Queue[0].Id;
        shell.Window.MouseDown(Handle(0), MouseButton.Left);
        shell.Window.MouseMove(Handle(2));
        shell.Window.MouseUp(Handle(2), MouseButton.Left);
        Assert.Equal(playing, shell.Player.Queue[0].Id);

        var moved = shell.Player.Queue[1].Id;
        shell.Window.MouseDown(Handle(1), MouseButton.Left);
        shell.Window.MouseMove(Handle(2));
        shell.VisibleTexts();
        var places = Enumerable.Range(0, 4).Select(index => list.ContainerFromIndex(index)!.Bounds.Top).ToList();
        shell.Window.MouseMove(Handle(3));
        shell.VisibleTexts();

        // Arka plandaki albüm ses ölçümü sürükleme sırasında kaydedilse de satırlar yerinde kalır.
        Assert.True((await shell.Service.SetAlbumGainAsync(shell.Service.Current.Albums[0].Id, new(-1.5, 0.5))).Succeeded);
        shell.VisibleTexts();

        // Sürüklerken sıra değişmez; aradaki satırlar yumuşakça bir sıra yukarı kayar, sürüklenen yarı saydam hedefte görünür.
        Assert.Equal(moved, shell.Player.Queue[1].Id);
        await InteractionUiTests.SettleAsync(shell, list, (1, places[3]), (2, places[1]), (3, places[2]));
        Assert.Equal(places[3], InteractionUiTests.DrawnTop(list, 1), 1);
        Assert.Equal(places[1], InteractionUiTests.DrawnTop(list, 2), 1);
        Assert.Equal(places[2], InteractionUiTests.DrawnTop(list, 3), 1);
        Assert.Contains(RowShift.DraggedClass, list.ContainerFromIndex(1)!.Classes);
        shell.Capture("kuyruk-surukleme");

        shell.Window.MouseUp(Handle(3), MouseButton.Left);
        Assert.Equal(moved, shell.Player.Queue[3].Id);
        Assert.All(Enumerable.Range(0, 4), index => Assert.Null(list.ContainerFromIndex(index)!.RenderTransform));
        Assert.Equal(1, shell.Engine.PlayCount);

        // Başa bırakılan satır çalan şarkının hemen arkasına geçer.
        shell.Window.MouseDown(Handle(3), MouseButton.Left);
        shell.Window.MouseMove(Handle(0));
        shell.Window.MouseUp(Handle(0), MouseButton.Left);
        Assert.Equal([playing, moved], shell.Player.Queue.Take(2).Select(item => item.Id));

        var row = list.ContainerFromIndex(1)!;
        shell.Click(row.GetVisualDescendants().OfType<Button>().Single());
        Assert.Equal(3, shell.Player.Queue.Count);
        shell.Click("ClearQueue");
        Assert.Equal(playing, Assert.Single(shell.Player.Queue).Id);
        Assert.True(shell.Player.IsPlaying);
    }

    [AvaloniaFact]
    public async Task Context_menu_adds_to_the_queue()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 0);
        var row = shell.Find<ListBox>("SongList").ContainerFromIndex(3)!;
        var point = row.TranslatePoint(new(200, 15), shell.Window)!.Value;
        shell.Window.MouseDown(point, MouseButton.Right);
        shell.Window.MouseUp(point, MouseButton.Right);
        Dispatcher.UIThread.RunJobs();

        var menu = shell.Find<ListBox>("SongList").ContextMenu!;
        Assert.True(menu.IsOpen);
        shell.Capture("oynatici-sag-tik");
        Assert.Equal("Şehrin Şarkısı", shell.Library.SelectedSong!.Title);
        shell.Library.List.PlayNextCommand.Execute(null);

        Assert.Equal("Şehrin Şarkısı", shell.Player.Queue[1].Title);
        Assert.Contains("“Şehrin Şarkısı” sıradaki şarkı oldu.", shell.VisibleTexts());
        menu.Close();
        shell.Capture("oynatici-mesaj");
    }

    [AvaloniaTheory]
    [InlineData(ThemeMode.Dark, "koyu")]
    [InlineData(ThemeMode.Light, "acik")]
    public async Task Full_screen_opens_shows_the_queue_and_closes_with_escape(ThemeMode theme, string name)
    {
        using var shell = await ShellFixture.OpenAsync(stored: new(
            AppPreferences.Default with { Theme = theme, ReduceMotion = true }, Mulip.Application.Preferences.PreferencesLoadStatus.Loaded));
        // Üçüncü şarkının Canvas'ı kapağın yerini alır; burada kapak denenir.
        DoubleClickRow(shell, theme == ThemeMode.Dark ? 0 : 3);
        shell.Click("EnterFullScreen");
        Advance(shell, 9);

        Assert.Equal(WindowState.FullScreen, shell.Window.WindowState);
        Assert.True(shell.Find<Button>("FullScreenPlayPause").IsFocused);
        Assert.False(shell.Find<Button>("PlayPause").IsEffectivelyEnabled);
        await shell.WaitAsync(() => Artworks(shell).Any(view => view is { DecodeWidth: 1000, HasImage: true }));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        shell.Capture($"tam-ekran-{name}");
        shell.Click("FullScreenQueue");
        shell.Capture($"tam-ekran-kuyruk-{name}");

        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(WindowState.Normal, shell.Window.WindowState);
        Assert.True(shell.Player.IsPlaying);
        Assert.True(shell.Find<Button>("EnterFullScreen").IsFocused);
    }

    /// <summary>"Tam ekran oynatıcıya izin ver" kapalıyken oynatıcı pencerenin içinde açılır (28.12.2026).</summary>
    [AvaloniaTheory]
    [InlineData(WindowState.Normal)]
    [InlineData(WindowState.Maximized)]
    public async Task Full_screen_player_can_stay_inside_the_window(WindowState state)
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.WindowState = state;
        shell.ViewModel.Settings.UsesWholeScreen = false;
        DoubleClickRow(shell, 0);
        shell.Click("EnterFullScreen");
        shell.Settle();

        var view = shell.Window.GetVisualDescendants().OfType<FullScreenPlayerView>().Single();
        Assert.Equal(state, shell.Window.WindowState);
        Assert.Equal(shell.Window.ClientSize, view.Bounds.Size);
        Assert.True(shell.Find<Button>("FullScreenPlayPause").IsFocused);
        Assert.False(shell.Find<Button>("PlayPause").IsEffectivelyEnabled);

        shell.Capture($"pencerede-oynatici-{state}");

        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.False(shell.Player.IsFullScreen);
        Assert.Equal(state, shell.Window.WindowState);
        Assert.True(shell.Find<Button>("EnterFullScreen").IsFocused);

        // Ayar yeniden açılınca bütün ekranı kaplar; alttaki düğme ikisinde de çıkarır.
        shell.ViewModel.Settings.UsesWholeScreen = true;
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.Settle();
        Assert.Equal(WindowState.FullScreen, shell.Window.WindowState);
        shell.Click("LeaveFullScreen");
        Assert.False(shell.Player.IsFullScreen);
        Assert.Equal(state, shell.Window.WindowState);
    }

    /// <summary>1.1.1, 17. madde: tam ekranda duran farenin imleci gizlenir, oynayınca geri gelir.</summary>
    [AvaloniaFact]
    public async Task Pointer_hides_in_full_screen_until_it_moves()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 0);
        shell.Click("EnterFullScreen");
        shell.Settle();
        var view = shell.Window.GetVisualDescendants().OfType<FullScreenPlayerView>().Single();
        shell.Window.MouseMove(new Point(300, 300));
        Assert.Null(view.Cursor);
        await shell.WaitAsync(() => view.Cursor is not null);
        Assert.Equal("None", view.Cursor!.ToString());

        // Yeri değişmeyen fare imleci geri getirmez.
        shell.Window.MouseMove(new Point(300, 300));
        Assert.NotNull(view.Cursor);
        shell.Window.MouseMove(new Point(320, 300));
        shell.Settle();
        Assert.Null(view.Cursor);

        // Açılan panelin içinde imleç hiç gizlenmez (28.12.2026: Canvas panelinde kayboluyordu).
        var menu = shell.Find<Button>("CanvasMenu");
        menu.Flyout!.ShowAt(menu);
        shell.Settle();
        await shell.WaitAsync(() => view.Cursor is not null);
        var panel = (Control)((Flyout)menu.Flyout).Content!;
        Assert.Equal("Arrow", panel.Cursor!.ToString());
        menu.Flyout.Hide();

        // Ayarlar'dan kapatılınca imleç durunca da görünür.
        shell.ViewModel.Settings.HidesPointer = false;
        shell.Window.MouseMove(new Point(340, 300));
        await Task.Delay(TimeSpan.FromSeconds(3.5), TestContext.Current.CancellationToken);
        shell.Settle();
        Assert.Null(view.Cursor);
    }

    [AvaloniaFact]
    public async Task Leaving_the_workspace_stops_music_and_the_next_visit_restores_it_paused()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 1);
        Advance(shell, 7);
        shell.Click("EnterFullScreen");

        await shell.Host.CloseAsync();
        await shell.WaitAsync(() => shell.Main.Screen is WelcomeViewModel);
        Assert.Null(shell.Engine.Current);
        Assert.Equal(WindowState.Normal, shell.Window.WindowState);

        await shell.OpenDemoAsync();
        Assert.Equal("Sessiz Harita", shell.Player.Song!.Artist);
        Assert.Equal("0:07", shell.Player.PositionText);
        Assert.False(shell.Player.IsPlaying);
        Assert.Null(shell.Engine.Current);
    }

    [AvaloniaFact]
    public async Task Media_keys_and_the_system_media_box_control_the_player()
    {
        using var shell = await ShellFixture.OpenAsync();
        Assert.Null(shell.System.Shown);
        DoubleClickRow(shell, 0);
        Advance(shell, 5);
        Assert.Equal(("Gece Yolu", "Mavi Fener Topluluğu", true, true), (
            shell.System.Shown!.Title, shell.System.Shown.Artist, shell.System.Shown.IsPlaying, shell.System.Shown.HasNext));
        Assert.Equal(5, shell.System.Shown.Position.TotalSeconds);

        shell.System.Press(MediaCommand.Pause);
        Assert.False(shell.Player.IsPlaying);
        shell.System.Press(MediaCommand.Play);
        Assert.True(shell.Player.IsPlaying);
        shell.System.Press(MediaCommand.Next);
        Assert.Equal("Sessiz Harita, Mavi Fener Topluluğu", shell.System.Shown.Artist);
        shell.System.SeekTo(TimeSpan.FromSeconds(60));
        Assert.Equal("1:00", shell.Player.PositionText);

        shell.System.Suspend();
        Assert.False(shell.Player.IsPlaying);

        // Alan kapanınca şarkı adı medya kutusunda kalmaz ve tuşlar bir şey yapmaz.
        await shell.Host.CloseAsync();
        Assert.Null(shell.System.Shown);
        shell.System.Press(MediaCommand.Play);
        Assert.Null(shell.Engine.Current);
    }

    [AvaloniaFact]
    public async Task Tray_menu_is_on_by_default_and_works()
    {
        using var shell = await ShellFixture.OpenAsync();
        Assert.True(shell.ViewModel.Settings.ClosesToTray);
        DoubleClickRow(shell, 0);

        // Listede olmayan simge işletim sistemine hiç gönderilmez.
        Assert.Single(TrayIcon.GetIcons(Avalonia.Application.Current!)!);
        var items = shell.Integration.TrayMenu!.Items.OfType<NativeMenuItem>().ToList();
        NativeMenuItem Item(string header) => items.Single(item => item.Header == header);
        void Click(string header) => ((INativeMenuItemExporterEventsImplBridge)Item(header)).RaiseClicked();
        Click("Duraklat");
        Assert.False(shell.Player.IsPlaying);
        Click("Oynat");
        Click("Sonraki şarkı");
        Assert.Equal("Sessiz Harita", shell.Player.Song!.Artist);
        Click("Sesi azalt");
        Assert.Equal(70, shell.Engine.Volume);
        Click("Sesi kapat");
        Assert.True(shell.Engine.IsMuted);

        // Uygulamanın kendi X düğmesi pencereyi kapatmaz, tepsiye küçültür.
        if (ShellWindow.DrawsOwnButtons)
        {
            shell.Click("WindowClose");
            Assert.False(shell.Window.IsVisible);

            // Tepsinin yanında 2 saniyelik bildirim çıkar, uygulama ondan sonra da çalışır (23.12.2026).
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.Equal("Mulip sistem tepsisinde çalışmaya devam ediyor. Açmak için simgesine tıklayın.", shell.Integration.TrayNotice!.FindControl<TextBlock>("Message")!.Text);
            await shell.WaitAsync(() => shell.Integration.TrayNotice is null);
            Assert.InRange(watch.Elapsed.TotalSeconds, 1.9, 4);
            Assert.NotNull(shell.Integration.TrayMenu);
            shell.System.OpenAgain();
            Assert.True(shell.Window.IsVisible);

            // Pencere açılınca bildirim hemen kapanır; bilgi bildirimleri kapalıysa hiç çıkmaz.
            shell.Click("WindowClose");
            Assert.NotNull(shell.Integration.TrayNotice);
            shell.System.OpenAgain();
            Assert.Null(shell.Integration.TrayNotice);
            shell.ViewModel.Settings.Notices.ShowsInfo = false;
            shell.Click("WindowClose");
            Assert.Null(shell.Integration.TrayNotice);
            shell.System.OpenAgain();
        }

        shell.Window.Hide();
        shell.System.OpenAgain();
        Assert.True(shell.Window.IsVisible);
        // Tepsi menüsündeki işaret kaldırılınca Ayarlar'daki seçenek de kapanır (23.12.2026, 10. madde).
        shell.Window.Hide();
        Assert.True(Item("X ile tepsiye küçült").IsChecked);
        Click("X ile tepsiye küçült");
        Assert.False(shell.ViewModel.Settings.ClosesToTray);
        Assert.Empty(TrayIcon.GetIcons(Avalonia.Application.Current!)!);
        Assert.Null(shell.Integration.TrayMenu);
        Assert.True(shell.Window.IsVisible);
    }

    /// <summary>
    /// macOS'ta simgenin menüsü başka bir menüyle değiştirilirse Avalonia hata fırlatır ve Mulip kapanır (24.12.2026, demo açılırken).
    /// Simge listeye menüsüyle girmeli, sonra yalnız menünün içi yenilenmelidir.
    /// </summary>
    [AvaloniaFact]
    public async Task Tray_icon_keeps_the_same_menu_for_its_whole_life()
    {
        var replaced = 0;
        using var watch = TrayIcon.MenuProperty.Changed.Subscribe(new Avalonia.Reactive.AnonymousObserver<AvaloniaPropertyChangedEventArgs<NativeMenu?>>(e =>
            replaced += TrayIcon.GetIcons(Avalonia.Application.Current!)?.Contains((TrayIcon)e.Sender) == true || e.OldValue.GetValueOrDefault() is not null ? 1 : 0));
        using var shell = await ShellFixture.OpenAsync();
        var menu = shell.Integration.TrayMenu!;
        var count = menu.Items.Count;
        Assert.Same(menu, Assert.Single(TrayIcon.GetIcons(Avalonia.Application.Current!)!).Menu);

        shell.ViewModel.Settings.Notices.ShowsInfo = false;
        shell.VisibleTexts();
        Assert.Same(menu, shell.Integration.TrayMenu);
        Assert.Equal(count, menu.Items.Count);
        Assert.Equal(0, replaced);
    }

    /// <summary>Tepsi altta ise bildirim sağ altta, üstte ise (macOS) sağ üstte çıkar.</summary>
    [Fact]
    public void Tray_notice_opens_on_the_side_of_the_tray()
    {
        var (screen, size) = (new PixelRect(0, 0, 1920, 1080), new PixelSize(300, 100));
        Assert.Equal(new(1620, 940), TrayNoticeWindow.PlaceIn(screen, new(0, 0, 1920, 1040), size));
        Assert.Equal(new(1620, 30), TrayNoticeWindow.PlaceIn(screen, new(0, 30, 1920, 1050), size));
        Assert.Equal(new(1620, 980), TrayNoticeWindow.PlaceIn(screen, screen, size));
    }

    [AvaloniaFact]
    public async Task Sleep_timer_accepts_minutes_or_a_clock_time()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 0);
        shell.Player.SleepAfterCommand.Execute("30");
        Assert.True(shell.Player.HasSleepTimer);
        shell.Player.CancelSleepCommand.Execute(null);
        Assert.False(shell.Player.HasSleepTimer);

        shell.Player.SleepCustomCommand.Execute(null);
        shell.VisibleTexts();
        shell.Find<TextBox>("SleepTime").Text = "yarın";
        shell.Click("StartSleep");
        shell.Capture("uyku-hata");
        Assert.True(shell.Dialogs.IsOpen);
        shell.Find<TextBox>("SleepTime").Text = "90";
        shell.Click("StartSleep");
        Assert.False(shell.Dialogs.IsOpen);
        Assert.True(shell.Player.HasSleepTimer);

        var now = new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.FromHours(3));
        Assert.Equal(now.AddMinutes(90), SleepTimerViewModel.Parse(" 23:30 ", now));
        Assert.Equal(now.AddHours(3), SleepTimerViewModel.Parse("1.00", now));
        Assert.Equal(now.AddMinutes(1), SleepTimerViewModel.Parse("1", now));
        Assert.All(["", "0", "-5", "1441", "24:00", "23:60", "abc", null], text => Assert.Null(SleepTimerViewModel.Parse(text, now)));
    }

    [AvaloniaFact]
    public async Task Sound_settings_reach_the_engine_and_are_saved()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        shell.Find<ComboBox>("EqualizerPreset").SelectedIndex = (int)EqualizerPreset.Rock;
        Assert.Equal(EqualizerPreset.Rock, shell.Engine.Settings.Preset);
        Assert.False(shell.Find<Grid>("CustomEqualizer").IsVisible);

        // "Özel" seçilince o an duyulan Rock ayarından başlanır.
        shell.Find<ComboBox>("EqualizerPreset").SelectedIndex = (int)EqualizerPreset.Custom;
        Assert.Equal(EqualizerGains.For(EqualizerPreset.Rock), shell.Engine.Settings.ActiveGains());
        shell.Find<Slider>("Crossfade").Value = 6;
        shell.Find<ComboBox>("Normalization").SelectedIndex = (int)NormalizationMode.Album;

        shell.Find<Border>("PlayerSettings").BringIntoView();
        Assert.Contains("6 saniye", shell.VisibleTexts());
        shell.Capture("ayarlar-oynatici");
        Assert.Equal(
            (EqualizerPreset.Custom, 6, NormalizationMode.Album),
            (shell.Store.Saved!.Audio.Preset, shell.Store.Saved.Audio.CrossfadeSeconds, shell.Store.Saved.Audio.Normalization));

        shell.Find<RadioButton>("EnglishLanguage").BringIntoView();
        shell.Click(shell.Find<RadioButton>("EnglishLanguage"));
        shell.Find<Border>("PlayerSettings").BringIntoView();
        Assert.Contains("Custom", shell.VisibleTexts());
        Assert.Equal(EqualizerPreset.Custom, shell.Engine.Settings.Preset);
    }

    [AvaloniaFact]
    public async Task Equalizer_settings_are_saved_under_a_name_chosen_changed_and_deleted()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        var (settings, box) = (shell.ViewModel.Settings, shell.Find<ComboBox>("EqualizerPreset"));
        Assert.False(shell.Find<Button>("SaveEqualizer").IsEffectivelyVisible);
        box.SelectedIndex = (int)EqualizerPreset.Custom;
        settings.Bass = 4;
        Assert.False(shell.Find<Button>("SaveEqualizer").IsEffectivelyEnabled);
        shell.Find<TextBox>("EqualizerName").Text = " Araba ";
        shell.Click("SaveEqualizer");
        shell.Settle();
        Assert.Equal("Araba", $"{box.SelectedItem}");
        box.SelectedIndex = (int)EqualizerPreset.Custom;
        settings.Bass = -6;
        shell.Find<TextBox>("EqualizerName").Text = "Gece";
        shell.Click("SaveEqualizer");
        Assert.Equal("Gece", settings.Preset!.Label);
        Assert.Equal(["Araba", "Gece"], shell.Store.Saved!.Audio.Profiles.Select(profile => profile.Name));

        box.SelectedIndex = (int)EqualizerPreset.Custom + 1;
        Assert.Equal(new EqualizerGains(4, 0, 0), shell.Engine.Settings.ActiveGains());
        shell.Find<Slider>("Crossfade").BringIntoView();
        shell.Settle();
        shell.Capture("eq-profili");

        // Kaydırıcı yalnız seçili profili değiştirir.
        settings.Treble = 3;
        box.SelectedIndex = (int)EqualizerPreset.Rock;
        Assert.Equal(EqualizerGains.For(EqualizerPreset.Rock), shell.Engine.Settings.ActiveGains());
        box.SelectedIndex = (int)EqualizerPreset.Custom + 1;
        Assert.Equal(new EqualizerGains(4, 0, 3), shell.Engine.Settings.ActiveGains());

        shell.Click("DeleteEqualizer");
        Assert.Equal(["Gece"], shell.Store.Saved!.Audio.Profiles.Select(profile => profile.Name));
        shell.Settle();
        Assert.Equal(("Özel", "Özel"), (settings.Preset!.Label, $"{box.SelectedItem}"));
        Assert.Equal(new EqualizerGains(4, 0, 3), shell.Engine.Settings.ActiveGains());
    }

    [AvaloniaFact]
    public async Task Narrow_window_keeps_the_controls_usable()
    {
        using var shell = await ShellFixture.OpenAsync();
        DoubleClickRow(shell, 0);
        shell.Window.Width = 640;
        shell.Window.Height = 520;
        shell.VisibleTexts();
        shell.Capture("oynatici-dar");

        foreach (var name in (string[])["Shuffle", "Previous", "PlayPause", "Next", "Repeat", "Mute", "EnterFullScreen"])
        {
            var button = shell.Find<Button>(name);
            var left = button.TranslatePoint(default, shell.Window)!.Value.X;
            Assert.InRange(left, 0, 640 - button.Bounds.Width);
        }
    }

    private static IEnumerable<ArtworkView> Artworks(ShellFixture shell) =>
        shell.Window.GetVisualDescendants().OfType<ArtworkView>().Where(view => view.IsEffectivelyVisible);

    private static void Advance(ShellFixture shell, double seconds)
    {
        shell.Engine.Advance(TimeSpan.FromSeconds(seconds));
        shell.Player.Tick();
        Dispatcher.UIThread.RunJobs();
    }

    private static void SelectRow(ShellFixture shell, int index)
    {
        shell.Find<ListBox>("SongList").ScrollIntoView(index);
        shell.VisibleTexts();
        shell.Click(shell.Find<ListBox>("SongList").ContainerFromIndex(index)!);
    }

    private static void DoubleClickRow(ShellFixture shell, int index)
    {
        shell.Find<ListBox>("SongList").ScrollIntoView(index);
        shell.VisibleTexts();
        var row = shell.Find<ListBox>("SongList").ContainerFromIndex(index)!;
        var point = row.TranslatePoint(new(200, row.Bounds.Height / 2), shell.Window)!.Value;
        for (var click = 0; click < 2; click++)
        {
            shell.Window.MouseDown(point, MouseButton.Left);
            shell.Window.MouseUp(point, MouseButton.Left);
        }

        Dispatcher.UIThread.RunJobs();
    }
}
