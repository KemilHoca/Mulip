using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Arama, dinleme geçmişi ve istatistik ekranları.</summary>
public sealed class ListeningUiTests
{
    [AvaloniaFact]
    public async Task One_box_searches_every_kind_and_remembers_the_query()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.KeyPress(Key.F, RawInputModifiers.Control, PhysicalKey.F, null);
        await shell.WaitAsync(() => shell.ViewModel.CurrentPage is SearchViewModel);
        await shell.WaitAsync(() => shell.Find<TextBox>("SearchBox").IsFocused);
        Assert.Contains("Ne dinlemek istersiniz?", shell.VisibleTexts());

        // Türkçe harf ve büyük-küçük harf önemli değildir.
        shell.Window.KeyTextInput("gece yolu");
        await shell.WaitAsync(() => shell.ViewModel.Search is { HasSongs: true, IsSearching: false });
        Assert.Equal(2, shell.ViewModel.Search.List.Songs.Count);
        Assert.Contains("Şarkılar (2)", shell.VisibleTexts());
        shell.Capture("10-arama");

        shell.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Assert.Equal(["gece yolu"], shell.Store.Saved!.RecentSearches);

        // Söz eşleşmesi etiketlenir ve tıklanınca şarkı çalar.
        shell.ViewModel.Search.Text = "ince bir isik";
        await shell.WaitAsync(() => shell.ViewModel.Search.Lyrics.Count == 1);
        Assert.Contains("Şarkı sözü eşleşmesi", shell.VisibleTexts());
        Assert.Contains("Pencerede ince bir ışık", shell.VisibleTexts());
        shell.Capture("10-arama-soz");
        shell.Click(shell.Find<ItemsControl>("SearchLyrics").GetVisualDescendants().OfType<Button>().Single());
        await shell.WaitAsync(() => shell.Player.Song?.Title == "İlk Işık");

        shell.ViewModel.Search.Text = "olmayan";
        await shell.WaitAsync(() => shell.ViewModel.Search.HasNoResults);
        shell.Capture("10-arama-bos");
        shell.Click("SearchImport");
        Assert.IsType<ImportViewModel>(shell.ViewModel.CurrentPage);

        shell.ViewModel.OpenSearchCommand.Execute(null);
        shell.ViewModel.Search.ClearTextCommand.Execute(null);
        await shell.WaitAsync(() => shell.ViewModel.Search.ShowsRecent);
        Assert.Equal("ince bir isik", shell.ViewModel.Search.Recent[0]);
        shell.Capture("10-arama-son");
    }

    [AvaloniaFact]
    public async Task Filters_narrow_the_search()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.OpenSearchCommand.Execute(null);
        shell.ViewModel.Search.Text = "ku";
        await shell.WaitAsync(() => shell.ViewModel.Search.Artists.Count == 2);
        shell.Capture("10-arama-genel");
        shell.ViewModel.Search.FilterIndex = 1;
        Assert.Empty(shell.ViewModel.Search.Artists);
        shell.ViewModel.Search.FilterIndex = 2;
        Assert.False(shell.ViewModel.Search.HasSongs);
        Assert.Equal(2, shell.ViewModel.Search.Artists.Count);
    }

    /// <summary>Raftaki yatay kaydırma çubuğu kartların altındaki boşlukta durur, yazıyı örtmez (özellik turu 2, 16. madde).</summary>
    [AvaloniaFact]
    public async Task Shelf_scroll_bar_does_not_cover_the_cards()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Width = 900;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Home);
        shell.Settle();
        var bars = shell.Window.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.ScrollBar>()
            .Where(bar => bar is { Orientation: Avalonia.Layout.Orientation.Horizontal, Name: "PART_HorizontalScrollBar" } && bar.IsEffectivelyVisible
                && bar.FindAncestorOfType<ListBox>() is not null && bar.Maximum > 0).ToList();
        Assert.NotEmpty(bars);
        foreach (var bar in bars)
        {
            var list = bar.FindAncestorOfType<ListBox>()!;
            var bottom = list.GetVisualDescendants().OfType<ListBoxItem>().Max(item => item.TranslatePoint(new Point(0, item.Bounds.Height), list)!.Value.Y);
            Assert.True(bar.TranslatePoint(default, list)!.Value.Y >= bottom - 0.5, $"Çubuk {bar.TranslatePoint(default, list)!.Value.Y}, kart altı {bottom}");
        }

        shell.Capture("ana-ekran-raf");
    }

    [AvaloniaFact]
    public async Task Statistics_show_the_sample_history_and_the_board_can_be_changed()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 1500;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        var page = shell.ViewModel.Statistics;
        Assert.False(page.IsEmpty);
        Assert.Contains("Her gün 30 dakika", shell.VisibleTexts());
        Assert.True(shell.Find<TextBlock>("SampleNote").IsVisible);
        shell.Capture("10-istatistik");

        page.SelectedPeriod = page.Periods.First(choice => choice.Value == Application.Listening.StatisticsPeriod.Year);
        page.ComparesPrevious = true;
        shell.Capture("10-istatistik-yil");
        // Ocak'ın ilk günlerinde "bu yıl" birkaç dinlemeden ibarettir ve sıralama boş kalabilir (02.01.2027, GitHub).
        page.SelectedPeriod = page.Periods.First(choice => choice.Value == Application.Listening.StatisticsPeriod.All);

        Assert.Equal(6, page.Cards.Count);
        await page.Cards[0].RemoveCommand.ExecuteAsync(null);
        await page.Cards[0].MoveCommand.ExecuteAsync("down");
        Assert.Equal(["Artists", "Songs", "Genres", "Albums", "HourOfDay"], page.Cards.Select(card => card.Panel.Subject));
        page.Cards[0].SelectedChart = page.Cards[0].Charts.First(choice => choice.Value == ChartKind.Donut);
        page.Cards[1].ToggleTableCommand.Execute(null);
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shell.Capture("10-istatistik-pano");

        // Arka plandaki yenileme tablo görünümünü bozmaz.
        await shell.Service.SetFavoriteAsync(Core.Library.LibraryEntity.Song, [shell.Service.Current.Songs[5].Id], isFavorite: true);
        Assert.True(page.Cards[1].ShowsTable);

        // Grafik klavyeyle gezilir.
        var chart = shell.Window.GetVisualDescendants().OfType<ChartView>().First(item => item.IsEffectivelyVisible);
        chart.Focus();
        shell.Window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
        Assert.Equal(0, chart.SelectedIndex);

        // Grafiğin dışına tıklamak seçimi kaldırır; ayrıntı kutusu ekranda takılı kalmaz.
        shell.Window.MouseDown(new Point(5, 5), MouseButton.Left);
        shell.Window.MouseUp(new Point(5, 5), MouseButton.Left);
        Assert.Equal(-1, chart.SelectedIndex);

        shell.Click("ResetBoard");
        Assert.Equal(6, page.Cards.Count);

        // Sıralamadaki öğe tıklanınca açılır; grafiğin çevresinde çerçeve çıkmaz (özellik turu 2, 9. madde).
        var artist = Press("Artists", 1);
        Assert.Equal($"{AppPage.Artist}/{artist.Id}", shell.ViewModel.PageKey);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);

        // Şarkı kartı tablo görünümünde kaldı: satır da grafik gibi açılır.
        shell.Settle();
        // Örnek geçmiş bugünün tarihine göre kurulur; sıralama günden güne değişir. Dosyası olan bir şarkı seçilir.
        var rows = shell.Window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible && button.CommandParameter is ChartPoint).ToList();
        var row = rows.Skip(1).First(button => shell.Library.Songs.Any(song => song.CanPlay && song.Id == ((ChartPoint)button.CommandParameter!).Id));
        row.BringIntoView();
        shell.Click(row);
        Assert.Equal(((ChartPoint)row.CommandParameter!).Id, shell.Player.Song?.Id);
        page.Cards.Single(card => card.Panel.Subject == "Songs").ShowsTable = false;
        // Grafikte de dosyası olan ilk şarkıya basılır (24.12.2026'da birinci sıradakinin dosyası yoktu).
        var first = page.Cards.Single(card => card.Panel.Subject == "Songs").Data!.Points.ToList()
            .FindIndex(point => shell.Library.Songs.Any(song => song.CanPlay && song.Id == point.Id));
        var song = Press("Songs", first);
        Assert.Equal(song.Id, shell.Player.Song?.Id);
        Assert.Same(page, shell.ViewModel.CurrentPage);
        var genre = Press("Genres", 0);
        Assert.Same(shell.Library, shell.ViewModel.CurrentPage);
        Assert.Equal(genre.Id, shell.Library.SelectedGenre?.Value);
        Assert.NotEmpty(shell.Library.Songs);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        shell.Settle();

        ChartPoint Press(string subject, int row)
        {
            shell.Settle();
            var target = shell.Window.GetVisualDescendants().OfType<ChartView>().Single(item =>
                item.IsEffectivelyVisible && (item.DataContext as StatisticsCardViewModel)?.Panel.Subject == subject);
            target.BringIntoView();
            shell.Settle();
            // Halkanın sağındaki adlar 28 piksel aralıklıdır; çubuklar yüksekliği eşit paylaşır.
            var (count, height) = (target.Data!.Points.Count, target.Bounds.Height);
            var y = target.Kind == ChartKind.Donut
                ? ((height - (Math.Min(count, 6) * 28)) / 2) + ((row + 0.5) * 28)
                : height / count * (row + 0.5);
            var spot = target.TranslatePoint(new Point(target.Bounds.Width * 0.9, y), shell.Window)!.Value;
            shell.Window.MouseMove(spot);
            shell.Window.MouseDown(spot, MouseButton.Left);
            Assert.DoesNotContain(":focus-visible", target.Classes);
            var point = target.Data.Points[row];
            shell.Window.MouseUp(spot, MouseButton.Left);
            shell.Settle();
            return point;
        }

        shell.Click("OpenYear");
        Assert.IsType<YearSummaryViewModel>(shell.Dialogs.Current);
        shell.Capture("10-yil-ozeti");
        shell.Click("CloseYear");
    }

    [AvaloniaFact]
    public async Task A_goal_can_be_added()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        shell.Click("AddGoal");
        var form = Assert.IsType<GoalFormViewModel>(shell.Dialogs.Current);
        form.Target = "0";
        shell.Click("SaveGoal");
        Assert.NotNull(form.Error);
        form.Target = "45";
        shell.Capture("10-hedef");
        shell.Click("SaveGoal");
        await shell.WaitAsync(() => shell.ViewModel.Statistics.Goals.Count == 3);
        Assert.Contains("Her gün 45 dakika", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task History_is_grouped_by_day_and_deletion_can_be_undone()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        shell.Click("OpenHistory");
        var page = Assert.IsType<HistoryViewModel>(shell.ViewModel.CurrentPage);
        Assert.IsType<HistoryDay>(page.Items[0]);
        shell.Capture("10-gecmis");

        var all = page.Items.OfType<HistoryRow>().Count();
        page.SelectedArtist = page.Artists.First(choice => choice.Label == "Sessiz Harita");
        Assert.All(page.Items.OfType<HistoryRow>(), row => Assert.Equal("Sessiz Harita", row.Artist.Text));
        page.ClearFiltersCommand.Execute(null);

        var list = shell.Find<ListBox>("HistoryList");
        list.Selection.Select(1);
        Assert.True(page.HasSelection);
        shell.Click("DeleteSelectedHistory");
        await shell.WaitAsync(() => page.Items.OfType<HistoryRow>().Count() == all - 1 && shell.ViewModel.Notifications.Current is { CanUndo: true });
        shell.Click("UndoLast");
        await shell.WaitAsync(() => page.Items.OfType<HistoryRow>().Count() == all);

        shell.Click("DeleteAllHistory");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => page.IsEmpty);
        Assert.Equal(12, shell.Service.Current.Songs.Count);

        // Mesaj kapandıktan sonra da Ctrl+Z geri alır, Ctrl+Y yineler (23.12.2026).
        await shell.WaitAsync(() => shell.ViewModel.Notifications.Current is { CanUndo: true });
        shell.ViewModel.Notifications.Dismiss();
        Assert.Equal(ShortcutText.For("Geri al: geçmişten silme (Ctrl+Z)", OperatingSystem.IsMacOS()), shell.ViewModel.UndoText);
        shell.Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        await shell.WaitAsync(() => page.Items.OfType<HistoryRow>().Count() == all && shell.ViewModel.RedoCommand.CanExecute(null));
        shell.Window.KeyPressQwerty(PhysicalKey.Y, RawInputModifiers.Control);
        await shell.WaitAsync(() => page.IsEmpty && shell.ViewModel.UndoCommand.CanExecute(null));
        shell.Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        await shell.WaitAsync(() => page.Items.OfType<HistoryRow>().Count() == all);
    }

    [AvaloniaFact]
    public async Task Shuffle_button_has_three_states_and_the_mix_explains_itself()
    {
        using var shell = await ShellFixture.OpenAsync();
        var button = shell.Find<Button>("Shuffle");
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(song => song.CanPlay));
        shell.Click(button);
        Assert.Equal("Karıştırma açık: rastgele", ToolTip.GetTip(button));
        shell.Click(button);
        Assert.Equal("Smart Mix açık: dinleme alışkanlığınıza göre", ToolTip.GetTip(button));
        shell.OpenQueue();
        Assert.Contains(shell.Player.Queue, row => row.Reason is not null);
        shell.Capture("10-smart-kuyruk");
        var playing = shell.Player.Song!.Id;
        shell.Click("RebuildMix");
        Assert.Equal(playing, shell.Player.Song.Id);
        shell.Click(button);
        Assert.Equal("Karıştırma kapalı", ToolTip.GetTip(button));
        Assert.All(shell.Player.Queue, row => Assert.Null(row.Reason));
    }

    [AvaloniaFact]
    public async Task Genre_relations_are_edited_on_the_graph()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 1100;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Mix);
        var page = shell.ViewModel.Mix;
        Assert.True(page.HasGenres);
        shell.Capture("10-smart-mix");

        // Bir şarkının dinlemeleri silinince o şarkı öneri olur; gizlenen öneri ve silinen dinlemeler Ctrl+Z ile sırayla geri gelir.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        shell.Click("OpenHistory");
        var history = Assert.IsType<HistoryViewModel>(shell.ViewModel.CurrentPage);
        var rows = history.Items.OfType<HistoryRow>().ToList();
        history.Selected = [.. rows.Where(row => row.SongId == rows.First(item => item.CanPlay).SongId)];
        await history.DeleteSelectedCommand.ExecuteAsync(null);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Mix);
        await shell.WaitAsync(() => page.Suggestions.Count > 0);
        var hidden = page.Suggestions[0];
        await page.HideSuggestionCommand.ExecuteAsync(hidden);
        Assert.DoesNotContain(page.Suggestions, row => row.Song.Id == hidden.Song.Id);
        await shell.ViewModel.UndoCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => page.Suggestions.Any(row => row.Song.Id == hidden.Song.Id));
        await shell.ViewModel.UndoCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => page.Suggestions.Count == 0);

        var graph = shell.Find<GenreGraphView>("GenreGraph");
        graph.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        var other = page.Graph!.Nodes.ToList().FindIndex(node => node.Id != page.Graph.SelectedId);
        var point = graph.TranslatePoint(graph.At(other), shell.Window)!.Value;
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.MouseUp(point, MouseButton.Left);
        Assert.Equal(page.Graph.Nodes[other].Id, page.SelectedGenre!.Value);

        // Elle verilen bağ kaydedilir ve tek tuşla geri döner.
        var link = page.Links[0];
        link.Strength = 95;
        await shell.WaitAsync(() => page.Graph!.Lines.Any(line => line.IsManual && Math.Abs(line.Strength - 0.95) < 0.001));
        Assert.True(link.IsManual);
        shell.Capture("10-tur-iliskileri");
        await link.ResetCommand.ExecuteAsync(null);
        Assert.False(link.IsManual);

        page.IsSelectedExcluded = true;
        await shell.WaitAsync(() => page.Graph!.Nodes[other].IsExcluded);
        shell.Click("ResetMix");
        await shell.WaitAsync(() => !page.Graph!.Nodes[other].IsExcluded);
        shell.Click("UndoLast");
        await shell.WaitAsync(() => page.Graph!.Nodes[other].IsExcluded);
        await shell.ViewModel.RedoCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => !page.Graph!.Nodes[other].IsExcluded);
        await shell.ViewModel.UndoCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => page.Graph!.Nodes[other].IsExcluded);

        shell.Click("StartMix");
        await shell.WaitAsync(() => shell.Player.IsSmart);
        Assert.True(shell.Player.HasSong);
    }

    [AvaloniaFact]
    public async Task Selected_first_shelf_tile_is_not_cut_at_the_left()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        var list = shell.Window.GetVisualDescendants().OfType<ListBox>().First(box => box.Name == "SongList" && box.IsEffectivelyVisible);
        var tile = (ListBoxItem)list.ContainerFromIndex(0)!;
        shell.Click(tile);
        shell.Settle();
        Assert.True(tile.IsSelected);

        // Kartın zemini sayfa kenarına taşar; arada kırpan hiçbir öğe kartın solundan başlamamalı.
        var left = tile.TranslatePoint(default, shell.Window)!.Value.X;
        var page = list.GetVisualAncestors().OfType<ScrollViewer>().Last();
        Assert.All(
            tile.GetVisualAncestors().TakeWhile(visual => visual != page).Where(visual => visual.ClipToBounds),
            visual => Assert.True(visual.TranslatePoint(default, shell.Window)!.Value.X <= left, $"{visual.GetType().Name} kartı kesiyor."));
    }

    [AvaloniaFact]
    public async Task Home_is_the_first_page_and_can_be_customized()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        shell.Window.Height = 1300;
        var home = shell.ViewModel.Home;
        Assert.Equal(AppPage.Home, shell.ViewModel.SelectedNavigationItem!.Page);
        Assert.Equal(
            [HomeSection.RecentlyPlayed, HomeSection.FavoriteSongs], home.Shelves.Select(shelf => shelf.Section).Take(2));
        Assert.Contains("12 şarkı", string.Join(' ', shell.VisibleTexts()) + home.CountsText);
        shell.Capture("10-ana-ekran");

        // Son çalınanlarda her şarkı bir kez görünür.
        var recent = home.Shelves[0].List!.Songs;
        Assert.Equal(recent.Count, recent.DistinctBy(song => song.Id).Count());

        home.RunCommand.Execute(home.QuickActions.Single(item => item.Action == QuickAction.PlayFavorites));
        await shell.WaitAsync(() => shell.Player.HasSong);
        Assert.True(home.HasBackdrop);
        home.Shelves[0].ShowAllCommand.Execute(null);
        Assert.IsType<ShelfPageViewModel>(shell.ViewModel.CurrentPage);
        Assert.Contains("Son çalınanlar", shell.VisibleTexts());
        shell.Click("PageBack");
        Assert.IsType<HomeViewModel>(shell.ViewModel.CurrentPage);

        shell.Click("CustomizeHome");
        var settings = Assert.IsType<HomeSettingsViewModel>(shell.Dialogs.Current);
        shell.Capture("10-ana-ekran-duzenle");
        settings.Sections.Single(row => row.Title == "Son çalınanlar").IsVisible = false;
        await settings.Sections.Single(row => row.Title == "Favori sanatçılar").MoveCommand.ExecuteAsync("up");
        settings.ItemsPerShelf = 5;
        settings.BackdropIndex = (int)BackdropStrength.Off;
        shell.Click("CloseHomeSettings");
        Assert.DoesNotContain(home.Shelves, shelf => shelf.Section == HomeSection.RecentlyPlayed);
        Assert.All(home.Shelves.Where(shelf => shelf.HasSongs), shelf => Assert.True(shelf.List!.Songs.Count <= 5));
        Assert.False(home.HasBackdrop);
        Assert.Equal(5, shell.Store.Saved!.Home.ItemsPerShelf);
    }

    [AvaloniaFact]
    public async Task Last_opened_playlist_is_offered_on_home()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        var home = shell.ViewModel.Home;
        Assert.False(home.QuickActions.Single(item => item.Action == QuickAction.LastPlaylist).IsEnabled);
        var playlist = shell.Service.Current.Playlists[0];
        home.Actions.OpenCommand.Execute(home.Actions.ToCard(playlist));
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Home);
        var item = home.QuickActions.Single(item => item.Action == QuickAction.LastPlaylist);
        Assert.Equal(playlist.Name, item.Title);
        home.RunCommand.Execute(item);
        Assert.IsType<CollectionViewModel>(shell.ViewModel.CurrentPage);
    }

    [AvaloniaFact]
    public async Task Played_playlists_appear_on_home_most_recent_first()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        var home = shell.ViewModel.Home;
        Assert.DoesNotContain(home.Shelves, shelf => shelf.Section == HomeSection.RecentPlaylists);

        // Biri liste sayfasından "Çal", öteki kartın oynat düğmesinden.
        var first = shell.Service.Current.Playlists[0];
        var songs = LibraryIndex.Of(shell.Service.Current).TracksOfPlaylist(first.Id).Select(track => track.SongId).ToList();
        Assert.True((await shell.Service.AddPlaylistAsync(new CollectionDraft("İkinci Liste"), songs)).Succeeded);
        var second = shell.Service.Current.Playlists.Single(playlist => playlist.Name == "İkinci Liste");
        home.Actions.OpenCommand.Execute(home.Actions.ToCard(first));
        var page = Assert.IsType<CollectionViewModel>(shell.ViewModel.CurrentPage);
        page.PlayAllCommand.Execute(null);
        await shell.WaitAsync(() => shell.Store.Saved?.Home.RecentPlaylists.Count == 1);
        home.Actions.PlayCommand.Execute(home.Actions.ToCard(second));
        await shell.WaitAsync(() => shell.Store.Saved?.Home.RecentPlaylists.Count == 2);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Home);
        shell.VisibleTexts();
        Assert.Equal([second.Id, first.Id], Shelf().Cards.Select(card => card.Id));
        Assert.Contains("Son dinlenen çalma listeleri", shell.VisibleTexts());

        HomeShelf Shelf() => home.Shelves.Single(shelf => shelf.Section == HomeSection.RecentPlaylists);
    }

    [AvaloniaFact]
    public async Task Pages_are_readable_in_the_light_theme_and_in_english()
    {
        using var shell = await ShellFixture.OpenAsync(
            stored: new(AppPreferences.Default with { Theme = ThemeMode.Light, Language = UiLanguage.English }, Application.Preferences.PreferencesLoadStatus.Loaded),
            page: AppPage.Home);
        shell.Window.Height = 1100;
        shell.Capture("10-acik-ana-ekran");
        foreach (var page in (AppPage[])[AppPage.Statistics, AppPage.Mix, AppPage.Search])
        {
            shell.ViewModel.SelectedNavigationItem = shell.Page(page);
            shell.Capture($"10-acik-{page}");
        }
    }

    [AvaloniaFact]
    public async Task Artist_album_and_playlist_pages_show_their_own_statistics()
    {
        using var shell = await ShellFixture.OpenAsync();
        var (library, actions) = (shell.Service.Current, shell.Library.List.Actions);
        var song = library.AlbumTracks[0].SongId;
        actions.OpenArtist(song);
        shell.Settle();
        shell.Find<Expander>("DetailStatistics").IsExpanded = true;
        shell.Settle();
        shell.Capture("sanatci-istatistik");
        var statistics = shell.ViewModel.ArtistPage.Statistics;
        Assert.Equal(30, statistics.Data!.Points.Count);
        Assert.InRange(statistics.MostPlayed.Count, 1, 5);
        Assert.InRange(statistics.LastPlayed.Count, 1, 5);

        // Yalnız bu sanatçının birincil veya konuk olduğu şarkılar sayılır.
        var artist = LibraryIndex.Of(library).PrimaryArtistOf(song).Id;
        var own = LibraryIndex.Of(library).SongsOfArtist(artist).Select(item => item.Id).ToHashSet();
        Assert.All(statistics.MostPlayed.Concat(statistics.LastPlayed), item => Assert.Contains(item.Id, own));

        foreach (var (step, count) in new[] { (StatisticsStep.Week, 26), (StatisticsStep.Month, 12), (StatisticsStep.Year, 1) })
        {
            statistics.SelectedStep = statistics.Steps.Single(choice => choice.Value == step);
            Assert.InRange(statistics.Data!.Points.Count, count, count + 1);
            Assert.Equal(step, statistics.SelectedStep!.Value);
        }

        // Şarkı albümden çıkınca albümün istatistiğinden de çıkar.
        actions.OpenAlbum(song);
        shell.Settle();
        var page = shell.ViewModel.CollectionPage;
        page.Statistics.IsExpanded = true;
        var listened = page.Statistics.LastPlayed[0].Id;
        Assert.True((await shell.Service.RemoveFromAlbumAsync([listened])).Succeeded);
        shell.Settle();
        Assert.DoesNotContain(page.Statistics.LastPlayed, item => item.Id == listened);
        Assert.DoesNotContain(page.Statistics.MostPlayed, item => item.Id == listened);
    }

    [AvaloniaFact]
    public async Task Listening_data_is_exported_from_settings()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Window.Height = 1300;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        var settings = shell.ViewModel.Settings.Listening;
        shell.Click("Export");
        await shell.WaitAsync(() => shell.Files.SavedFile is not null);
        var (name, extension, pdf) = shell.Files.SavedFile!.Value;
        Assert.Equal("pdf", extension);
        Assert.StartsWith("Mulip-istatistik-", name, StringComparison.Ordinal);
        Assert.Equal("%PDF"u8.ToArray(), pdf[..4]);
        shell.Capture("10-ayarlar-disa-aktar");

        settings.FormatIndex = 1;
        await settings.ExportCommand.ExecuteAsync(null);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], shell.Files.SavedFile!.Value.Content[..4]);
        if (Environment.GetEnvironmentVariable("MULIP_SCREENSHOT_DIR") is { Length: > 0 } directory)
        {
            await File.WriteAllBytesAsync(Path.Combine(directory, "10-rapor-demo.png"), shell.Files.SavedFile.Value.Content, TestContext.Current.CancellationToken);
        }

        settings.ContentIndex = (int)ExportContent.History;
        Assert.Equal([ExportFormat.Csv, ExportFormat.Json], settings.Formats);
        await settings.ExportCommand.ExecuteAsync(null);
        var text = System.Text.Encoding.UTF8.GetString(shell.Files.SavedFile!.Value.Content);
        Assert.Contains("Uzak İskele", text);
        Assert.Equal("csv", shell.Files.SavedFile.Value.Extension);
    }

    [AvaloniaFact]
    public async Task Statistics_reset_keeps_the_history()
    {
        using var shell = await ShellFixture.OpenAsync();
        var settings = shell.ViewModel.Settings.Listening;
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.Click("ResetStatistics");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => settings.IsReset);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        Assert.True(shell.ViewModel.Statistics.IsEmpty);
        shell.Click("OpenHistory");
        Assert.False(shell.ViewModel.History.IsEmpty);
        settings.RestoreStatisticsCommand.Execute(null);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Statistics);
        Assert.False(shell.ViewModel.Statistics.IsEmpty);
    }

    [AvaloniaFact]
    public async Task Listening_info_is_shown_on_pages_and_songs_are_sorted_by_plays()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.SelectedSort = shell.Library.Sorts.Single(choice => choice.Value == Core.Library.SongSort.Plays);

        // Örnek geçmiş güne göre değişir; ad yerine dinlenme sayılarının sırasına bakılır.
        var sorted = shell.Library.Songs.Select(song => song.Id).ToList();
        var actions = shell.ViewModel.Collections.Actions;
        actions.OpenCommand.Execute(actions.ToCard(shell.Service.Current.Playlists[0]));
        shell.Settle();
        var statistics = shell.ViewModel.CollectionPage.Statistics;
        statistics.IsExpanded = true;
        var plays = statistics.MostPlayed.OrderBy(song => sorted.IndexOf(song.Id)).Select(song => int.Parse(song.Detail.Split(' ')[0])).ToList();
        Assert.True(plays.Count > 1);
        Assert.Equal(plays.OrderDescending(), plays);
        actions.OpenCommand.Execute(actions.ToCard(shell.Service.Current.Albums[0]));
        Assert.Contains(shell.VisibleTexts(), text => text.Contains("son dinleme", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task Large_result_lists_create_only_visible_rows()
    {
        using var shell = await ShellFixture.OpenAsync();
        var sample = shell.Service.Current;
        var artist = sample.SongArtists[0].ArtistId;
        var now = DateTimeOffset.UtcNow;
        var songs = Enumerable.Range(0, 5000).Select(i => sample.Songs[0] with { Id = Guid.NewGuid(), Title = $"Deneme {i}", ArtworkId = null, AddedAt = now.AddSeconds(-i) }).ToList();
        Assert.True((await shell.Service.ReplaceAllAsync(sample with
        {
            Songs = [.. sample.Songs, .. songs],
            SongArtists = [.. sample.SongArtists, .. songs.Select(song => Core.Library.SongArtistRelation.CreatePrimary(song.Id, artist, now))],
        })).Succeeded);

        shell.ViewModel.OpenSearchCommand.Execute(null);
        shell.ViewModel.Search.FilterIndex = 1;
        shell.ViewModel.Search.Text = "deneme";
        await shell.WaitAsync(() => shell.ViewModel.Search.List.Songs.Count == 5000);
        Assert.InRange(shell.Find<SongListView>("SearchSongs").GetVisualDescendants().OfType<ListBoxItem>().Count(), 5, 60);
    }
}
