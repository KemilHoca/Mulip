using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Animation;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media;
using Mulip.Core.Preferences;
using Avalonia.Threading;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>
/// Hareket ve fare etkileşimleri: orta tuşla otomatik kaydırma (4. madde), sürüklerken satırların yer açması (14. madde),
/// sayfa ve menü geçişleri (5. madde).
/// </summary>
public sealed class InteractionUiTests
{
    [AvaloniaFact]
    public async Task Middle_click_scrolls_until_the_next_click()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 520;
        shell.Settle();
        var scroller = SongScroller(shell);
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height, "Liste kayabilecek kadar uzun olmalı.");
        var start = scroller.TranslatePoint(new Point(scroller.Bounds.Width / 2, 20), shell.Window)!.Value;

        // Tıkla-bırak: kaydırma sürer; fare aşağıdaysa sayfa aşağı kayar.
        shell.Window.MouseDown(start, MouseButton.Middle);
        shell.Window.MouseUp(start, MouseButton.Middle);
        Assert.True(shell.Window.AutoScroll.IsActive);
        shell.Window.MouseMove(start + new Point(0, 120));
        await RunFramesAsync(shell);
        var moved = scroller.Offset.Y;
        Assert.True(moved > 0, $"Kaydırma olmadı: {moved}");

        // Herhangi bir tıklama durdurur ve altındaki öğeye ulaşmaz.
        shell.Window.MouseDown(start + new Point(0, 120), MouseButton.Left);
        shell.Window.MouseUp(start + new Point(0, 120), MouseButton.Left);
        Assert.False(shell.Window.AutoScroll.IsActive);
        Assert.Null(shell.Library.SelectedSong);
        var stopped = scroller.Offset.Y;
        await RunFramesAsync(shell);
        Assert.Equal(stopped, scroller.Offset.Y);

        // Basılı tutup sürükleyince tuş bırakılınca durur; yukarı sürüklemek yukarı kaydırır.
        shell.Window.MouseDown(start + new Point(0, 100), MouseButton.Middle);
        shell.Window.MouseMove(start + new Point(0, 0));
        await RunFramesAsync(shell);
        Assert.True(scroller.Offset.Y < stopped, $"Yukarı kaymadı: {scroller.Offset.Y}");
        shell.Window.MouseUp(start, MouseButton.Middle);
        Assert.False(shell.Window.AutoScroll.IsActive);
    }

    [AvaloniaFact]
    public async Task Escape_stops_auto_scroll_and_short_pages_do_not_start_it()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 520;
        shell.Settle();
        var scroller = SongScroller(shell);
        var start = scroller.TranslatePoint(new Point(scroller.Bounds.Width / 2, 20), shell.Window)!.Value;
        shell.Window.MouseDown(start, MouseButton.Middle);
        shell.Window.MouseUp(start, MouseButton.Middle);
        Assert.True(shell.Window.AutoScroll.IsActive);
        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.False(shell.Window.AutoScroll.IsActive);

        // Kayamayan alanda orta tuş bir şey yapmaz.
        shell.Window.Height = 2400;
        shell.Settle();
        shell.Window.MouseDown(start, MouseButton.Middle);
        shell.Window.MouseUp(start, MouseButton.Middle);
        Assert.False(shell.Window.AutoScroll.IsActive);
    }

    [AvaloniaFact]
    public async Task Rows_make_room_at_once_when_motion_is_reduced()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], shell.Library.Songs[0].Id);
        shell.Click("QueueToggle");
        var list = shell.Find<ListBox>("QueueList");
        Point Handle(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new(12, 20), shell.Window)!.Value;
        var places = Enumerable.Range(0, 3).Select(index => list.ContainerFromIndex(index)!.Bounds.Top).ToList();

        shell.Window.MouseDown(Handle(2), MouseButton.Left);
        shell.Window.MouseMove(Handle(0));
        shell.Settle();

        // Bekleme olmadan yerlerindedir: kayma anında olur.
        Assert.Equal(places[0], DrawnTop(list, 2), 1);
        Assert.Equal(places[1], DrawnTop(list, 0), 1);
        Assert.Equal(places[2], DrawnTop(list, 1), 1);
        Assert.All(Enumerable.Range(0, 3), index => Assert.Null(list.ContainerFromIndex(index)!.Transitions));
        var moved = shell.Player.Queue[2].Id;
        shell.Window.MouseUp(Handle(0), MouseButton.Left);
        Assert.Equal(moved, shell.Player.Queue[0].Id);

        shell.ViewModel.Settings.ReduceMotion = false;
        await shell.WaitAsync(() => !RowShift.IsMotionReduced(shell.Window));
    }

    [AvaloniaFact]
    public async Task Pages_fade_in_and_reduced_motion_turns_every_transition_off()
    {
        using var shell = await ShellFixture.OpenAsync();
        var host = shell.Find<ContentControl>("PageHost");
        var menus = Avalonia.Application.Current!.Styles.OfType<StyleInclude>()
            .Where(style => style.Source?.ToString().EndsWith("Motion.axaml", StringComparison.Ordinal) == true);
        Assert.Single(menus);

        // Yeni sayfa saydam başlar, 0,2 saniyede belirir.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        Dispatcher.UIThread.RunJobs();
        Assert.True(host.Opacity < 1, $"Geçiş başlamadı: {host.Opacity}");
        for (var frame = 0; frame < 100 && host.Opacity < 1; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }

        Assert.Equal(1, host.Opacity);

        // Hareket azaltma: sayfa doğrudan görünür, menü animasyonu kalkar.
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, host.Opacity);
        Assert.Empty(menus);

        shell.ViewModel.Settings.ReduceMotion = false;
        await shell.WaitAsync(() => menus.Any());
    }

    /// <summary>Yardım balonunun çerçevesi, süzülerek gelen sayfada düğmenin son yerini izler (kayık çerçeve hatası).</summary>
    [AvaloniaFact]
    public async Task Hint_ring_follows_the_control_after_the_page_slides_in()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home, hints: true);
        shell.Click("SkipHint");
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        Dispatcher.UIThread.RunJobs();
        var host = shell.Find<ContentControl>("PageHost");
        for (var frame = 0; frame < 100 && (host.Opacity < 1 || frame < 10); frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }

        var hints = shell.ViewModel.Hints;
        Assert.NotNull(hints.Shown);
        var overlay = shell.Window.GetVisualDescendants().OfType<HintOverlay>().Single();
        var ring = overlay.GetVisualDescendants().OfType<Spotlight>().Single().Target!.Value;
        var target = shell.Window.GetVisualDescendants().OfType<Control>().First(control => control.Name == hints.Target && control.IsEffectivelyVisible);
        var corner = target.TranslatePoint(default, overlay)!.Value;
        Assert.Equal(corner.Y - 4, ring.Y, 1);
        Assert.Equal(corner.X - 4, ring.X, 1);
        shell.Capture("balon-cerceve");
    }

    /// <summary>Çalan şarkının kapağındaki çal düğmesinde üçgen, düğmenin zemininden ayrı renkte kalır (renk hatası).</summary>
    [AvaloniaFact]
    public async Task Play_button_on_the_current_song_keeps_its_own_colour()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], shell.Library.Songs[0].Id);
        await shell.WaitAsync(() => shell.Player.HasSong);
        foreach (var layout in (SongLayout[])[SongLayout.List, SongLayout.Grid])
        {
            shell.Library.SelectedLayout = shell.Library.Layouts.Single(choice => choice.Value == layout);
            shell.Settle();
            var row = shell.Find<ListBox>("SongList").ContainerFromIndex(0)!;
            var button = row.GetVisualDescendants().OfType<Button>()
                .First(item => item.Classes.Contains("tile-play") || item.Classes.Contains("row-play"));
            var triangle = ((ISolidColorBrush)button.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single().Fill!).Color;
            var face = ((ISolidColorBrush)button.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().First().Background!).Color;
            var ground = button.Classes.Contains("row-play") ? Colors.Black : face;
            Assert.True(LyricsTone.Contrast(triangle, ground) >= 3, $"{layout}: {triangle} / {face}");
        }

        shell.Library.SelectedLayout = shell.Library.Layouts.Single(choice => choice.Value == SongLayout.List);
    }

    /// <summary>Tam ekranda sıra düğmesi solda, sözler düğmesi sağdadır; paneller aşağıdan süzülerek gelir.</summary>
    [AvaloniaFact]
    public async Task Full_screen_panels_rise_in_and_buttons_match_their_sides()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], shell.Library.Songs[0].Id);
        await shell.WaitAsync(() => shell.Player.HasSong);
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.Settle();
        var queueButton = shell.Find<Button>("FullScreenQueue");
        var lyricsButton = shell.Find<Button>("FullScreenLyrics");
        Assert.True(queueButton.TranslatePoint(default, shell.Window)!.Value.X < lyricsButton.TranslatePoint(default, shell.Window)!.Value.X);

        foreach (var (button, panel) in ((string, string)[])[("FullScreenQueue", "QueuePanel"), ("FullScreenLyrics", "LyricsPanel")])
        {
            shell.Click(button);
            var control = shell.Find<Control>(panel);
            // Tıklama yardımcısı ekranı ilerlettiği için animasyonun ortası yakalanamaz; geçişin kurulduğu denetlenir.
            Assert.NotNull(control.Transitions);
            Assert.Contains(control.Transitions, transition => transition is TransformOperationsTransition);
            Assert.Contains(control.Transitions, transition => transition is DoubleTransition { Property.Name: "Opacity" });
            for (var frame = 0; frame < 100 && control.Opacity < 1; frame++)
            {
                await Task.Delay(20, TestContext.Current.CancellationToken);
                shell.Settle();
            }

            Assert.Equal(1, control.Opacity);
        }

        shell.Capture("tam-ekran-paneller");
    }

    /// <summary>Satırın çizildiği yer: kaydırılmışsa asıl yerinden farklıdır.</summary>
    internal static double DrawnTop(ListBox list, int index)
    {
        var container = list.ContainerFromIndex(index)!;
        return container.Bounds.Top + (container.RenderTransform?.Value.M32 ?? 0);
    }

    /// <summary>
    /// Kaymanın (0,18 sn) bitmesini, en çok 2 saniye bekler: satırlar <paramref name="places"/> yerlerine varmalı. Eşik, testlerin
    /// karşılaştırma hassasiyetiyle (0,05) aynıdır; son kareden önce durulursa test rastgele kalırdı.
    /// </summary>
    internal static async Task SettleAsync(ShellFixture shell, ListBox list, params (int Index, double Top)[] places)
    {
        for (var frame = 0; frame < 100 && places.Any(place => Math.Abs(DrawnTop(list, place.Index) - place.Top) > 0.05); frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            shell.Settle();
        }
    }

    private static ScrollViewer SongScroller(ShellFixture shell) =>
        shell.Find<ListBox>("SongList").GetVisualDescendants().OfType<ScrollViewer>().First();

    /// <summary>Ekran karelerini gerçek zamanla ilerletir.</summary>
    private static async Task RunFramesAsync(ShellFixture shell)
    {
        for (var frame = 0; frame < 15; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            shell.Settle();
        }
    }
}
