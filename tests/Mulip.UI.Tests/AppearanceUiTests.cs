using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Mulip.Application.Notifications;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Infrastructure.Storage;

namespace Mulip.UI.Tests;

/// <summary>Görünüm, bildirim, hata raporu, yardım ve yardım balonları; gerçek pencerede.</summary>
public sealed class AppearanceUiTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Custom_colours_can_be_saved_reused_and_deleted_in_settings()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        var look = shell.ViewModel.Settings.Appearance;

        // Hazır renk kaydedilmez; özel renk bir kez kaydedilir.
        Assert.False(look.SaveAccentCommand.CanExecute(null));
        Assert.False(look.HasSavedSwatches);
        look.CodeText = "#c04080";
        look.SaveAccentCommand.Execute(null);
        Assert.Equal(["#C04080"], SharedColours(shell));
        Assert.False(look.SaveAccentCommand.CanExecute(null));

        // Kaydırıcı daha uygulanmadan kaydedilirse görünen renk kaydedilir.
        look.Hue = 200;
        look.SaveAccentCommand.Execute(null);
        Assert.Equal(2, look.SavedSwatches.Count);
        Assert.Equal(look.Accent, look.SavedSwatches[1].Color);

        // Yuvarlak örneğe tıklamak rengi uygular; sağ tık uygulamadan menüyü açar.
        var list = shell.Find<ListBox>("SavedAccents");
        list.BringIntoView();
        shell.Settle();
        shell.Click(list.ContainerFromIndex(0)!);
        Assert.Equal("#C04080", look.Accent);
        shell.Capture("kayitli-renkler");
        var second = list.ContainerFromIndex(1)!;
        var middle = second.TranslatePoint(new(second.Bounds.Width / 2, second.Bounds.Height / 2), shell.Window)!.Value;
        shell.Window.MouseDown(middle, MouseButton.Right);
        shell.Window.MouseUp(middle, MouseButton.Right);
        shell.Settle();
        Assert.Equal("#C04080", look.Accent);
        var menu = second.GetVisualDescendants().OfType<Border>().Select(border => border.ContextMenu).OfType<ContextMenu>().Single();
        Assert.True(menu.IsOpen);
        ((MenuItem)menu.Items[0]!).RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
        menu.Close();
        shell.Settle();
        Assert.Equal(["#C04080"], SharedColours(shell));

        // Kullanılan renk silinince uygulamanın rengi değişmez.
        look.DeleteAccentCommand.Execute(look.SavedSwatches[0]);
        Assert.False(look.HasSavedSwatches);
        Assert.Equal("#C04080", look.Accent);

        // En çok 12 renk; dolunca düğme kapanır ve nedeni yazar.
        for (var index = 0; index < AccentColors.MaxSaved; index++)
        {
            look.CodeText = $"#1020{index + 16:X2}";
            look.SaveAccentCommand.Execute(null);
        }

        look.CodeText = "#ABCDEF";
        Assert.False(look.SaveAccentCommand.CanExecute(null));
        Assert.Contains("12", look.SaveNote);
    }

    [AvaloniaFact]
    public async Task Saved_colours_are_shared_with_the_welcome_screen_and_its_colour_can_be_used_in_an_account()
    {
        // Hesabın kendi tercihlerinde kalmış renkler ortak listeye taşınır.
        var stored = AppPreferences.Default with { Accent = "#338CED", SavedAccents = ["#102030"] };
        using var shell = await ShellFixture.StartAsync(stored: new(stored, PreferencesLoadStatus.Loaded));
        shell.Welcome.Look.CodeText = "#C04080";
        await shell.OpenDemoAsync(AppPage.Settings);
        var look = shell.ViewModel.Settings.Appearance;
        Assert.Equal(["#102030"], SharedColours(shell));
        Assert.Empty(shell.Store.Saved!.SavedAccents);
        look.CodeText = "#ABCDEF";
        look.SaveAccentCommand.Execute(null);

        // Açık hesapta değilken seçilen ana renk tek tuşla alınır; düğme sonra kaybolur.
        var useMain = shell.Find<Button>("UseMainAccent");
        shell.Settle();
        useMain.BringIntoView();
        shell.Settle();
        Assert.True(useMain.IsVisible);
        shell.Capture("ana-renk");
        shell.Click("UseMainAccent");
        shell.Settle();
        Assert.Equal("#C04080", look.Accent);
        Assert.Equal("#C04080", shell.Store.Saved!.Accent);
        Assert.False(useMain.IsVisible);

        // Kaydedilen renkler açılış ekranındaki paletin içinde durur; seçince uygulanır.
        look.CodeText = "#338CED";
        await shell.Host.CloseAsync();
        shell.Settle();
        var saved = OpenPalette(shell).GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "SavedAccents");
        Assert.Equal(2, saved.ItemCount);
        shell.Capture("acilis-kayitli-renkler");
        saved.SelectedIndex = 1;
        shell.Settle();
        Assert.Equal(Color.Parse("#ABCDEF"), BrushOf(shell, "Brush.Accent"));
    }

    [AvaloniaFact]
    public async Task Welcome_colour_never_leaks_into_an_account_that_is_open_or_opening()
    {
        var stored = AppPreferences.Default with { Accent = "#338CED" };
        using var shell = await ShellFixture.StartAsync(stored: new(stored, PreferencesLoadStatus.Loaded));
        var theme = shell.Get<ThemeService>();
        for (var round = 0; round < 3; round++)
        {
            shell.Welcome.Look.CodeText = "#C04080";
            shell.Settle();
            Assert.Equal("#C04080", theme.Accent);

            // Kaydırıcının geciken son adımı hesap açılırken gelir.
            var opening = shell.Welcome.OpenDemoAsync();
            shell.Welcome.Look.CodeText = $"#D9A30{round}";
            await opening;
            shell.Settle();
            Assert.Equal("#338CED", theme.Accent);
            Assert.Equal(BrushOf(shell, "Brush.Accent"), ((ISolidColorBrush)shell.Find<MulipLogo>("MenuLogo").Accent!).Color);
            await shell.Host.CloseAsync();
            shell.Settle();
            Assert.Equal($"#D9A30{round}", theme.Accent);
            Assert.Equal(BrushOf(shell, "Brush.Accent"), ((ISolidColorBrush)shell.Find<MulipLogo>("WelcomeLogo").Accent!).Color);
        }
    }

    [AvaloniaFact]
    public async Task Welcome_screen_opens_a_colour_palette_and_folder_icon_marks_plain_accounts()
    {
        using var shell = await ShellFixture.StartAsync();
        shell.Settle();
        // Alttaki tek düğmenin içinde tema, hazır renkler ve özel renk birlikte durur (22.12.2026, 5. madde).
        var palette = shell.Find<Button>("WelcomePalette");
        Assert.Equal(shell.Window.Bounds.Width / 2, palette.TranslatePoint(new(palette.Bounds.Width / 2, 0), shell.Window)!.Value.X, 1.0);
        Assert.DoesNotContain(shell.Window.GetVisualDescendants().OfType<ListBox>(), list => list.IsEffectivelyVisible && list.Classes.Contains("swatches"));
        var panel = OpenPalette(shell);
        Assert.True(palette.Flyout!.IsOpen);
        var presets = panel.GetVisualDescendants().OfType<ListBox>().Single(list => list.Name == "WelcomeAccents");
        presets.SelectedIndex = 1;
        shell.Settle();
        Assert.Equal(Color.Parse("#338CED"), BrushOf(shell, "Brush.Accent"));
        panel.GetVisualDescendants().OfType<RadioButton>().Single(button => button.Name == "WelcomeLight").IsChecked = true;
        shell.Settle();
        Assert.True(shell.Welcome.IsLightTheme);
        shell.Capture("acilis-paleti-acik");
        panel.GetVisualDescendants().OfType<RadioButton>().Single(button => button.Name == "WelcomeDark").IsChecked = true;

        // Seçilen renk ekrana hemen uygulanır ve kaydedilebilir.
        shell.Welcome.Look.CodeText = "#C04080";
        shell.Welcome.Look.SaveAccentCommand.Execute(null);
        shell.Settle();
        Assert.Equal(Color.Parse("#C04080"), BrushOf(shell, "Brush.Accent"));
        Assert.Null(shell.Welcome.Swatch);
        shell.Capture("acilis-paleti");
        palette.Flyout.Hide();
    }

    private static Control OpenPalette(ShellFixture shell)
    {
        shell.Settle();
        var palette = shell.Find<Button>("WelcomePalette");
        shell.Click(palette);
        shell.Settle();
        return (Control)((Flyout)palette.Flyout!).Content!;
    }

    [AvaloniaFact]
    public async Task Colour_follows_the_slider_at_once_and_is_saved_when_it_stops()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        shell.Settle();
        var look = shell.ViewModel.Settings.Appearance;
        var theme = shell.Get<ThemeService>();
        var before = look.Accent;
        look.Hue = 330;
        look.Saturation = 80;

        // Daha kaydedilmedi ama Mulip'in ve Fluent'in fırçaları yeni renkte.
        Assert.Equal(before, look.Accent);
        Assert.Equal(before, theme.Accent);
        var shown = BrushOf(shell, "Brush.Accent");
        Assert.NotEqual(Color.Parse(before), shown);
        Assert.Equal(330, shown.ToHsl().H, 0);
        Assert.Equal(shown, BrushOf(shell, "SliderTrackValueFill"));
        shell.Capture("kaydirici-aninda");

        await shell.WaitAsync(() => theme.Accent != before);
        Assert.Equal(theme.Accent, shell.Store.Saved!.Accent);
        Assert.Equal(shown, BrushOf(shell, "Brush.Accent"));

        // Kaydırıcı durmadan hesaptan çıkılırsa ön izleme rengi açılış ekranında kalmaz.
        look.Hue = 60;
        await shell.Host.CloseAsync();
        shell.Settle();
        Assert.Equal(Color.Parse(theme.Accent), BrushOf(shell, "Brush.Accent"));
        Assert.Equal(Color.Parse(theme.Accent), BrushOf(shell, "SliderTrackValueFill"));
    }

    [AvaloniaTheory]
    [InlineData(ThemeMode.Light)]
    [InlineData(ThemeMode.Dark)]
    public async Task Every_control_uses_the_chosen_colour_in_both_themes(ThemeMode mode)
    {
        var stored = AppPreferences.Default with { Accent = "#E0218A", Theme = mode };
        using var shell = await ShellFixture.OpenAsync(stored: new(stored, PreferencesLoadStatus.Loaded), page: AppPage.Settings);
        shell.Settle();
        foreach (var key in new[]
        {
            "SliderTrackValueFill", "SliderThumbBackground", "CheckBoxCheckBackgroundFillChecked", "RadioButtonOuterEllipseCheckedFill",
            "TabItemHeaderSelectedPipeFill", "TextControlBorderBrushFocused", "ToggleSwitchFillOn", "SystemControlHighlightAccentBrush",
        })
        {
            Assert.Equal(Color.Parse("#E0218A"), BrushOf(shell, key));
        }

        // Grafiklerin ilk rengi de seçilen renktir; benzeri olan hazır renk listeden çıkar.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        shell.Settle();
        var chart = shell.Window.GetVisualDescendants().OfType<ChartView>().First();
        Assert.Equal(Color.Parse("#E0218A"), ((ISolidColorBrush)chart.Accent!).Color);
        var series = ChartView.SeriesFor(Color.Parse("#338CED"), isLight: false);
        Assert.Equal(5, series.Distinct().Count());
        Assert.Equal(Color.Parse("#338CED"), series[0]);
    }

    /// <summary>Pencerenin üst çeyreğindeki en parlak renk kanalı; giriş logosu oraya uzanmaz.</summary>
    private static byte BrightestAtTop(ShellFixture shell)
    {
        using var frame = shell.Window.CaptureRenderedFrame()!;
        var area = new PixelRect(0, 0, frame.PixelSize.Width, frame.PixelSize.Height / 4);
        var pixels = new byte[area.Width * area.Height * 4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixels, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            frame.CopyPixels(area, handle.AddrOfPinnedObject(), pixels.Length, area.Width * 4);
        }
        finally
        {
            handle.Free();
        }

        return pixels.Where((_, index) => index % 4 != 3).Max();
    }

    [AvaloniaFact]
    public async Task Splash_spins_the_logo_reveals_the_name_and_bursts_into_the_waiting_screen()
    {
        using var shell = await ShellFixture.StartAsync();
        Assert.Null(shell.Window.Splash);
        var clock = new StepClock();
        SplashScreen.Clock = clock;
        try
        {
            shell.Window.PlaySplash();
            var splash = shell.Window.Splash!;
            var field = shell.Find<ParticleField>("Particles");
            var shots = new Dictionary<int, string> { [600] = "giris-1-donme", [1300] = "giris-2-yazi", [2000] = "giris-3-logo", [2450] = "giris-4-dagilma", [2700] = "giris-5-ekran", [3000] = "giris-6-yerlesme" };
            while (shell.Window.Splash is not null)
            {
                clock.Milliseconds += 25;
                shell.Settle();
                foreach (var (time, name) in shots.Where(shot => splash.Elapsed >= shot.Key).ToList())
                {
                    Assert.Equal(time >= 2250, splash.IsBursting);
                    Assert.Equal(time >= 2000, field.IsHeld);
                    shell.Capture(name);
                    shots.Remove(time);
                    if (time == 2000)
                    {
                        // Logo beklerken arkadaki ekranın yazısı karanlıkta hiç seçilmez (1.1.2).
                        for (var frame = 0; frame < 4; frame++)
                        {
                            shell.Settle();
                        }

                        Assert.Equal(0, BrightestAtTop(shell));
                    }
                }

                Assert.True(clock.Milliseconds < 20000);
            }

            Assert.Empty(shots);
            Assert.False(field.IsHeld);
            shell.Capture("giris-7-bitti");
            Assert.DoesNotContain(splash, shell.Window.GetVisualDescendants());

            // Bir tuş veya tıklama dağılmaya atlar; alttaki düğmeye ulaşmaz.
            var step = shell.Welcome.Step;
            shell.Window.PlaySplash();
            var second = shell.Window.Splash!;
            shell.Settle();

            // Pencere giriş sırasında büyürse logo yeni boyutunda yeniden çizilir; büyütülüp bulanıklaşmaz (23.12.2026).
            var (density, width) = (second.LogoDensity, shell.Window.Width);
            shell.Window.Width = 800;
            shell.Settle();
            Assert.True(second.LogoDensity < density);
            shell.Window.Width = width;
            shell.Settle();
            Assert.Equal(density, second.LogoDensity);
            shell.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            Assert.True(second.IsBursting);
            shell.Window.MouseDown(new(620, 400), MouseButton.Left);
            shell.Window.MouseUp(new(620, 400), MouseButton.Left);
            Assert.Same(step, shell.Welcome.Step);
            for (var frame = 0; frame < 200 && shell.Window.Splash is not null; frame++)
            {
                clock.Milliseconds += 40;
                shell.Settle();
            }

            Assert.Null(shell.Window.Splash);

            // Hareket azaltma açıksa hiç oynamaz.
            shell.Welcome.ReduceMotion = true;
            await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
            shell.Window.PlaySplash();
            Assert.Null(shell.Window.Splash);
        }
        finally
        {
            SplashScreen.Clock = TimeProvider.System;
        }
    }

    [AvaloniaFact]
    public async Task App_icon_follows_the_accent_colour()
    {
        using var shell = await ShellFixture.OpenAsync();
        var first = shell.Window.Icon;
        Assert.NotNull(first);
        shell.ViewModel.Settings.Appearance.CodeText = "#C04080";
        var second = shell.Window.Icon;
        Assert.NotSame(first, second);

        // Windows meşgul uygulamadan simgeyi alamayabilir; uygulama boşa çıkınca yeniden verilir.
        await shell.WaitAsync(() => !ReferenceEquals(second, shell.Window.Icon));

        // Zemin yoktur: köşeler ve ortadaki oynat üçgeni saydam, logonun kolları seçilen renktedir (23.12.2026).
        using var stream = AppIcon.Draw("#C04080");
        var bytes = stream.ToArray();
        Assert.Equal(AppIcon.Sizes.Count, BitConverter.ToInt16(bytes, 4));
        for (var index = 0; index < AppIcon.Sizes.Count; index++)
        {
            var (length, offset) = (BitConverter.ToInt32(bytes, 6 + (index * 16) + 8), BitConverter.ToInt32(bytes, 6 + (index * 16) + 12));
            using var image = new Avalonia.Media.Imaging.Bitmap(new MemoryStream(bytes, offset, length));
            Assert.Equal(AppIcon.Sizes[index], image.PixelSize.Width);
            var size = image.PixelSize.Width;
            Assert.All((PixelPoint[])[new(0, 0), new(size - 1, 0), new(0, size - 1), new(size - 1, size - 1), new(size / 2, (int)(size * 0.55))],
                point => Assert.Equal(0, PixelOf(image, point).A));
            Assert.Contains(Enumerable.Range(0, size), y => PixelOf(image, new(size / 2, y)) is { A: 255 } color && color.R > color.G);
        }

        if (Environment.GetEnvironmentVariable("MULIP_SCREENSHOT_DIR") is { Length: > 0 } directory)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "simge.ico"), bytes, TestContext.Current.CancellationToken);
        }
    }

    private static Color PixelOf(Avalonia.Media.Imaging.Bitmap image, PixelPoint point)
    {
        var pixel = new byte[4];
        var handle = System.Runtime.InteropServices.GCHandle.Alloc(pixel, System.Runtime.InteropServices.GCHandleType.Pinned);
        try
        {
            image.CopyPixels(new PixelRect(point, new PixelSize(1, 1)), handle.AddrOfPinnedObject(), 4, 4);
        }
        finally
        {
            handle.Free();
        }

        return image.Format == Avalonia.Platform.PixelFormats.Rgba8888
            ? Color.FromArgb(pixel[3], pixel[0], pixel[1], pixel[2])
            : Color.FromArgb(pixel[3], pixel[2], pixel[1], pixel[0]);
    }

    private sealed class StepClock : TimeProvider
    {
        public long Milliseconds { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Milliseconds;
    }

    [AvaloniaFact]
    public async Task Window_has_its_own_buttons_that_cover_nothing_and_hide_in_full_screen()
    {
        using var shell = await ShellFixture.OpenAsync();
        Assert.SkipUnless(ShellWindow.DrawsOwnButtons, "Bu sistemde pencerenin kendi çubuğu kullanılır.");
        var buttons = shell.Find<WindowButtons>("OwnButtons");
        Assert.True(buttons.IsEffectivelyVisible);
        Assert.Equal(shell.Window.ClientSize.Width, buttons.Bounds.Right, 0.6);

        // Sağ panel açıkken de kapalıyken de düğmelerin altında başka düğme veya sekme yoktur; video sayfası da altında başlar.
        foreach (var panel in new[] { true, false })
        {
            foreach (var page in new[] { AppPage.Home, AppPage.Library, AppPage.Albums, AppPage.Playlists, AppPage.Videos, AppPage.Mix, AppPage.Statistics, AppPage.Import, AppPage.Trash, AppPage.Settings, AppPage.Help })
            {
                shell.ViewModel.SelectedNavigationItem = shell.Page(page);
                shell.Settle();
                var covered = shell.Window.GetVisualDescendants().OfType<InputElement>()
                    .Where(control => control is Button or TabItem or TextBox or ComboBox && control.IsEffectivelyVisible && !buttons.IsVisualAncestorOf(control))
                    .Where(control => control.TranslatePoint(default, shell.Window) is { } place && new Rect(place, control.Bounds.Size).Intersects(buttons.Bounds));
                Assert.Empty(covered.Select(control => $"{page}: {control.GetType().Name} {control.Name}"));
            }

            if (panel)
            {
                shell.Capture("pencere-dugmeleri");
                await shell.ViewModel.ToggleSidePanelCommand.ExecuteAsync(null);
            }
        }

        // Düğmeler en üst köşeye kadar basılabilir; boyutlandırma kenarı onları örtmez.
        var own = shell.Find<WindowButtons>("OwnButtons");
        var width = shell.Window.Bounds.Width;
        Assert.Equal("WindowClose", own.ButtonAt(new(width - 1, 0))?.Name);
        Assert.Equal("WindowMaximize", own.ButtonAt(new(width - 60, 0))?.Name);
        Assert.Null(own.ButtonAt(new(width - 200, 0)));

        // Gerçek tıklama kısa sürer; basılı düğme küçülürse en üst çizgi dışarıda kalır ve tıklama sayılmaz.
        foreach (var expected in new[] { WindowState.Maximized, WindowState.Normal })
        {
            var corner = new Point(shell.Window.Bounds.Width - 60, 0);
            shell.Window.MouseMove(corner);
            shell.Window.MouseDown(corner, MouseButton.Left);
            for (var wait = 0; wait < 10; wait++)
            {
                Thread.Sleep(20);
                shell.Settle();
            }

            shell.Window.MouseUp(corner, MouseButton.Left);
            shell.Settle();
            Assert.Equal(expected, shell.Window.WindowState);
        }

        // Üstteki boşluğa çift tıklamak pencereyi büyütür; düğme yeniden küçültür.
        foreach (var _ in new[] { 1, 2 })
        {
            shell.Window.MouseDown(new(600, 6), MouseButton.Left);
            shell.Window.MouseUp(new(600, 6), MouseButton.Left);
        }

        Assert.Equal(WindowState.Maximized, shell.Window.WindowState);
        shell.Find<Button>("WindowMaximize").RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Assert.Equal(WindowState.Normal, shell.Window.WindowState);
        shell.Window.WindowState = WindowState.FullScreen;
        Assert.False(buttons.IsVisible);
        shell.Window.WindowState = WindowState.Normal;
        Assert.True(buttons.IsVisible);
    }

    /// <summary>Hesap açılırken büyütülmüş pencere küçülüp yeniden büyümez; hesabın kendi ölçüsüne küçültünce geçer.</summary>
    [AvaloniaFact]
    public async Task Maximized_window_does_not_shrink_while_a_workspace_opens()
    {
        using var shell = await ShellFixture.OpenAsync();
        (shell.Window.Width, shell.Window.Height) = (1000, 700);
        shell.Settle();
        shell.Window.WindowState = WindowState.Maximized;
        shell.Settle();
        shell.Click("LeaveWorkspace");
        await shell.WaitAsync(() => shell.IsWorkspaceClosed && shell.Welcome.Step is WelcomeHomeViewModel);
        shell.Settle();

        var states = new List<WindowState>();
        shell.Window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty)
            {
                states.Add(shell.Window.WindowState);
            }
        };
        await shell.OpenDemoAsync();
        Assert.Empty(states);
        Assert.Equal(WindowState.Maximized, shell.Window.WindowState);

        shell.Window.WindowState = WindowState.Normal;
        shell.Settle();
        Assert.Equal((1000d, 700d), (shell.Window.Width, shell.Window.Height));

        // Küçük bırakılan alan küçük açılır; giriş ekranı büyütülmüşse tek adımda küçülür.
        shell.Click("LeaveWorkspace");
        await shell.WaitAsync(() => shell.IsWorkspaceClosed && shell.Welcome.Step is WelcomeHomeViewModel);
        shell.Settle();
        shell.Window.WindowState = WindowState.Maximized;
        shell.Settle();
        states.Clear();
        await shell.OpenDemoAsync();
        Assert.Equal([WindowState.Normal], states);
    }

    [AvaloniaFact]
    public async Task Accent_scale_density_and_text_size_apply_at_once_and_are_kept()
    {
        AppPreferences saved;
        using (var shell = await ShellFixture.OpenAsync(page: AppPage.Settings))
        {
            var appearance = shell.ViewModel.Settings.Appearance;
            var standard = shell.Find<TextBlock>("AppearanceTitle").FontSize;
            appearance.Swatch = appearance.Swatches.Single(swatch => swatch.Color == "#338CED");
            appearance.Scale = appearance.Scales.Single(choice => choice.Value == InterfaceScale.Large);
            appearance.Density = appearance.Densities.Single(choice => choice.Value == InterfaceDensity.Compact);
            appearance.TextSize = appearance.TextSizes.Single(choice => choice.Value == TextSize.ExtraLarge);
            shell.Settle();

            Assert.Equal(Color.Parse("#338CED"), BrushOf(shell, "Brush.Accent"));
            Assert.Equal(standard * 1.3, shell.Find<TextBlock>("AppearanceTitle").FontSize, 1);
            Assert.Equal(34.0, shell.Window.FindResource("Density.ControlHeight"));
            var row = shell.Find<Button>("ResetAccent");
            Assert.Equal(1.2, row.TransformToVisual(shell.Window)!.Value.M11, 3);
            saved = shell.Store.Saved!;
            shell.Capture("gorunum-buyuk");

            foreach (var page in (AppPage[])[AppPage.Home, AppPage.Library, AppPage.Albums, AppPage.Statistics, AppPage.Help])
            {
                shell.ViewModel.SelectedNavigationItem = shell.Page(page);
                shell.Settle();
                shell.Capture($"gorunum-buyuk-{page}");
            }
        }

        using (var reopened = await ShellFixture.OpenAsync(stored: new(saved, PreferencesLoadStatus.Loaded), page: AppPage.Settings))
        {
            Assert.Equal(Color.Parse("#338CED"), BrushOf(reopened, "Brush.Accent"));
            reopened.Click("ResetAccent");
            Assert.Equal(Color.Parse("#00A878"), BrushOf(reopened, "Brush.Accent"));

            // Karşılama ekranı hesabın görünümünü taşımaz.
            await reopened.Host.CloseAsync();
            Assert.Equal(40.0, reopened.Window.FindResource("Density.ControlHeight"));
        }
    }

    [AvaloniaFact]
    public async Task Custom_colour_code_is_checked_before_use()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        var appearance = shell.ViewModel.Settings.Appearance;

        appearance.CodeText = "#12";
        Assert.NotNull(appearance.CodeError);
        Assert.Equal(AccentColors.Default, appearance.Accent);

        appearance.CodeText = "#c04080";
        Assert.Null(appearance.CodeError);
        Assert.Equal("#C04080", appearance.Accent);
        Assert.Null(appearance.Swatch);

        appearance.Lightness = 80;
        await shell.WaitAsync(() => appearance.Accent != "#C04080");
        Assert.Equal(appearance.Accent, appearance.CodeText);
        Assert.Equal(appearance.Accent, shell.Store.Saved!.Accent);
    }

    [AvaloniaFact]
    public async Task High_contrast_can_be_turned_on_in_both_themes()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        var settings = shell.ViewModel.Settings;
        settings.Appearance.Contrast = settings.Appearance.Contrasts.Single(choice => choice.Value == HighContrastMode.On);
        shell.Settle();
        Assert.Equal(Colors.Black, BrushOf(shell, "Brush.Background"));
        Assert.Equal(new Thickness(1), shell.Find<Border>("NotificationSettings").BorderThickness);
        shell.Capture("kontrast-koyu");

        settings.Theme = ThemeMode.Light;
        shell.Settle();
        Assert.Equal(Colors.White, BrushOf(shell, "Brush.Background"));
        shell.Capture("kontrast-acik");
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.Settle();
        shell.Capture("kontrast-acik-kutuphane");
    }

    [AvaloniaFact]
    public async Task Hidden_level_is_not_shown_but_is_kept_in_the_history()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        var (notices, service) = (shell.ViewModel.Settings.Notices, shell.ViewModel.Notifications);
        notices.ShowsInfo = false;
        notices.ShowsErrors = false;
        service.ShowInfo("sessiz bilgi");
        service.ShowError("sessiz hata");
        Assert.Null(service.Current);

        service.ShowWarning("görünen uyarı");
        Assert.True(service.Current is { IsWarning: true });
        service.ShowError("kayıt başarısız", isImportant: true);
        Assert.Equal("kayıt başarısız", service.Current!.Text);

        await shell.WaitAsync(() => notices.Rows.Count == 4);
        notices.Filter = notices.Filters.Single(filter => filter.Value == NoticeLevel.Error);
        Assert.Equal(["kayıt başarısız", "sessiz hata"], notices.Rows.Select(row => row.Text));
        shell.Find<Expander>("NoticeHistory").IsExpanded = true;
        shell.Settle();
        shell.Find<Expander>("NoticeHistory").BringIntoView();
        shell.Settle();
        shell.Capture("bildirim-gecmisi");

        shell.Click("ClearNotices");
        await shell.WaitAsync(() => notices.IsEmpty);
    }

    [AvaloniaFact]
    public async Task Sounds_are_off_until_the_user_turns_them_on()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        shell.ViewModel.Notifications.ShowInfo("sessiz");
        Assert.Empty(shell.Sounds.Played);

        var notices = shell.ViewModel.Settings.Notices;
        notices.UsesSounds = true;
        notices.SoundVolume = 30;
        shell.Sounds.Played.Clear();
        shell.ViewModel.Notifications.ShowWarning("sesli");
        Assert.Equal([(NoticeLevel.Warning, 30)], shell.Sounds.Played);
    }

    [AvaloniaFact]
    public async Task Error_reports_can_be_seen_exported_and_deleted()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        Assert.Contains("Kayıtlı hata yok.", shell.VisibleTexts());

        shell.ErrorLog.Write("import", new IOException("C:\\gizli\\yol"));
        await shell.WaitAsync(() => !shell.ViewModel.Settings.Reports.IsEmpty);
        Assert.False(shell.Find<Button>("MailReports").IsVisible);
        shell.Click("ExportReports");
        Assert.Contains("System.IO.IOException", shell.Files.SavedText);
        Assert.DoesNotContain("gizli", shell.Files.SavedText);

        shell.Click("ClearReports");
        await shell.WaitAsync(() => shell.ViewModel.Settings.Reports.IsEmpty);
        Assert.Empty(shell.ErrorLog.Read());
    }

    [AvaloniaFact]
    public async Task Help_opens_with_F1_and_is_searchable_without_turkish_letters()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.KeyPress(Key.F1, RawInputModifiers.None, PhysicalKey.F1, null);
        shell.Settle();
        var help = Assert.IsType<HelpViewModel>(shell.ViewModel.CurrentPage);
        shell.Capture("yardim");

        help.Query = "kisayol yok böyle";
        Assert.True(help.HasNoMatch);
        help.Query = "parolami unuttum";
        var topic = Assert.Single(help.Sections.SelectMany(section => section.Topics));
        Assert.True(topic.IsOpen);
        Assert.Contains(shell.VisibleTexts(), text => text.Contains("Başka yolla doğrula", StringComparison.Ordinal));
        shell.Capture("yardim-arama");
    }

    /// <summary>Yardım'ın altındaki Hakkında: sürüm, son iki sürümün notları, lisanslar ve bağlantılar (23.12.2026, 3. ve 8. madde).</summary>
    [AvaloniaFact]
    public async Task About_page_shows_version_notes_and_licenses()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.About);
        var items = shell.ViewModel.NavigationItems.Select(item => item.Page).ToList();
        Assert.Equal(AppPage.Help, items[items.IndexOf(AppPage.About) - 1]);
        var about = Assert.IsType<AboutViewModel>(shell.ViewModel.CurrentPage);
        shell.Settle();
        shell.Capture("hakkinda");

        // En yeni sürüm açık, önceki kapalı gelir; notlar dille birlikte değişir.
        Assert.Equal([true, false], about.Notes.Select(note => note.IsOpen));
        Assert.StartsWith("1.1.1", about.Notes[1].Version, StringComparison.Ordinal);
        Assert.Contains(about.Notes[0].Topics[0].Blocks[0].Text, shell.VisibleTexts());
        Assert.DoesNotContain(about.Notes[1].Topics[0].Blocks[0].Text, shell.VisibleTexts());

        Assert.Empty(shell.Links.Opened);
        shell.Click("OpenRepository");
        Assert.Equal([AppInfo.Repository], shell.Links.Opened);
        Assert.Contains($"Sürüm {AppInfo.Version}", shell.Find<SelectableTextBlock>("AppVersion").Text);
        Assert.False(shell.Find<Button>("HelpMail").IsVisible);

        Assert.Contains("Tüm hakları saklıdır", shell.Find<TextBlock>("MulipLicense").Text);
        shell.Find<Button>("BuiltBy").BringIntoView();
        shell.Settle();
        shell.Capture("yardim-hakkinda");
        shell.Click("BuiltBy");
        shell.Click("OpenNotes");
        Assert.Equal([AppInfo.Repository, AppInfo.DeveloperPage, AppInfo.ReleaseNotes], shell.Links.Opened);
        Assert.Equal("https://github.com/KemilHoca/Mulip/blob/main/G%C3%BCncelleme%20Notlar%C4%B1.md", AppInfo.ReleaseNotes.AbsoluteUri);
        shell.ViewModel.Settings.Language = UiLanguage.English;
        await shell.WaitAsync(() => shell.Get<LocalizationService>().Language == UiLanguage.English);
        Assert.Equal("New", about.Notes[0].Topics[0].Title);
    }

    /// <summary>Ayrıntılı notlarda sürüm seçilir; Türkçe ve İngilizce aynı düzendedir ve işaretler ekrana çıkmaz.</summary>
    [AvaloniaFact]
    public async Task Detailed_changes_open_from_the_about_page_and_follow_the_chosen_version()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.About);
        shell.Click("ShowChanges");
        var dialog = Assert.IsType<ReleaseChangesViewModel>(shell.Dialogs.Current);
        shell.Settle();
        shell.Capture("degisiklikler");
        Assert.StartsWith(AppInfo.Version, dialog.Versions[0].Version, StringComparison.Ordinal);
        var index = dialog.Versions.ToList().FindIndex(version => version.Version.StartsWith("1.0.0", StringComparison.Ordinal));
        dialog.Selected = dialog.Versions[index];
        shell.Settle();
        Assert.Contains("Yeni özellik: Şifresiz hesaplar", shell.VisibleTexts());
        var scroller = shell.Find<ScrollViewer>("ChangesScroller");
        scroller.Offset = new(0, 900);
        shell.Settle();
        shell.Capture("degisiklikler-orta");
        Assert.True(scroller.Offset.Y > 800);

        dialog.Selected = dialog.Versions[index + 1];
        shell.Settle();
        Assert.Equal(0, scroller.Offset.Y);
        Assert.Contains("Hesaplar ve yedekleme", shell.VisibleTexts());
        shell.Click("CloseChanges");
        Assert.False(shell.Dialogs.IsOpen);

        var (turkish, english) = (ReleaseChanges.Read(UiLanguage.Turkish), ReleaseChanges.Read(UiLanguage.English));
        Assert.StartsWith("0.12.0", turkish[^1].Version, StringComparison.Ordinal);
        Assert.Equal(turkish.Select(Shape), english.Select(Shape));
        Assert.All(turkish.Concat(english).SelectMany(version => version.Lines), line =>
        {
            Assert.DoesNotContain("`", line.Text);
            Assert.DoesNotContain("](", line.Text);
            Assert.False(line.Text.StartsWith('#'), line.Text);
            Assert.True(line.Text.Split("**").Length % 2 == 1, line.Text);
        });

        static string Shape(VersionChanges version) => string.Concat(version.Lines.Select(line => (int)line.Kind));
    }

    /// <summary>Ayarlar'ın sağındaki bölüm adları kartlardan kurulur, bulunulan yeri gösterir ve tıklanan bölüme götürür (1. madde).</summary>
    [AvaloniaFact]
    public async Task Settings_index_follows_the_page_and_jumps_to_a_section()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        shell.Settle();
        var index = shell.Find<StackPanel>("IndexItems");
        var scroller = shell.Find<ScrollViewer>("Scroller");
        List<Button> Shown() => [.. index.Children.OfType<Button>().Where(item => item.IsVisible)];
        string Current() => (string)Shown().Single(item => item.Classes.Contains("current")).Content!;

        // Demo'da olmayan bölümlerin (Hesap, Güvenlik, Yedekleme) adı da yoktur; bütün görünen kartlar listededir.
        Assert.Equal(shell.Find<StackPanel>("Cards").Children.OfType<Border>().Count(card => card.IsVisible), Shown().Count);
        Assert.DoesNotContain("Hesap", Shown().Select(item => (string)item.Content!));
        Assert.Equal(Shown()[0].Content, Current());
        shell.Capture("ayarlar-bolumler");

        foreach (var item in Shown())
        {
            shell.Click(item);
            shell.Settle();
            Assert.Equal(item.Content, Current());
        }

        shell.Capture("ayarlar-bolumler-son");
        var player = shell.Find<Border>("PlayerSettings");
        shell.Click(Shown().Single(item => (string)item.Content! == "Oynatıcı"));
        shell.Settle();
        Assert.Equal(56, player.TranslatePoint(default, scroller)!.Value.Y, 1.0);
        scroller.Offset = default;
        shell.Settle();
        Assert.Equal(Shown()[0].Content, Current());

        shell.Window.Width = 700;
        shell.Settle();
        Assert.False(shell.Find<ScrollViewer>("Index").IsVisible);
    }

    [AvaloniaFact]
    public async Task Settings_show_how_much_space_songs_videos_and_images_use()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Settings);
        var storage = shell.ViewModel.Settings.Storage;
        await shell.WaitAsync(() => storage.Rows.Count == 4);
        Assert.Equal(["Şarkılar", "Videolar", "Görseller", "Diğer"], storage.Rows.Select(row => row.Name));
        Assert.Equal(1, storage.Rows.Sum(row => row.Ratio), 6);
        shell.Find<Border>("StorageUsage").BringIntoView();
        shell.Settle();
        shell.Capture("kullanilan-alan");

        // Sayfa yeniden açılınca yeniden ölçülür.
        var before = storage.TotalText;
        await File.WriteAllBytesAsync(
            Path.Combine(shell.Get<MulipDataPaths>().DemoVideoDirectory, $"{Guid.NewGuid()}.mp4"), new byte[50 << 20], TestContext.Current.CancellationToken);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        await shell.WaitAsync(() => storage.TotalText != before);
        Assert.True(storage.Rows[1].Ratio > 0.5);
    }

    [AvaloniaFact]
    public async Task Every_shipped_package_has_its_license_in_the_app()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.About);
        shell.Click("ShowLicenses");
        var dialog = Assert.IsType<LicensesViewModel>(shell.Dialogs.Current);
        shell.Settle();
        shell.Capture("lisanslar");
        shell.Click("CloseLicenses");
        Assert.False(shell.Dialogs.IsOpen);

        var names = string.Join(", ", dialog.Components.Select(component => component.Name));
        Assert.All(dialog.Components, component => Assert.True(component.Lines.Count > 10, component.Name));
        Assert.All((string[])["FFmpeg", ".NET Runtime", "Plus Jakarta Sans"], name => Assert.Contains(name, names));

        // Paket eklenir veya yükseltilirse tools/licenses/Generate.cs yeniden çalıştırılmalıdır.
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Mulip.sln")))
        {
            root = root.Parent!;
        }

        using var packages = System.Text.Json.JsonDocument.Parse(
            await File.ReadAllTextAsync(Path.Combine(root.FullName, "src", "Mulip.Desktop", "packages.lock.json"), TestContext.Current.CancellationToken));
        foreach (var package in packages.RootElement.GetProperty("dependencies").EnumerateObject().SelectMany(target => target.Value.EnumerateObject()))
        {
            if (package.Value.TryGetProperty("resolved", out var version) && package.Name != "Avalonia.BuildServices" && !package.Name.EndsWith(".WebAssembly", StringComparison.Ordinal))
            {
                Assert.Contains($"{package.Name} {version}", names);
            }
        }
    }

    [Fact]
    public void Guides_have_the_same_structure_in_both_languages()
    {
        var (turkish, english) = (HelpGuide.Read(UiLanguage.Turkish), HelpGuide.Read(UiLanguage.English));
        Assert.Equal(Shape(turkish), Shape(english));
        Assert.All(turkish.Concat(english).SelectMany(section => section.Topics), topic => Assert.NotEmpty(topic.Blocks));

        // Uygulamada yalnız son iki sürümün notu durur.
        var (notes, englishNotes) = (HelpGuide.ReadNotes(UiLanguage.Turkish), HelpGuide.ReadNotes(UiLanguage.English));
        Assert.Equal(2, notes.Count);
        Assert.Equal(Shape(notes), Shape(englishNotes));

        static string Shape(IReadOnlyList<HelpSection> guide) => string.Join("\n", guide.Select(section =>
            string.Join(",", section.Topics.Select(topic => string.Concat(topic.Blocks.Select(block => block.IsKey ? "k" : block.HasMark ? "m" : "p"))))));
    }

    [AvaloniaFact]
    public async Task Hints_are_remembered_only_after_the_user_finishes_or_skips()
    {
        AppPreferences saved;
        using (var shell = await ShellFixture.OpenAsync(page: AppPage.Home, hints: true))
        {
            var hints = shell.ViewModel.Hints;
            await shell.WaitAsync(() => hints.Shown is not null);
            Assert.Contains("Sayfalar", shell.VisibleTexts());
            Assert.True(shell.Find<Button>("NextHint").IsFocused);
            shell.Capture("balon-1");

            shell.Click("NextHint");
            Assert.Equal("2 / 3", hints.Progress);
            shell.Settle();
            shell.Capture("balon-2");
            shell.Click("BackHint");
            Assert.Equal("1 / 3", hints.Progress);
            Assert.Empty(shell.Store.Saved?.SeenHints ?? []);

            shell.Click("NextHint");
            shell.Click("NextHint");
            shell.Click("NextHint");
            Assert.Null(hints.Shown);
            Assert.Equal(["home"], shell.Store.Saved!.SeenHints);

            // Kapatılan balon "görüldü" sayılmaz ama bu oturumda yeniden açılmaz.
            shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
            shell.Settle();
            shell.Capture("balon-kutuphane");
            shell.Window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            Assert.Null(hints.Shown);
            shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Home);
            shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
            Assert.Null(hints.Shown);
            saved = shell.Store.Saved!;
        }

        using (var reopened = await ShellFixture.OpenAsync(stored: new(saved, PreferencesLoadStatus.Loaded), page: AppPage.Home, hints: true))
        {
            Assert.Null(reopened.ViewModel.Hints.Shown);
            reopened.ViewModel.SelectedNavigationItem = reopened.Page(AppPage.Library);
            Assert.NotNull(reopened.ViewModel.Hints.Shown);
            reopened.Click("SkipHint");
            Assert.Equal(["home", "library"], reopened.Store.Saved!.SeenHints);

            reopened.ViewModel.SelectedNavigationItem = reopened.Page(AppPage.Help);
            reopened.Settle();
            reopened.Click("RestartHints");
            reopened.ViewModel.SelectedNavigationItem = reopened.Page(AppPage.Home);
            Assert.NotNull(reopened.ViewModel.Hints.Shown);
        }
    }

    [AvaloniaFact]
    public async Task Every_hint_points_at_a_real_control()
    {
        using var shell = await ShellFixture.OpenAsync();
        await shell.Service.MoveToTrashAsync(shell.Library.Songs[0].Id);
        foreach (var hint in HintsViewModel.All)
        {
            if (hint.Page is { } page)
            {
                shell.ViewModel.SelectedNavigationItem = shell.Page(page);
                shell.Settle();
            }

            Assert.All(hint.Steps, step => Assert.Contains(
                shell.Window.GetVisualDescendants().OfType<Control>(), control => control.Name == step.Target));
        }
    }

    [AvaloniaFact]
    public async Task Window_place_and_full_screen_player_come_back()
    {
        using (var shell = await ShellFixture.OpenAsync(root: _root))
        {
            shell.Window.Width = 1111;
            shell.Window.Height = 777;
            shell.Window.Position = new PixelPoint(40, 60);
            shell.Settle();
            shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs[0]);
            await shell.WaitAsync(() => shell.Player.HasSong);
            shell.Player.EnterFullScreenCommand.Execute(null);
            shell.ViewModel.Notifications.ShowInfo("önceki oturum");
            shell.Settle();
            shell.ExitNormally();
        }

        using (var reopened = await ShellFixture.OpenAsync(root: _root))
        {
            await reopened.WaitAsync(() => reopened.Player.IsFullScreen);
            Assert.False(reopened.Player.IsPlaying);
            Assert.Contains(reopened.ViewModel.Settings.Notices.Rows, row => row.Text == "önceki oturum");
            reopened.Player.LeaveFullScreenCommand.Execute(null);
            reopened.Settle();
            Assert.Equal((1111, 777), (reopened.Window.ClientSize.Width, reopened.Window.ClientSize.Height));
            Assert.Equal(new PixelPoint(40, 60), reopened.Window.Position);
        }
    }

    private static IReadOnlyList<string> SharedColours(ShellFixture shell) => shell.Get<WelcomePreferences>().Service.Current.SavedAccents;

    private static Color BrushOf(ShellFixture shell, string key) =>
        ((ISolidColorBrush)shell.Window.FindResource(shell.Window.ActualThemeVariant, key)!).Color;
}
