using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Özellik turu 2, grup 3: geri/ileri, tıklanabilir adlar, "nereden çalınıyor" ve kuyruktan kayarak çıkan şarkı.</summary>
public sealed class NavigationUiTests
{
    [Fact]
    public void Back_and_forward_follow_the_visited_pages_like_a_browser()
    {
        var navigation = new NavigationService();
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());
        navigation.StartAt(AppPage.Library);
        Assert.False(navigation.CanGoBack);

        navigation.NavigateTo(AppPage.Albums);
        navigation.OpenDetail(AppPage.Album, first);
        navigation.OpenDetail(AppPage.Artist, second);
        navigation.GoBack();
        navigation.GoBack();
        Assert.Equal((AppPage.Albums, null), (navigation.CurrentPage, navigation.DetailId));
        navigation.GoForward();
        Assert.Equal((AppPage.Album, first), (navigation.CurrentPage, navigation.DetailId));
        navigation.GoForward();
        Assert.Equal((AppPage.Artist, second), (navigation.CurrentPage, navigation.DetailId));
        Assert.False(navigation.CanGoForward);

        // Geri gidip başka sayfa açınca eski ileri yolu silinir.
        navigation.GoBack();
        navigation.NavigateTo(AppPage.Search);
        Assert.False(navigation.CanGoForward);
        navigation.GoBack();
        Assert.Equal(AppPage.Album, navigation.CurrentPage);

        // Silinen albüm iki yönde de bir daha açılmaz.
        navigation.LeaveMissing();
        Assert.Equal(AppPage.Albums, navigation.CurrentPage);
        navigation.GoForward();
        Assert.Equal(AppPage.Search, navigation.CurrentPage);
        navigation.GoBack();
        navigation.GoBack();
        Assert.Equal(AppPage.Library, navigation.CurrentPage);
        navigation.GoBack();
        Assert.Equal(AppPage.Library, navigation.CurrentPage);
    }

    /// <summary>
    /// 1.1.1'de geniş bir stil kuralı, simge çizen Viewbox'lar üzerinden kapanan her sayfayı bellekte tutuyordu; RAM gezindikçe
    /// 1 GB'ı aşıyordu (1.1.2).
    /// </summary>
    [AvaloniaFact]
    public async Task Closed_pages_do_not_stay_in_memory()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = shell.Library.Songs.First(row => row.HasAlbum).Id;
        var navigation = shell.ViewModel;
        List<WeakReference> closed = [];
        for (var round = 0; round < 2; round++)
        {
            foreach (var page in new[] { AppPage.Library, AppPage.Albums, AppPage.Favorites, AppPage.Statistics, AppPage.Settings })
            {
                navigation.SelectedNavigationItem = shell.Page(page);
                shell.Settle();
                Remember();
            }

            shell.Library.List.Actions.OpenArtist(song);
            shell.Settle();
            Remember();
            shell.Library.List.Actions.OpenAlbum(song);
            shell.Settle();
            Remember();
        }

        // Son sayfa ve giriş animasyonu bitsin; kalan parçalar ancak o zaman bırakılır.
        navigation.SelectedNavigationItem = shell.Page(AppPage.About);
        var alive = 0;
        await shell.WaitAsync(() =>
        {
            shell.Settle();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            alive = closed.Count(view => view.IsAlive);
            return alive <= 2;
        });
        Assert.InRange(alive, 0, 2);

        void Remember() => closed.AddRange(shell.Window.GetVisualDescendants().OfType<UserControl>()
            .Where(view => view is LibraryView or SongListView or CardGridView or CollectionView or ArtistView or FavoritesView or StatisticsView or SettingsView
                && !ShellFixture.IsInHiddenHome(view) && closed.All(known => known.Target != view))
            .Select(view => new WeakReference(view)));
    }

    [Fact]
    public void Time_since_adding_is_written_in_words()
    {
        var turkish = new Dictionary<string, string>
        {
            ["Time_AgoNow"] = "Az önce", ["Time_AgoSeconds"] = "{0} saniye önce", ["Time_AgoMinute"] = "{0} dakika önce",
            ["Time_AgoHours"] = "{0} saat önce", ["Time_AgoDays"] = "{0} gün önce",
        };
        string? Text(TimeSpan age) => RelativeTime.Describe(age, key => turkish.GetValueOrDefault(key));

        Assert.Equal("Az önce", Text(TimeSpan.FromMilliseconds(400)));
        Assert.Equal("Az önce", Text(TimeSpan.FromSeconds(-3)));
        Assert.Equal("10 saniye önce", Text(TimeSpan.FromSeconds(10.7)));
        Assert.Equal("1 dakika önce", Text(TimeSpan.FromSeconds(61)));
        Assert.Equal("23 saat önce", Text(TimeSpan.FromHours(23.9)));
        Assert.Equal("6 gün önce", Text(TimeSpan.FromDays(6.9)));

        // Bir haftadan eskiyse süre değil tarih yazılır.
        Assert.Null(Text(TimeSpan.FromDays(7)));
        Assert.Null(Text(TimeSpan.FromDays(400)));
    }

    [AvaloniaFact]
    public async Task Page_buttons_go_back_and_forward_and_detail_pages_have_no_own_back_button()
    {
        using var shell = await ShellFixture.OpenAsync();
        var back = shell.Find<Button>("PageBack");
        var forward = shell.Find<Button>("PageForward");
        Assert.False(forward.IsEffectivelyEnabled);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        shell.VisibleTexts();
        shell.Click(back);
        Assert.Equal(AppPage.Library, Where(shell).Page);
        shell.Click(forward);
        Assert.Equal(AppPage.Albums, Where(shell).Page);
        Assert.False(forward.IsEffectivelyEnabled);
        shell.Capture("sayfa-dugmeleri");

        // Ayrıntı sayfasında başlığın yanındaki eski geri düğmesi yoktur; sol üstteki düğme işini görür.
        var album = shell.Service.Current.Albums[0];
        shell.ViewModel.OpenLink(new(AppPage.Album, album.Id));
        shell.VisibleTexts();
        Assert.DoesNotContain(shell.Window.GetVisualDescendants().OfType<Button>(), button => button.Name is "Back" or "HistoryBack" or "ShelfBack");
        shell.Click(back);
        Assert.Equal(AppPage.Albums, Where(shell).Page);
    }

    [AvaloniaFact]
    public async Task Random_queue_can_be_shuffled_again()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.OpenQueue();
        shell.VisibleTexts();
        Assert.False(shell.Find<Button>("Reshuffle").IsEffectivelyVisible);
        Assert.False(shell.Find<Button>("RebuildMix").IsEffectivelyVisible);

        // Kapalı → rastgele.
        shell.Player.CycleShuffleCommand.Execute(null);
        Assert.Contains("Rastgele sıra", shell.VisibleTexts());
        var playing = shell.Player.Queue[0].Id;
        var before = Order();
        for (var attempt = 0; attempt < 20 && Order().SequenceEqual(before); attempt++)
        {
            shell.Click("Reshuffle");
        }

        Assert.NotEqual(before, Order());
        Assert.Equal(before.Order(), Order().Order());
        Assert.Equal(playing, shell.Player.Queue[0].Id);
        Assert.True(shell.Player.IsPlaying);
        shell.Capture("yeniden-karistir");

        // Rastgele → Smart Mix: aynı yerde "Yeniden oluştur" durur.
        shell.Player.CycleShuffleCommand.Execute(null);
        shell.VisibleTexts();
        Assert.True(shell.Find<Button>("RebuildMix").IsEffectivelyVisible);
        Assert.False(shell.Find<Button>("Reshuffle").IsEffectivelyVisible);

        List<Guid> Order() => [.. shell.Player.Queue.Select(row => row.Id)];
    }

    [AvaloniaFact]
    public async Task Playing_song_shows_a_moving_speaker_on_its_artwork()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = shell.Library.Songs.First(row => row.CanPlay);
        shell.Library.List.PlayRowCommand.Execute(song);
        shell.VisibleTexts();
        var row = Row(shell, song.Id);
        var speaker = row.GetVisualDescendants().OfType<PlayingIndicator>().Single(item => item.IsEffectivelyVisible);
        Assert.True(speaker.IsActive);
        Assert.DoesNotContain(row.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>(), path => path.Classes.Contains("play") && path.IsEffectivelyVisible);
        Assert.Equal(1, row.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("row-play")).Opacity);

        // Dalgalar zamanla değişir.
        var seen = new HashSet<double>();
        for (var frame = 0; frame < 30 && seen.Count < 3; frame++)
        {
            await Task.Delay(30, TestContext.Current.CancellationToken);
            shell.Settle();
            seen.Add(Math.Round(speaker.Waves.Near, 2));
        }

        Assert.True(seen.Count >= 3, string.Join(", ", seen));
        shell.Capture("kapakta-hoparlor");

        // Kapağa basmak duraklatır; hoparlörün yerine oynat üçgeni gelir. Bir daha basınca sürer.
        shell.Click(row.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("row-play")));
        Assert.False(shell.Player.IsPlaying);
        Assert.False(speaker.IsActive);
        Assert.Equal((1, 1), speaker.Waves);
        Assert.True(speaker.IsEffectivelyVisible);
        shell.Settle();
        shell.Capture("kapakta-duraklatma");
        shell.Click(row.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("row-play")));
        Assert.True(shell.Player.IsPlaying);
        Assert.Equal(song.Id, shell.Library.List.CurrentSongId);
        Assert.True(speaker.IsActive);

        // Öteki satırlarda hoparlör yoktur; hareket azaltılınca durgun çizilir.
        Assert.Single(shell.Window.GetVisualDescendants().OfType<PlayingIndicator>(), item => item.IsEffectivelyVisible && item.FindAncestorOfType<ListBox>()?.Name == "SongList");
        shell.ViewModel.Settings.ReduceMotion = true;
        await shell.WaitAsync(() => RowShift.IsMotionReduced(shell.Window));
        Assert.Equal((1, 1), speaker.Waves);
        shell.ViewModel.Settings.ReduceMotion = false;
    }

    [AvaloniaFact]
    public async Task Card_and_page_of_the_playing_list_show_the_moving_speaker()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Playlists);
        shell.VisibleTexts();
        var playlists = shell.ViewModel.Collections;
        var card = playlists.Cards.First(item => item.SongCount > 0);
        Speaker Of(CollectionCard item) => new(shell.Window.GetVisualDescendants().OfType<PlayingIndicator>().Single(indicator => indicator.Source == item.PlaySource && Equals(indicator.DataContext, item)));
        Assert.False(Of(card).Indicator.IsVisible);

        // Kart çalınınca düğmesi hep görünür, üçgen yerine hoparlör hareket eder.
        playlists.Actions.PlayCommand.Execute(card);
        shell.VisibleTexts();
        var speaker = Of(card);
        Assert.True(speaker.Indicator.IsEffectivelyVisible);
        Assert.True(speaker.Indicator.IsActive);
        Assert.Contains("now", speaker.Button.Classes);
        Assert.Equal(1, speaker.Button.Opacity);
        Assert.All(playlists.Cards.Where(item => item != card), item => Assert.False(Of(item).Indicator.IsVisible));
        shell.Capture("kartta-hoparlor");

        // Karttaki düğme şimdi duraklatır ve sürdürür; liste baştan başlamaz.
        var song = shell.Player.Song!.Id;
        shell.Click(speaker.Button);
        Assert.False(shell.Player.IsPlaying);
        Assert.False(speaker.Indicator.IsActive);
        Assert.True(speaker.Indicator.IsVisible);
        shell.Click(speaker.Button);
        Assert.True(shell.Player.IsPlaying);
        Assert.Equal(song, shell.Player.Song!.Id);

        // Listenin kendi sayfasında kapağın köşesinde de durur.
        playlists.Actions.OpenCommand.Execute(card);
        shell.VisibleTexts();
        var badge = shell.Find<Button>("SourcePlaying");
        Assert.True(badge.IsHitTestVisible);
        Assert.Equal(1, badge.Opacity);
        shell.Capture("sayfada-hoparlor");
        shell.Click(badge);
        Assert.False(shell.Player.IsPlaying);

        // Elle eklenen şarkıya geçince liste artık çalmıyor sayılır.
        shell.Library.List.Actions.PlayNext([shell.Library.Songs.First(row => row.CanPlay)]);
        shell.Player.NextCommand.Execute(null);
        shell.VisibleTexts();
        Assert.False(badge.IsHitTestVisible);
        Assert.Equal(0, badge.Opacity);
    }

    private sealed record Speaker(PlayingIndicator Indicator)
    {
        public Button Button => Indicator.FindAncestorOfType<Button>()!;
    }

    [AvaloniaFact]
    public async Task Mouse_side_buttons_and_alt_arrows_go_back_and_forward()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        var point = new Point(shell.Window.Bounds.Width / 2, 200);

        shell.Window.MouseDown(point, MouseButton.XButton1);
        shell.Window.MouseUp(point, MouseButton.XButton1);
        Assert.Same(shell.Page(AppPage.Albums), shell.ViewModel.SelectedNavigationItem);
        shell.Window.MouseDown(point, MouseButton.XButton2);
        shell.Window.MouseUp(point, MouseButton.XButton2);
        Assert.Same(shell.Page(AppPage.Settings), shell.ViewModel.SelectedNavigationItem);

        var modifier = OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Alt;
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowLeft, modifier);
        Assert.Same(shell.Page(AppPage.Albums), shell.ViewModel.SelectedNavigationItem);
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowRight, modifier);
        Assert.Same(shell.Page(AppPage.Settings), shell.ViewModel.SelectedNavigationItem);

        // Tam ekranda geri tuşu önce tam ekrandan çıkar, sayfa değişmez.
        shell.Library.List.Actions.Play([shell.Library.Songs[0].Id], shell.Library.Songs[0].Id);
        shell.Click("EnterFullScreen");
        shell.VisibleTexts();
        shell.Window.MouseDown(point, MouseButton.XButton1);
        Assert.False(shell.Player.IsFullScreen);
        Assert.Same(shell.Page(AppPage.Settings), shell.ViewModel.SelectedNavigationItem);
    }

    [AvaloniaFact]
    public async Task Artist_and_album_names_open_their_pages_everywhere()
    {
        using var shell = await ShellFixture.OpenAsync();
        var data = shell.Service.Current;
        var index = LibraryIndex.Of(data);
        var song = shell.Library.Songs.First(row => row.ArtistLinks.Links.Count > 1);
        var guest = song.ArtistLinks.Links[1];
        await RevealAsync(shell, song.Id);
        shell.Capture("adlara-tiklama");

        // Ctrl ile tıklamak adın üstünde de satırı seçer, sayfa açmaz.
        var artists = Row(shell, song.Id).GetVisualDescendants().OfType<LinkedTextBlock>().First(text => text.Links == song.ArtistLinks);
        var name0 = artists.TranslatePoint(artists.BoundsOf(song.ArtistLinks.Links[0])[0].Center, shell.Window)!.Value;
        shell.Window.MouseDown(name0, MouseButton.Left, RawInputModifiers.Control);
        shell.Window.MouseUp(name0, MouseButton.Left, RawInputModifiers.Control);
        Assert.Equal(AppPage.Library, Where(shell).Page);

        // İkinci ad konuk sanatçıdır ve kendi sayfasını açar.
        ClickLink(shell, Row(shell, song.Id), guest);
        Assert.Equal((AppPage.Artist, guest.Link.Id), Where(shell));
        Assert.Equal(index.Artists[guest.Link.Id].Name, shell.ViewModel.ArtistPage.Card!.Title);

        // Sanatçının sayfasındaki listede albüm adı.
        var withAlbum = shell.ViewModel.ArtistPage.List.Songs.FirstOrDefault(row => row.HasAlbum);
        shell.ViewModel.Go(isForward: false);
        shell.VisibleTexts();
        withAlbum ??= shell.Library.Songs.First(row => row.HasAlbum);
        await RevealAsync(shell, withAlbum.Id);
        ClickLink(shell, Row(shell, withAlbum.Id), withAlbum.AlbumLinks.Links[0]);
        Assert.Equal((AppPage.Album, index.AlbumOf(withAlbum.Id)!.Id), Where(shell));

        // Albümün başlığındaki sanatçı, sonra albüm kartındaki sanatçı: kartın kendisi açılmaz.
        var facts = shell.Find<LinkedTextBlock>("CollectionFacts");
        ClickLink(shell, facts, facts.Links!.Links[0]);
        Assert.Equal(AppPage.Artist, Where(shell).Page);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Albums);
        shell.VisibleTexts();
        var card = shell.Window.GetVisualDescendants().OfType<LinkedTextBlock>().First(text => text.IsEffectivelyVisible && text.DataContext is CollectionCard);
        ClickLink(shell, card, card.Links!.Links[0]);
        Assert.Equal(AppPage.Artist, Where(shell).Page);

        // Tam ekrandaki ad, tam ekrandan çıkıp sayfayı açar.
        shell.Library.List.Actions.Play([withAlbum.Id], withAlbum.Id);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.Click("EnterFullScreen");
        shell.VisibleTexts();
        var name = shell.Find<LinkedTextBlock>("FullScreenArtists");
        ClickLink(shell, name, name.Links!.Links[0]);
        Assert.False(shell.Player.IsFullScreen);
        Assert.Equal(AppPage.Artist, Where(shell).Page);
    }

    [AvaloniaFact]
    public async Task Song_name_opens_the_page_with_its_details_and_plays()
    {
        using var shell = await ShellFixture.OpenAsync();
        var index = LibraryIndex.Of(shell.Service.Current);
        var song = shell.Library.Songs.First(row => row.CanPlay && row.HasAlbum);
        await RevealAsync(shell, song.Id);
        ClickLink(shell, Row(shell, song.Id), song.TitleLink.Links[0]);
        var page = shell.ViewModel.SongPage;
        Assert.Equal((AppPage.Song, song.Id), Where(shell));
        Assert.Same(page, shell.ViewModel.CurrentPage);
        Assert.Equal(AppPage.Library, shell.ViewModel.SelectedNavigationItem!.Page);
        Assert.Equal(song.Title, shell.Find<TextBlock>("SongPageTitle").Text);
        var texts = shell.VisibleTexts();
        Assert.Contains("Dinlenme sayısı", texts);
        Assert.Contains(song.Id.ToString(), texts);
        Assert.Contains(song.Genres, texts);
        Assert.Equal(page.PlaysText, shell.Find<TextBlock>("SongPlays").Text);
        Assert.True(int.Parse(page.PlaysText, System.Globalization.CultureInfo.InvariantCulture) > 0);
        shell.Capture("sarki-sayfasi");

        // Düğme şarkıyı çalar, ikinci basışta duraklatır.
        shell.Click("PlaySongPage");
        await shell.WaitAsync(() => shell.Player.Song?.Id == song.Id && shell.Player.IsPlaying);
        Assert.Equal("Duraklat", page.PlayText);
        shell.Click("PlaySongPage");
        Assert.Equal("Oynat", page.PlayText);

        // Buradaki değişiklik kütüphaneye yazılır ve sayfada hemen görünür.
        var wasFavorite = page.Song!.IsFavorite;
        shell.Click("FavoriteSongPage");
        await shell.WaitAsync(() => page.Song!.IsFavorite != wasFavorite);
        shell.Click("EditSongPage");
        await shell.WaitAsync(() => shell.Dialogs.Current is SongFormViewModel);
        var form = (SongFormViewModel)shell.Dialogs.Current!;
        form.SongTitle = "Yeni Ad";
        await form.SaveCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Find<TextBlock>("SongPageTitle").Text == "Yeni Ad");

        // Başka bir şarkı değişince sayfa yenilenir ama yazılar yeniden kurulmaz; o anki tıklama kaybolmaz.
        var facts = page.Facts;
        var refreshed = 0;
        page.PropertyChanged += (_, e) => refreshed += string.IsNullOrEmpty(e.PropertyName) ? 1 : 0;
        await shell.Service.SetFavoriteAsync(LibraryEntity.Song, [shell.Library.Songs.First(row => row.Id != song.Id && !row.IsFavorite).Id], true);
        await shell.WaitAsync(() => refreshed > 0);
        Assert.Same(facts, page.Facts);

        // Albümün adı albümü açar; geri dönünce şarkının sayfası gelir.
        var album = index.AlbumOf(song.Id)!;
        ClickLink(shell, shell.Find<ItemsControl>("SongFacts"), page.Facts.SelectMany(fact => fact.Value.Links).First(link => link.Link.Page == AppPage.Album));
        Assert.Equal((AppPage.Album, album.Id), Where(shell));
        shell.ViewModel.Go(isForward: false);
        Assert.Equal((AppPage.Song, song.Id), Where(shell));

        // Alt çubuktaki ad da aynı sayfayı açar; silinen şarkının sayfası kapanır.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        shell.Click("OpenPlayingSong");
        Assert.Equal((AppPage.Song, song.Id), Where(shell));
        await shell.Service.MoveToTrashAsync(LibraryEntity.Song, [song.Id]);
        await shell.WaitAsync(() => Where(shell).Page != AppPage.Song);
    }

    [AvaloniaFact]
    public async Task Song_without_an_album_shows_its_own_title_and_opens_its_page()
    {
        using var shell = await ShellFixture.OpenAsync();
        var single = shell.Library.Songs.First(row => !row.HasAlbum);
        Assert.Equal(single.Title, single.AlbumLinks.Text);
        Assert.Equal(new TextLink(AppPage.Song, single.Id), Assert.Single(single.AlbumLinks.Links).Link);
        await RevealAsync(shell, single.Id);
        Assert.Equal(2, Row(shell, single.Id).GetVisualDescendants().OfType<TextBlock>().Count(text => text.IsEffectivelyVisible && text.Text == single.Title));
    }

    [AvaloniaFact]
    public async Task Side_panel_tells_the_source_and_goes_to_the_song_in_it()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Playlists);
        var playlist = shell.Service.Current.Playlists.First(item => item.Name == "Akşam Listesi");
        shell.ViewModel.CollectionPage.Actions.OpenCommand.Execute(shell.ViewModel.CollectionPage.Actions.ToCard(playlist));
        shell.VisibleTexts();
        var list = shell.ViewModel.CollectionPage.List;
        var song = list.Songs.Last(row => row.CanPlay);
        list.PlayRowCommand.Execute(song);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);

        var texts = shell.VisibleTexts();
        Assert.Contains("Nereden çalınıyor", texts);
        Assert.Contains("Akşam Listesi", texts);
        shell.Capture("nereden-calindi");
        shell.Click("OpenSource");
        shell.VisibleTexts();
        Assert.Equal((AppPage.Playlist, playlist.Id), Where(shell));
        Assert.Equal(song.Id, list.SelectedSong!.Id);
        Assert.Null(list.TakeRevealed());
        Assert.True(Row(shell, song.Id).IsEffectivelyVisible);

        // Listede tarih, kütüphaneye değil bu listeye eklenme tarihidir.
        var added = shell.Service.Current.PlaylistTracks.Single(track => track.PlaylistId == playlist.Id && track.SongId == song.Id).AddedAt;
        Assert.Equal(added.ToLocalTime().ToString("g"), song.AddedAt);
        Assert.Contains("Eklendi", shell.VisibleTexts());
        Assert.Contains(Row(shell, song.Id).GetVisualDescendants().OfType<RelativeTime>(), text => text.Text?.EndsWith(" önce", StringComparison.Ordinal) == true);

        // Varsayılan pencerede sütun sıfır genişliğe inip gizlenmez.
        Assert.Contains(
            Row(shell, song.Id).GetVisualDescendants().OfType<TextBlock>(), text => text is RelativeTime && text.Text!.EndsWith(" önce", StringComparison.Ordinal) && text.Bounds.Width > 40);
        shell.Capture("listeye-eklenme");

        // Elle eklenen şarkı bu listeden değildir.
        shell.Library.List.Actions.PlayNext([shell.Library.Songs.First(row => row.CanPlay)]);
        shell.Player.NextCommand.Execute(null);
        Assert.False(shell.Player.HasSource);
        Assert.Contains("Kuyruğa elle eklendi", shell.VisibleTexts());

        // Kütüphanede arama şarkıyı gizliyorsa kaldırılır.
        var target = shell.Library.Songs.First(row => row.CanPlay);
        shell.Library.List.PlayRowCommand.Execute(target);
        shell.Library.SearchText = "böyle bir şarkı yok";
        await shell.WaitAsync(() => shell.Library.Songs.Count == 0);
        shell.Click("OpenSource");
        await shell.WaitAsync(() => shell.Library.SelectedSong?.Id == target.Id);
        Assert.Equal(AppPage.Library, Where(shell).Page);
    }

    [AvaloniaFact]
    public async Task Played_song_slides_out_of_the_queue_and_comes_back()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.OpenQueue();
        shell.VisibleTexts();
        var list = shell.Find<ListBox>("QueueList");
        var rows = shell.Player.Queue.ToList();
        var second = list.ContainerFromIndex(1)!.Bounds.Top;

        // Kayma gerçek saatle ilerler; makine meşgulken bakana kadar yol alır. Bu yüzden satırın çizildiği en alt yer izlenir.
        // Yalnız yeni yerine yerleşmiş satır ölçülür; yoksa henüz taşınmamış satır da eski yerinde görünürdü.
        var first = list.ContainerFromIndex(0)!.Bounds.Top;
        var lowest = double.MinValue;
        list.LayoutUpdated += (_, _) => Track();
        foreach (var container in list.GetRealizedContainers())
        {
            container.PropertyChanged += (_, e) =>
            {
                if (e.Property == Visual.RenderTransformProperty)
                {
                    Track();
                }
            };
        }

        void Track()
        {
            if (list.ItemCount == rows.Count - 1 && list.ContainerFromIndex(0) is { } row && row.Bounds.Top == first)
            {
                lowest = Math.Max(lowest, InteractionUiTests.DrawnTop(list, 0));
            }
        }

        // Giden satırın görüntüsü ve belirmeye başlayan satırlar da aynı nedenle olduğu anda yazılır.
        var left = 0;
        shell.Find<Canvas>("Leaving").Children.CollectionChanged += (_, e) => left += e.NewItems?.Count ?? 0;
        var faded = new HashSet<Guid>();
        using var watch = Visual.OpacityProperty.Changed.AddClassHandler<ListBoxItem>((row, _) =>
        {
            if (row is { Opacity: < 1, DataContext: QueueRow item })
            {
                faded.Add(item.Id);
            }
        });

        shell.Player.NextCommand.Execute(null);
        Assert.Equal(rows.Skip(1), shell.Player.Queue);
        Dispatcher.UIThread.RunJobs();

        // Liste hemen yeni hâlindedir; giden satırın görüntüsü önde sola kayar, öteki satırlar eski yerlerinden yukarı kayar.
        Assert.Equal(rows.Count - 1, list.ItemCount);
        Assert.Equal(1, left);
        Assert.Equal(second, lowest, 0.5);
        Assert.Empty(faded);
        await SettleRowsAsync(shell, list, rows.Count - 1);
        Assert.Same(rows[1], list.Items[0]);
        Assert.True(InteractionUiTests.DrawnTop(list, 0) < second);
        Assert.Empty(shell.Find<Canvas>("Leaving").Children);
        shell.Capture("kuyruk-sonraki");

        // Önceki şarkı geri gelir; soldan kayarak belirir.
        shell.Player.PreviousCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(rows.Count, list.ItemCount);
        Assert.Equal(rows[0].Id, ((QueueRow)list.Items[0]!).Id);
        Assert.Equal([rows[0].Id], faded);
        await SettleRowsAsync(shell, list, rows.Count);
        Assert.Equal(1, list.ContainerFromIndex(0)!.Opacity);

        // Kuyruğa ekleme de aynı hareketledir.
        faded.Clear();
        shell.Library.List.Actions.PlayNext([shell.Library.Songs.Last(row => row.CanPlay)]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(rows.Count + 1, list.ItemCount);
        Assert.Equal([((QueueRow)list.Items[1]!).Id], faded);
        await SettleRowsAsync(shell, list, rows.Count + 1);

        // Art arda geçişte bekleyen hareket bitirilir; hiçbir satır takılı kalmaz.
        shell.Player.NextCommand.Execute(null);
        shell.Player.NextCommand.Execute(null);
        shell.Player.CycleRepeatCommand.Execute(null);
        await SettleRowsAsync(shell, list, rows.Count - 1);
        Assert.Equal(shell.Player.Queue, list.Items.Cast<QueueRow>());
        Assert.Contains("Tekrar açık: çalınan 2 şarkı sıra bitince yeniden gelir.", shell.VisibleTexts());
    }

    /// <summary>Kuyruktan ileride bir şarkı seçilince geçilen satırlar titremeden, tam kayarak gider (22.12.2026, 10. madde).</summary>
    [AvaloniaFact]
    public async Task Choosing_a_later_song_moves_the_rows_up_without_shaking()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.OpenQueue();
        shell.VisibleTexts();
        var list = shell.Find<ListBox>("QueueList");
        var rows = shell.Player.Queue.ToList();
        var chosen = rows[^2];
        var start = InteractionUiTests.DrawnTop(list, rows.Count - 2);

        shell.Player.PlayQueueItemCommand.Execute(chosen);
        Dispatcher.UIThread.RunJobs();
        var leaving = shell.Find<Canvas>("Leaving");
        Assert.Equal(rows.Count - 2, leaving.Children.Count);
        var tops = new List<double> { InteractionUiTests.DrawnTop(list, 0) };
        var farthest = 0.0;
        foreach (var child in leaving.Children)
        {
            child.PropertyChanged += (_, e) => farthest = e.Property == Visual.RenderTransformProperty ? Math.Min(farthest, child.RenderTransform?.Value.M31 ?? 0) : farthest;
        }

        for (var frame = 0; frame < 60 && (leaving.Children.Count > 0 || tops[^1] > 0.5); frame++)
        {
            await Task.Delay(15, TestContext.Current.CancellationToken);
            shell.Settle();
            Assert.Same(chosen, list.Items[0]);
            tops.Add(InteractionUiTests.DrawnTop(list, 0));
            if (frame % 4 == 0)
            {
                shell.Capture($"kuyruk-secim-{frame:00}");
            }
        }

        // Seçilen satır eski yerinden başlar ve hiç geri dönmeden en üste gelir; gidenler panelin dışına kadar kayar.
        Assert.Equal(start, tops[0], 0.5);
        Assert.All(tops.Zip(tops.Skip(1)), step => Assert.True(step.Second <= step.First + 0.01, string.Join(", ", tops)));
        Assert.Equal(0, tops[^1], 0.5);
        Assert.Empty(leaving.Children);
        Assert.True(farthest <= -list.Bounds.Width + 2, $"{farthest}");
    }

    /// <summary>Liste baştayken önceki şarkıya dönülünce o şarkı görünür; aşağı kaydırıldıysa bakılan yer korunur (23.12.2026, 6. madde).</summary>
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Going_back_to_the_previous_song_keeps_the_queue_at_the_top(bool isAtTop)
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.Library.List.SetSelection(shell.Library.Songs.Where(row => row.CanPlay).Select(row => row.Id));
        for (var time = 0; time < 3; time++)
        {
            shell.Library.List.EnqueueCommand.Execute(null);
        }

        shell.OpenQueue();
        shell.VisibleTexts();
        var list = shell.Find<ListBox>("QueueList");
        list.MaxHeight = 200;
        var first = ((QueueRow)list.Items[0]!).Id;
        shell.Player.NextCommand.Execute(null);
        shell.Settle();
        var scroller = Assert.IsType<ScrollViewer>(list.Scroll);
        Assert.True(scroller.Extent.Height > scroller.Viewport.Height + 60, $"Liste kaymıyor: {list.ItemCount} satır, {scroller.Extent} / {scroller.Viewport}");
        scroller.Offset = new Vector(0, isAtTop ? 0 : 60);
        shell.Settle();

        shell.Player.PreviousCommand.Execute(null);
        shell.Settle();
        Assert.Equal(first, ((QueueRow)list.Items[0]!).Id);
        Assert.Equal(isAtTop, scroller.Offset.Y == 0);
    }

    /// <summary>
    /// Ana Ekran bir kez kurulur, başka sayfadayken gizli bekler ve her açılışta baştan başlar (23.12.2026, 9. madde).
    /// </summary>
    [AvaloniaFact]
    public async Task Home_is_kept_and_opens_at_the_top_with_fresh_content()
    {
        using var shell = await ShellFixture.OpenAsync(page: AppPage.Home);
        shell.Settle();
        var home = shell.Window.GetVisualDescendants().OfType<HomeView>().Single();
        var scroller = home.GetVisualDescendants().OfType<ScrollViewer>().First(item => item.Classes.Contains("page"));
        scroller.Offset = new Vector(0, 200);
        shell.Settle();
        Assert.True(scroller.Offset.Y > 0);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.Settle();
        Assert.False(home.IsEffectivelyVisible);
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Home);
        shell.Settle();
        Assert.Same(home, shell.Window.GetVisualDescendants().OfType<HomeView>().Single());
        Assert.True(home.IsEffectivelyVisible);
        Assert.Equal(0, scroller.Offset.Y);

        // Gizliyken duran çalma göstergesi yeniden hareket eder.
        var speaker = home.GetVisualDescendants().OfType<PlayingIndicator>().First(item => item.IsWaving);
        var waves = speaker.Waves;
        await shell.WaitAsync(() => speaker.Waves != waves);

        // Hesap kapanınca sayfa da gider.
        await shell.Host.CloseAsync();
        shell.Settle();
        Assert.Empty(shell.Window.GetVisualDescendants().OfType<HomeView>());
    }

    /// <summary>
    /// Kuyrukta tek tıklama o şarkıya geçirir; farenin bırakılması, sürükleme bitmiş sayılıp hareketi silmemelidir.
    /// Giden satırların görüntüsü de ekran ölçeği %150 iken gerçek boyunda kalmalıdır (22.12.2026, 10. madde).
    /// </summary>
    [AvaloniaFact]
    public async Task One_click_in_the_queue_jumps_to_the_song()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.OpenQueue();
        shell.Window.SetRenderScaling(1.5);
        shell.VisibleTexts();
        var list = shell.Find<ListBox>("QueueList");
        var chosen = shell.Player.Queue[2];
        var point = list.ContainerFromIndex(2)!.TranslatePoint(new(list.Bounds.Width * 0.6, 20), shell.Window)!.Value;

        // İmleç tıklanabileceğini gösterir; çalan şarkının satırında göstermez.
        Grid RowOf(int index) => list.ContainerFromIndex(index)!.GetVisualDescendants().OfType<Grid>().First();
        Assert.NotNull(RowOf(2).Cursor);
        Assert.Null(RowOf(0).Cursor);

        var pictures = new List<Image>();
        shell.Find<Canvas>("Leaving").Children.CollectionChanged += (_, e) => pictures.AddRange(e.NewItems?.OfType<Image>() ?? []);
        shell.Window.MouseDown(point, MouseButton.Left);
        Assert.NotEqual(chosen.Id, shell.Player.Queue[0].Id);
        shell.Window.MouseUp(point, MouseButton.Left);
        Assert.Equal(chosen.Id, shell.Player.Queue[0].Id);
        Assert.Equal(2, pictures.Count);
        Assert.All(pictures, row => Assert.Equal(list.Bounds.Width * 1.5, ((Bitmap)row.Source!).PixelSize.Width, 1.0));
        Assert.All(pictures, row => Assert.Equal(new Vector(96, 96), ((Bitmap)row.Source!).Dpi));

        // Sürükleme sonu satırların geçişini kaldırırdı.
        Assert.Same(chosen, list.Items[0]);
        Assert.NotNull(list.ContainerFromIndex(0)!.Transitions);

        // Alışkanlıkla yapılan ikinci tıklama, imlecin altına kayan başka şarkıya geçirmez.
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.MouseUp(point, MouseButton.Left);
        Assert.Equal(chosen.Id, shell.Player.Queue[0].Id);
    }

    /// <summary>
    /// Sayfa oynatıcıya kadar iner; altında boş bir şerit kalmaz (22.12.2026). Bildirim önünde yüzer, sayfayı daraltmaz.
    /// </summary>
    [AvaloniaFact]
    public async Task Pages_reach_the_player_bar()
    {
        using var shell = await ShellFixture.OpenAsync();
        var bar = shell.Find<PlayerBar>("PlayerBar");
        var song = shell.Service.Current.AlbumTracks[0].SongId;
        var actions = shell.Library.List.Actions;
        List<(string Name, Action Open)> pages =
        [
            .. shell.ViewModel.NavigationItems.Select(item => ($"{item.Page}", (Action)(() => shell.ViewModel.SelectedNavigationItem = shell.Page(item.Page)))),
            ("Sanatçı", () => actions.OpenArtist(song)),
            ("Albüm", () => actions.OpenAlbum(song)),
            ("Şarkı", () => actions.OpenSong(song)),
            ("Geçmiş", () => shell.ViewModel.Statistics.OpenHistoryCommand.Execute(null)),
        ];
        foreach (var (name, open) in pages)
        {
            open();
            shell.VisibleTexts();
            Assert.InRange(Gap(), 0, 20);
            foreach (var scroller in shell.Find<Panel>("PageHost").GetVisualDescendants().OfType<ScrollViewer>().Where(item => item.IsEffectivelyVisible))
            {
                scroller.ScrollToEnd();
            }

            shell.VisibleTexts();
            shell.Capture($"sayfa-sonu-{name}");
            shell.ViewModel.Notifications.ShowInfo("Şarkı favorilere eklendi.");
            shell.VisibleTexts();
            Assert.InRange(Gap(), 0, 20);
            var toast = shell.Find<NotificationToast>("Toast");
            await shell.WaitAsync(() => toast.IsVisible && toast.Opacity == 1);

            // Pencerenin ortasında, oynatıcının hemen üstünde durur; yazısının altındaki sayfa tıklanabilir, kendi düğmesi de çalışır.
            var place = new Rect(toast.TranslatePoint(default, shell.Window)!.Value, toast.Bounds.Size);
            Assert.Equal(shell.Window.Bounds.Width / 2, place.Center.X, 1.0);
            Assert.InRange(bar.TranslatePoint(default, shell.Window)!.Value.Y - place.Bottom, 10, 30);
            Assert.False(IsOnToast(place.Center));
            Assert.True(IsOnToast(new(place.Right - 24, place.Center.Y)));
            bool IsOnToast(Point point) => shell.Window.InputHitTest(point) is Visual hit && toast.IsVisualAncestorOf(hit);
            shell.Capture($"sayfa-sonu-{name}-bildirim");
            shell.ViewModel.Notifications.Dismiss();
        }

        // Sayfa alanı ile oynatıcının üst kenarı arası (oynatıcının iç boşluğu dahil).
        double Gap()
        {
            var host = shell.Find<Panel>("PageHost");
            return bar.TranslatePoint(default, shell.Window)!.Value.Y - host.TranslatePoint(new(0, host.Bounds.Height), shell.Window)!.Value.Y;
        }
    }

    /// <summary>Bilgi ve uyarı 2 saniye görünür, hata kapatılana kadar kalır (22.12.2026).</summary>
    [AvaloniaFact]
    public async Task Notices_stay_for_two_seconds_and_errors_until_closed()
    {
        using var shell = await ShellFixture.OpenAsync();
        var notices = shell.ViewModel.Notifications;
        foreach (var show in new Action<string>[] { notices.ShowInfo, notices.ShowWarning })
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            show("Deneme");
            await shell.WaitAsync(() => notices.Current is null);
            Assert.InRange(watch.Elapsed.TotalSeconds, 1.9, 4);
        }

        notices.ShowError("Deneme");
        await Task.Delay(2500, TestContext.Current.CancellationToken);
        shell.Settle();
        Assert.True(notices.Current?.IsError);
    }

    /// <summary>Sayfa geçişi, sayfa yerleşip çizildikten sonra başlar; yavaş hazırlanan sayfada (Smart Mix) hareket kaybolmaz (23.12.2026).</summary>
    [AvaloniaFact]
    public async Task Page_motion_waits_until_the_page_is_ready()
    {
        using var shell = await ShellFixture.OpenAsync();
        var host = shell.Find<Panel>("PageHost");
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Mix);
        Assert.Equal((0, true), (host.Opacity, host.Transitions is null));
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Assert.True(host.Transitions is null);
        await shell.WaitAsync(() => host.Transitions is not null);
        Assert.True(host.GetVisualDescendants().OfType<MixView>().Single().Bounds.Height > 0);
        await shell.WaitAsync(() => host.Opacity == 1);
    }

    /// <summary>Tam ekranda bildirim içeriğin önünde durur: kapak ve düğmeler yerinden oynamaz, mesaj kayarak gider (22.12.2026).</summary>
    [AvaloniaFact]
    public async Task Full_screen_notice_floats_over_the_content()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.PlayRowCommand.Execute(shell.Library.Songs.First(row => row.CanPlay));
        shell.ViewModel.Notifications.Dismiss();
        shell.Click("EnterFullScreen");
        await shell.WaitAsync(() => shell.Window.GetVisualDescendants().OfType<Viewbox>().Any(box => box.Name == "FrontArtwork" && box.Bounds.Height > 0));
        shell.VisibleTexts();
        var toast = shell.Find<NotificationToast>("FullScreenToast");
        Assert.False(toast.IsVisible);
        Rect Place(string name) => new(shell.Find<Control>(name).TranslatePoint(default, shell.Window)!.Value, shell.Find<Control>(name).Bounds.Size);
        var before = (Place("FrontArtwork"), Place("FullScreenPlayPause"));

        // Geçiş kısa olduğu için bir anına bakılmaz; ara değerler baştan sona toplanır.
        var (faded, texts) = (new List<double>(), new List<string?>());
        toast.PropertyChanged += (_, e) =>
        {
            if (e.Property == Visual.OpacityProperty && toast.Opacity is > 0 and < 1)
            {
                faded.Add(toast.Opacity);
                texts.Add(toast.Shown?.Text);
            }
        };
        shell.ViewModel.Notifications.ShowInfo("Şarkı favorilere eklendi.");
        await shell.WaitAsync(() => toast.IsVisible && toast.Opacity == 1);
        Assert.NotEmpty(faded);
        Assert.Equal(before, (Place("FrontArtwork"), Place("FullScreenPlayPause")));
        Assert.True(toast.TranslatePoint(new(0, toast.Bounds.Height), shell.Window)!.Value.Y <= before.Item1.Top + 1);
        Assert.True(toast.GetVisualDescendants().OfType<Border>().First(border => border.Name == "ToastFill").Opacity < 1);
        shell.Capture("tam-ekran-bildirim");

        faded.Clear();
        texts.Clear();
        shell.ViewModel.Notifications.Dismiss();
        Assert.True(Presence.IsClosing(toast));
        await shell.WaitAsync(() => !toast.IsVisible);
        Assert.NotEmpty(faded);
        Assert.All(texts, text => Assert.Equal("Şarkı favorilere eklendi.", text));
        Assert.Equal(before, (Place("FrontArtwork"), Place("FullScreenPlayPause")));
    }

    private static async Task SettleRowsAsync(ShellFixture shell, ListBox list, int count)
    {
        await shell.WaitAsync(() => list.ItemCount == count);
        for (var frame = 0; frame < 25; frame++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            shell.Settle();
        }
    }

    private static (AppPage Page, Guid? Id) Where(ShellFixture shell)
    {
        var key = shell.ViewModel.PageKey.Split('/');
        return (Enum.Parse<AppPage>(key[0]), Guid.TryParse(key[1], out var id) ? id : null);
    }

    private static async Task RevealAsync(ShellFixture shell, Guid songId)
    {
        shell.Library.List.Reveal(songId);
        await shell.WaitAsync(() => shell.Window.GetVisualDescendants().OfType<ListBoxItem>().Any(item => item.DataContext is SongRow row && row.Id == songId));
        shell.VisibleTexts();
    }

    private static ListBoxItem Row(ShellFixture shell, Guid songId) => shell.Window.GetVisualDescendants().OfType<ListBoxItem>()
        .First(item => item.IsEffectivelyVisible && item.DataContext is SongRow row && row.Id == songId);

    /// <summary>Adın tam üstüne gerçek fareyle tıklar.</summary>
    private static void ClickLink(ShellFixture shell, Control root, TextLinkRange link)
    {
        LinkedTextBlock Text() => root as LinkedTextBlock
            ?? root.GetVisualDescendants().OfType<LinkedTextBlock>().First(item => item.Links?.Links.Contains(link) == true);

        // Sayfa açılırken 0,2 saniye boyunca kayar; ad yerine oturmadan basılırsa tıklama boşa gider. Dinleme kaydı gibi arka plan
        // işleri bu arada yazıyı yeniden oluşturabilir; bu yüzden her seferinde yeniden bulunur.
        var text = Text();
        Point? place = null;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            shell.Settle();
            text = Text();
            var previous = place;
            place = text.TranslatePoint(text.BoundsOf(link)[0].Center, shell.Window);
            if (place is { } now && now == previous && shell.Window.InputHitTest(now) == text)
            {
                break;
            }

            Thread.Sleep(10);
        }

        var point = place!.Value;
        shell.Window.MouseMove(point);
        Assert.NotNull(text.Cursor);
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.MouseUp(point, MouseButton.Left);
        shell.VisibleTexts();
    }
}
