using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

/// <summary>
/// Tanıtım sunumu için demo verisiyle ekran görüntüleri çeker. Yalnız istenince çalışır:
/// <c>MULIP_SCREENSHOT_DIR</c> görüntülerin yazılacağı klasör, <c>MULIP_PRESENTATION=1</c>.
/// Geçici bir veri klasörü kullanır; asıl Mulip verisine dokunmaz.
/// </summary>
public sealed class PresentationShots
{
    [AvaloniaFact]
    public async Task Capture_screens_for_the_presentation()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("MULIP_PRESENTATION") == "1", "MULIP_PRESENTATION=1 tanımlı değil.");

        using (var first = await ShellFixture.StartAsync())
        {
            Resize(first);
            first.Capture("01-karsilama");
        }

        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        Resize(shell);
        var songs = shell.Library.Songs.Select(row => row.Id).ToList();
        shell.Library.List.Actions.Play(songs, songs[0]);
        shell.Player.Tick();
        await Show(shell, AppPage.Home, "02-ana-ekran");
        await Show(shell, AppPage.Library, "03-kutuphane");

        shell.Library.SelectedLayout = shell.Library.Layouts.Last();
        await Show(shell, AppPage.Library, "04-kutuphane-izgara");
        shell.Library.SelectedLayout = shell.Library.Layouts.First();

        shell.ViewModel.Search.Text = "gece";
        await Show(shell, AppPage.Search, "05-arama");

        await Show(shell, AppPage.Albums, "06-albumler");
        shell.Library.List.Actions.OpenAlbum(songs[2]);
        await Wait(shell);
        shell.Capture("07-album");

        await Show(shell, AppPage.Playlists, "08-listeler");
        await Show(shell, AppPage.Import, "09-ice-aktar");
        foreach (var title in (string[])["Adsız Kayıt", "Uzun Gece Konseri"])
        {
            Assert.True((await shell.Service.MoveToTrashAsync(shell.Service.Current.Songs.Single(song => song.Title == title).Id)).Succeeded);
        }

        await Show(shell, AppPage.Trash, "10-cop-kutusu");
        await Show(shell, AppPage.Mix, "11-smart-mix");
        await Show(shell, AppPage.Statistics, "12-istatistik");
        await Show(shell, AppPage.Videos, "13-videolar");
        await Show(shell, AppPage.Settings, "14-ayarlar");

        foreach (var (color, name) in ((string, string)[])[("#8B6CF0", "mor"), ("#E0559A", "pembe"), ("#338CED", "mavi"), ("#F47230", "turuncu")])
        {
            var appearance = shell.ViewModel.Settings.Appearance;
            appearance.Swatch = appearance.Swatches.Single(swatch => swatch.Color == color);
            await Show(shell, AppPage.Home, $"15-renk-{name}");
        }

        shell.ViewModel.Settings.Appearance.Swatch = shell.ViewModel.Settings.Appearance.Swatches.Single(swatch => swatch.Color == AccentColors.Default);
        shell.ViewModel.Settings.Theme = ThemeMode.Light;
        await Show(shell, AppPage.Library, "16-acik-tema");
        shell.ViewModel.Settings.Theme = ThemeMode.Dark;

        await Show(shell, AppPage.Home, "17-ana-ekran-tekrar");
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.Settle();
        shell.Click("FullScreenQueue");
        shell.Click("FullScreenLyrics");
        shell.Player.SeekCommand.Execute(20.5);
        shell.Player.Lyrics.Follow();
        shell.Window.MouseMove(new Avalonia.Point(640, 300), Avalonia.Input.RawInputModifiers.None);
        Avalonia.Controls.ToolTip.SetIsOpen(shell.Find<Avalonia.Controls.Button>("FullScreenLyrics"), false);
        await Wait(shell);
        shell.Capture("18-tam-ekran");
    }

    private static void Resize(ShellFixture shell)
    {
        shell.Window.Width = 1280;
        shell.Window.Height = 800;
        shell.Settle();
    }

    private static async Task Show(ShellFixture shell, AppPage page, string name)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(page);
        await Wait(shell);
        shell.Capture(name);
    }

    private static async Task Wait(ShellFixture shell)
    {
        for (var frame = 0; frame < 25; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }
    }
}
