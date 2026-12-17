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

namespace Mulip.UI.Tests;

/// <summary>Görünüm, bildirim, hata raporu, yardım ve yardım balonları; gerçek pencerede.</summary>
public sealed class AppearanceUiTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => ShellFixture.DeleteFolder(_root);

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
        service.ShowUndo("geçmiş silindi", () => Task.CompletedTask);
        Assert.Equal("geçmiş silindi", service.Current!.Text);

        await shell.WaitAsync(() => notices.Rows.Count == 5);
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

        Assert.Empty(shell.Links.Opened);
        shell.Click("OpenRepository");
        Assert.Equal([AppInfo.Repository], shell.Links.Opened);
        Assert.Contains($"Sürüm {AppInfo.Version}", shell.Find<SelectableTextBlock>("AppVersion").Text);
        Assert.False(shell.Find<Button>("HelpMail").IsVisible);
    }

    [AvaloniaFact]
    public async Task Every_shipped_package_has_its_license_in_the_app()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Help);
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

    private static Color BrushOf(ShellFixture shell, string key) =>
        ((ISolidColorBrush)shell.Window.FindResource(shell.Window.ActualThemeVariant, key)!).Color;
}
