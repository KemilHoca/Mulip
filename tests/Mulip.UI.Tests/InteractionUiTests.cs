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
    public async Task Column_divider_follows_the_mouse_and_changes_only_its_two_neighbours()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Width = 1700;
        (shell.Library.ShowsAlbum, shell.Library.ShowsGenres) = (true, true);
        (shell.Library.ShowsReleaseDate, shell.Library.ShowsAddedAt) = (true, true);
        await shell.WaitAsync(() => shell.Library.List.View is { ShowsAlbum: true, ShowsGenres: true, ShowsReleaseDate: true, ShowsAddedAt: true });
        shell.Settle();
        var header = shell.Find<SongColumnsPanel>("ColumnHeader");
        double X(int column) => header.Dividers.Single(divider => divider.Column == column).X;
        Point At(double x) => header.TranslatePoint(new(x, header.Bounds.Height / 2), shell.Window)!.Value;
        void Drag(int column, double by)
        {
            var from = X(column);
            shell.Window.MouseDown(At(from), MouseButton.Left);
            shell.Window.MouseMove(At(from + (by / 2)));
            shell.Settle();
            shell.Window.MouseMove(At(from + by));
            shell.Settle();
            shell.Window.MouseUp(At(from + by), MouseButton.Left);
            shell.Settle();
        }

        Assert.Equal([1, 2, 3, 4, 5], header.Dividers.Select(divider => divider.Column));
        Assert.Null(header.DividerAt(X(3) + 20));

        // "59 dakika önce" varsayılan genişlikte kesilmeden sığar.
        var ago = shell.Window.GetVisualDescendants().OfType<RelativeTime>().First();
        var longest = new TextBlock { Text = "59 dakika önce", FontFamily = ago.FontFamily, FontSize = ago.FontSize, FontWeight = ago.FontWeight };
        longest.Measure(Size.Infinity);
        Assert.True(longest.DesiredSize.Width <= header.ArrangedWidths[6], $"{longest.DesiredSize.Width} > {header.ArrangedWidths[6]}");

        // Her çizgi: iki yöne de imleçle gider, yalnız iki komşusu değişir, öteki çizgiler, kalpler ve süre yerinde kalır.
        var (heart, duration) = (header.Children[7].Bounds.X, header.Children[8].Bounds.X);
        foreach (var column in new[] { 1, 2, 3, 4, 5 })
        {
            foreach (var by in new[] { -20.0, 15.0 })
            {
                var before = header.ArrangedWidths.ToArray();
                var lines = header.Dividers.ToArray();
                Drag(column, by);
                var right = column + 1;
                for (var index = 0; index < before.Length; index++)
                {
                    var expected = before[index] + (index == column ? by : index == right ? -by : 0);
                    Assert.True(Math.Abs(expected - header.ArrangedWidths[index]) < 0.6, $"çizgi {column}, {by}: sütun {index} {expected} yerine {header.ArrangedWidths[index]}");
                }

                Assert.All(lines, line => Assert.Equal(line.X + (line.Column == column ? by : 0), X(line.Column), 0.6));
                Assert.Equal(heart, header.Children[7].Bounds.X, 0.6);
                Assert.Equal(duration, header.Children[8].Bounds.X, 0.6);
                var row = shell.Window.GetVisualDescendants().OfType<SongColumnsPanel>().First(panel => panel.Classes.Contains("song"));
                Assert.Equal(header.ArrangedWidths, row.ArrangedWidths);
            }
        }

        shell.Capture("sutun-genisligi");
        await shell.WaitAsync(() => shell.Library.List.Actions.ColumnWidths.SequenceEqual(shell.Library.List.ColumnWidths));

        // Sınıra dayanınca durur: ad 100, öteki sütun 48 pikselden dar olmaz; hiçbir sütun kaybolmaz.
        Drag(1, -2000);
        Assert.Equal(100, header.ArrangedWidths[1], 0.6);
        Drag(1, 2000);
        Assert.Equal(48, header.ArrangedWidths[2], 0.6);
        Assert.Equal(5, header.Dividers.Count);
        Assert.Equal(heart, header.Children[7].Bounds.X, 0.6);

        // Pencere daralınca verilen genişlikler küçülür, ad okunur kalır.
        Drag(1, -2000);
        shell.Window.Width = 1500;
        shell.Settle();
        Assert.InRange(header.ArrangedWidths[1], 99, 101);
        Assert.Equal(5, header.Dividers.Count);

        Assert.Equal(header.Bounds.Width, header.Children[8].Bounds.Right, 0.6);

        // Önceden kaydedilmiş süre genişliği yok sayılır; kalpler kaymaz.
        var fixedHeart = header.Children[7].Bounds.X;
        shell.Library.List.ColumnWidths = [0, 0, 150, 150, 0, 0, 0, 0, 200];
        shell.Settle();
        Assert.Equal(fixedHeart, header.Children[7].Bounds.X, 0.6);

        // Çift tıklama bütün sütunları kendiliğinden genişliğe döndürür. Çok yavaş bilgisayarda iki tıklamanın arası sistemin
        // çift tıklama süresini aşabilir (Intel Mac, 30.12.2026); o zaman yeniden tıklanır.
        var middle = At(X(3));
        for (var press = 0; press < 2 || (press < 12 && shell.Library.List.ColumnWidths.Count > 0); press++)
        {
            shell.Window.MouseDown(middle, MouseButton.Left);
            shell.Window.MouseUp(middle, MouseButton.Left);
        }

        shell.Settle();
        Assert.Empty(shell.Library.List.ColumnWidths);
        await shell.WaitAsync(() => shell.Library.List.Actions.ColumnWidths.Count == 0);
    }

    [AvaloniaFact]
    public async Task Page_buttons_keep_their_arrow_in_the_middle()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        shell.VisibleTexts();
        foreach (var name in new[] { "PageForward", "PageBack" })
        {
            var button = shell.Find<Button>(name);
            var arrow = button.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().Single();
            var center = arrow.TranslatePoint(arrow.Data!.Bounds.Center, button)!.Value;
            Assert.Equal(button.Bounds.Width / 2, center.X, 0.6);
            Assert.Equal(button.Bounds.Height / 2, center.Y, 0.6);
            shell.Window.MouseMove(button.TranslatePoint(new(16, 16), shell.Window)!.Value);
        }

        shell.Settle();
        shell.Capture("geri-uzerinde");
    }

    /// <summary>1.1.1, 8. madde: boş yere tıklamak seçimi bırakır; düğme, sağ tık ve oynatıcı çubuğu bırakmaz.</summary>
    [AvaloniaFact]
    public async Task Clicking_an_empty_place_clears_the_selection()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 1600;
        shell.Settle();
        var list = shell.Find<ListBox>("SongList");
        var library = shell.Library;
        void Select()
        {
            library.List.SetSelection(library.Songs.Take(2).Select(song => song.Id));
            list.SelectedIndex = 0;
            list.Selection.Select(1);
            shell.Settle();
            Assert.Equal(2, library.List.Selected.Count);
        }

        void Press(Point place, MouseButton button = MouseButton.Left)
        {
            shell.Window.MouseDown(place, button);
            shell.Window.MouseUp(place, button);
            shell.Settle();
        }

        // Listenin altındaki boşluk.
        Select();
        Press(list.TranslatePoint(new Point(list.Bounds.Width / 2, list.Bounds.Height - 8), shell.Window)!.Value);
        Assert.Empty(library.List.Selected);
        Assert.Empty(list.SelectedItems!);

        // Sayfa başlığı da boş yerdir.
        Select();
        var title = shell.Window.GetVisualDescendants().OfType<TextBlock>().First(text => text.Classes.Contains("h1") && text.IsEffectivelyVisible && !ShellFixture.IsInHiddenHome(text));
        Press(title.TranslatePoint(new Point(4, title.Bounds.Height / 2), shell.Window)!.Value);
        Assert.Empty(library.List.Selected);

        // Oynatıcı çubuğunun boş yeri ve yazı alanı seçimi bırakmaz.
        Select();
        var bar = shell.Window.GetVisualDescendants().OfType<PlayerBar>().Single();
        Press(bar.TranslatePoint(new Point(4, 4), shell.Window)!.Value);
        Assert.Equal(2, library.List.Selected.Count);
        shell.Click(shell.Window.GetVisualDescendants().OfType<TextBox>().First(box => box.IsEffectivelyVisible && !ShellFixture.IsInHiddenHome(box)));
        Assert.Equal(2, library.List.Selected.Count);
    }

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
        var content = Avalonia.Rendering.Composition.ElementComposition.GetElementVisual(scroller.Presenter!.Child!)!;
        Assert.NotNull(content.ImplicitAnimations);

        // Herhangi bir tıklama durdurur ve altındaki öğeye ulaşmaz.
        shell.Window.MouseDown(start + new Point(0, 120), MouseButton.Left);
        shell.Window.MouseUp(start + new Point(0, 120), MouseButton.Left);
        Assert.False(shell.Window.AutoScroll.IsActive);
        Assert.Null(shell.Library.SelectedSong);
        Assert.Null(content.ImplicitAnimations);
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
        shell.OpenQueue();
        var list = shell.Find<ListBox>("QueueList");
        Point Handle(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new(12, 20), shell.Window)!.Value;
        var places = Enumerable.Range(0, 4).Select(index => list.ContainerFromIndex(index)!.Bounds.Top).ToList();

        // Çalan şarkının üstüne bırakmak, onun hemen arkasına koymaktır.
        shell.Window.MouseDown(Handle(3), MouseButton.Left);
        shell.Window.MouseMove(Handle(0));
        shell.Settle();

        // Bekleme olmadan yerlerindedir: kayma anında olur.
        Assert.Equal(places[0], DrawnTop(list, 0), 1);
        Assert.Equal(places[1], DrawnTop(list, 3), 1);
        Assert.Equal(places[2], DrawnTop(list, 1), 1);
        Assert.Equal(places[3], DrawnTop(list, 2), 1);
        Assert.All(Enumerable.Range(0, 4), index => Assert.Null(list.ContainerFromIndex(index)!.Transitions));
        var moved = shell.Player.Queue[3].Id;
        shell.Window.MouseUp(Handle(0), MouseButton.Left);
        Assert.Equal(moved, shell.Player.Queue[1].Id);

        // Sonraki şarkıya geçince de satır beklemeden kaybolur.
        shell.Player.NextCommand.Execute(null);
        shell.Settle();
        Assert.Equal(moved, ((QueueRow)list.Items[0]!).Id);
        Assert.Equal(3, list.ItemCount);

        shell.ViewModel.Settings.ReduceMotion = false;
        await shell.WaitAsync(() => !RowShift.IsMotionReduced(shell.Window));
    }

    [AvaloniaFact]
    public async Task Pages_fade_in_and_reduced_motion_turns_every_transition_off()
    {
        using var shell = await ShellFixture.OpenAsync();
        var host = shell.Find<Panel>("PageHost");
        var menus = Avalonia.Application.Current!.Styles.OfType<StyleInclude>()
            .Where(style => style.Source?.ToString().EndsWith("Motion.axaml", StringComparison.Ordinal) == true);
        Assert.Single(menus);

        // Uygulama açılışındaki sayfa geçişi bitmeden başlanırsa saydamlık zaten sıfırdır ve değişmediği için görülmez.
        for (var frame = 0; frame < 100 && host.Opacity < 1; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }

        Assert.Equal(1, host.Opacity);

        // Geçiş gerçek saatle ilerler; makine meşgulken bakana kadar bitebilir. Bu yüzden görülen en düşük saydamlık izlenir.
        var lowest = 1.0;
        host.PropertyChanged += (_, e) => lowest = e.Property == Visual.OpacityProperty ? Math.Min(lowest, host.Opacity) : lowest;

        // Yeni sayfa saydam başlar, çizilince 0,2 saniyede belirir.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        Dispatcher.UIThread.RunJobs();
        Assert.True(lowest < 1, $"Geçiş başlamadı: {lowest}");
        for (var frame = 0; frame < 100 && host.Opacity < 1; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }

        Assert.Equal(1, host.Opacity);
        Assert.NotNull(host.Transitions);

        // Hareket azaltma: sayfa doğrudan görünür, menü animasyonu kalkar.
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        lowest = 1;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, host.Opacity);
        Assert.Equal(1, lowest);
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
        var host = shell.Find<Panel>("PageHost");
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
        // Kalp karıştırmanın hemen solunda, sıra en soldadır; oynat düğmesi yine tam ortada durur.
        double Centre(string name) => shell.Find<Button>(name) is var item ? item.TranslatePoint(new(item.Bounds.Width / 2, 0), shell.Window)!.Value.X : 0;
        Assert.Equal(shell.Window.Bounds.Width / 2, Centre("FullScreenPlayPause"), 1.0);
        Assert.InRange(Centre("FullScreenShuffle") - Centre("FullScreenFavorite"), 40, 60);
        Assert.InRange(shell.Find<Control>("FullScreenSleep").TranslatePoint(default, shell.Window)!.Value.X - Centre("FullScreenQueue"), 20, 30);

        // Tam ekrandan çıkma düğmesi uyku zamanlayıcısının sağındadır; dar pencerede de kalbe değmez.
        Assert.InRange(Centre("LeaveFullScreen") - Centre("FullScreenQueue"), 80, 96);
        // En dıştaki simgeler sürelerin dış sınırındadır; ses, tekrar ile Canvas simgelerinin tam ortasında durur.
        foreach (var width in new[] { 1240, 760 })
        {
            shell.Window.Width = width;
            shell.Settle();
            shell.Capture($"tam-ekran-dugmeler-{width}");
            (double Left, double Right) Edges(Control item) =>
                (item.TranslatePoint(default, shell.Window)!.Value.X, item.TranslatePoint(new(item.Bounds.Width, 0), shell.Window)!.Value.X);
            (double Left, double Right) Icon(string name) => Edges(shell.Find<Button>(name).GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().First());
            // Simgenin çizilen yeri: çizgi kalınlığı dahil.
            (double Left, double Right) Drawn(string name)
            {
                var path = shell.Find<Button>(name).GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>().First();
                var area = path.RenderedGeometry!.Bounds.Inflate(path.StrokeThickness / 2);
                return (path.TranslatePoint(area.TopLeft, shell.Window)!.Value.X, path.TranslatePoint(area.TopRight, shell.Window)!.Value.X);
            }

            Assert.Equal(Edges(shell.Find<TextBlock>("FullScreenPosition")).Left, Drawn("FullScreenQueue").Left, 1.0);
            Assert.Equal(Edges(shell.Find<TextBlock>("FullScreenDuration")).Right, Drawn("FullScreenLyrics").Right, 1.0);
            Assert.True(Edges(shell.Find<Button>("LeaveFullScreen")).Right <= Edges(shell.Find<Button>("FullScreenFavorite")).Left, $"{width}");
            var slider = Edges(shell.Find<Grid>("FullScreenVolume").Children.OfType<Slider>().Single());
            var (before, after) = (Icon("FullScreenMute").Left - Icon("FullScreenRepeat").Right, Icon("CanvasMenu").Left - slider.Right);
            Assert.True(Math.Abs(before - after) <= 2 && after >= 8 && slider.Right - slider.Left >= 40, $"{width}: {before} / {after}, {slider}");
        }

        shell.Window.Width = 1240;
        shell.Settle();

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

        // Kapanış da hareketlidir: panel içeriğiyle birlikte solar, tıklama almaz, bitince gizlenir.
        foreach (var (button, panel) in ((string, string)[])[("FullScreenQueue", "QueuePanel"), ("FullScreenLyrics", "LyricsPanel")])
        {
            var control = shell.Find<Control>(panel);
            var faded = 1.0;
            var hadContent = true;
            control.PropertyChanged += (_, e) =>
            {
                if (e.Property == Visual.OpacityProperty && control.IsVisible && Presence.IsClosing(control))
                {
                    faded = Math.Min(faded, control.Opacity);
                    hadContent &= control.GetVisualDescendants().Any(child => child is QueueView or LyricsView);
                }
            };
            shell.Find<Button>(button).Command!.Execute(null);
            Assert.True(control.IsVisible);
            Assert.True(Presence.IsClosing(control));
            Assert.False(control.IsHitTestVisible);
            await shell.WaitAsync(() => !control.IsVisible);
            Assert.True(faded < 1, $"{panel}: {faded}");
            Assert.True(hadContent);
            Assert.False(Presence.IsClosing(control));
        }

        Assert.Null(shell.Find<ContentControl>("LyricsPanel").Content);

        // Kapanırken yeniden açılırsa açık kalır; eski kapanış onu sonradan gizlemez.
        var queue = shell.Find<Control>("QueuePanel");
        shell.Player.ToggleFullScreenQueueCommand.Execute(null);
        shell.Player.ToggleFullScreenQueueCommand.Execute(null);
        Assert.True(Presence.IsClosing(queue));
        shell.Player.ToggleFullScreenQueueCommand.Execute(null);
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shell.Settle();
        Assert.True(queue.IsVisible && queue.IsHitTestVisible);
        Assert.Equal(1, queue.Opacity);

        // Tam ekrandan çıkarken görünüm solar; pencere ve düğmeler beklemez.
        var host = shell.Find<ContentControl>("FullScreenHost");
        shell.Player.LeaveFullScreenCommand.Execute(null);
        Assert.False(shell.Player.IsFullScreen);
        Assert.NotEqual(WindowState.FullScreen, shell.Window.WindowState);
        Assert.True(host is { IsVisible: true, IsHitTestVisible: false, Content: not null });
        await shell.WaitAsync(() => !host.IsVisible);
        Assert.Null(host.Content);

        // Hareket azaltma: ikisi de anında.
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.Settle();
        Assert.True(shell.Find<Control>("QueuePanel").IsVisible);
        shell.Player.ToggleFullScreenQueueCommand.Execute(null);
        Assert.False(shell.Find<Control>("QueuePanel").IsVisible);
        shell.Player.LeaveFullScreenCommand.Execute(null);
        Assert.False(host.IsVisible);
    }

    [AvaloniaFact]
    public async Task Side_panel_tabs_slide_from_the_side_of_the_chosen_tab()
    {
        using var shell = await ShellFixture.OpenAsync();
        var tabs = shell.Find<TabControl>("SidePanelTabs");
        var content = tabs.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Single(presenter => presenter.Name == "PART_SelectedContentHost");
        double? start = null;
        content.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.RenderTransformProperty && content.RenderTransform is { } transform)
            {
                start ??= transform.Value.M31;
            }
        };

        // Sağdaki sekme sağdan, soldaki soldan gelir; yukarı aşağı oynamaz.
        foreach (var (index, sign) in ((int, int)[])[(1, 1), (3, 1), (2, -1), (0, -1)])
        {
            start = null;
            tabs.SelectedIndex = index;
            shell.Settle();
            Assert.Equal(sign, Math.Sign(start!.Value));
            await shell.WaitAsync(() => content.Opacity == 1 && content.RenderTransform?.Value.M31 is null or 0);
        }

        // Hareket azaltma: içerik kaymaz.
        start = null;
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        tabs.SelectedIndex = 1;
        shell.Settle();
        Assert.Equal(0, start ?? 0);
        Assert.Equal(1, content.Opacity);
    }

    [AvaloniaFact]
    public async Task Full_screen_favorite_fills_the_heart_and_sends_hearts_up()
    {
        using var shell = await ShellFixture.OpenAsync();
        var songs = shell.Library.Songs;
        var plain = songs.First(row => row is { IsFavorite: false, CanPlay: true }).Id;
        var liked = songs.First(row => row is { IsFavorite: true, CanPlay: true }).Id;
        shell.Library.List.Actions.Play([liked, plain, liked], plain);
        await shell.WaitAsync(() => shell.Player.Song?.Id == plain);
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.Settle();
        var fill = shell.Find<Avalonia.Controls.Shapes.Path>("FavoriteFill");
        var burst = shell.Find<HeartBurst>("FavoriteBurst");
        Assert.Equal(0, fill.Opacity);
        Assert.False(burst.IsFlying);
        Assert.False(burst.IsHitTestVisible);

        // Ekleyince kalpler havalanır, kalbin içi dolar; kalpler sonra kendiliğinden kaybolur. Saat elle ilerler: görüntü hep aynı andır.
        var clock = new ManualClock();
        HeartBurst.Clock = clock;
        using var restored = new RestoredClock();
        await shell.Player.ToggleFavoriteCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Player.Song!.IsFavorite);
        Assert.True(burst.IsFlying);
        clock.Milliseconds = 350;
        shell.Settle();
        Assert.True(burst.IsFlying);
        shell.Capture("favori-kalpleri");
        clock.Milliseconds = 1200;
        await shell.WaitAsync(() => !burst.IsFlying && fill.Opacity == 1);

        // Çıkarmak ve başka bir favori şarkıya geçmek kalp çıkarmaz.
        await shell.Player.ToggleFavoriteCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => !shell.Player.Song!.IsFavorite && fill.Opacity == 0);
        Assert.False(burst.IsFlying);
        shell.Player.NextCommand.Execute(null);
        await shell.WaitAsync(() => shell.Player.Song?.Id == liked);
        Assert.False(burst.IsFlying);

        // Hareket azaltma: kalp hemen dolar, kalpler çıkmaz.
        shell.Player.PreviousCommand.Execute(null);
        await shell.WaitAsync(() => shell.Player.Song?.Id == plain);
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        await shell.Player.ToggleFavoriteCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Player.Song!.IsFavorite);
        Assert.False(burst.IsFlying);
        shell.Settle();
        Assert.Equal(1, fill.Opacity);
    }

    [AvaloniaFact]
    public async Task Player_bar_favorite_fills_the_heart_and_sends_hearts_above_the_bar()
    {
        using var shell = await ShellFixture.OpenAsync();
        var plain = shell.Library.Songs.First(row => row is { IsFavorite: false, CanPlay: true }).Id;
        shell.Library.List.Actions.Play([plain], plain);
        await shell.WaitAsync(() => shell.Player.Song?.Id == plain);
        shell.Settle();
        var clock = new ManualClock();
        HeartBurst.Clock = clock;
        using var restored = new RestoredClock();
        var burst = shell.Find<HeartBurst>("PlayerFavoriteBurst");
        var fill = shell.Find<Avalonia.Controls.Shapes.Path>("PlayerFavoriteFill");
        Assert.Equal(0, fill.Opacity);

        // Fare düğmenin üstünde beklerken açılan ipucu balonu, penceresiz test ortamında sonraki basışı yutar.
        ToolTip.SetServiceEnabled(shell.Find<Button>("PlayerFavorite"), false);
        shell.Click("PlayerFavorite");
        await shell.WaitAsync(() => shell.Player.Song!.IsFavorite && fill.Opacity == 1);
        Assert.True(burst.IsFlying);

        // Kalpler çubuğun üst kenarında kesilmez.
        Assert.DoesNotContain(burst.GetVisualAncestors().TakeWhile(ancestor => ancestor is not ShellView), ancestor => ancestor.ClipToBounds);
        clock.Milliseconds = 450;
        shell.Settle();
        shell.Capture("alt-cubuk-kalpleri");
        clock.Milliseconds = 1200;
        await shell.WaitAsync(() => !burst.IsFlying);

        shell.Click("PlayerFavorite");
        await shell.WaitAsync(() => !shell.Player.Song!.IsFavorite && fill.Opacity == 0);
        Assert.False(burst.IsFlying);
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Milliseconds { get; set; }

        public override long TimestampFrequency => 1000;

        public override long GetTimestamp() => Milliseconds;
    }

    private sealed class RestoredClock : IDisposable
    {
        public void Dispose() => HeartBurst.Clock = TimeProvider.System;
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
