using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Application.Library;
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
        shell.Click("QueueToggle");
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
        var speaker = row.GetVisualDescendants().OfType<PlayingIndicator>().Single();
        Assert.True(speaker.IsEffectivelyVisible);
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

        // Kapağa basmak duraklatır; hoparlör durur ama yerinde kalır. Bir daha basınca sürer.
        shell.Click(row.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("row-play")));
        Assert.False(shell.Player.IsPlaying);
        Assert.False(speaker.IsActive);
        Assert.Equal((1, 1), speaker.Waves);
        Assert.True(speaker.IsEffectivelyVisible);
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
    public async Task Song_without_an_album_shows_its_own_title_and_opens_nothing()
    {
        using var shell = await ShellFixture.OpenAsync();
        var single = shell.Library.Songs.First(row => !row.HasAlbum);
        Assert.Equal(single.Title, single.AlbumLinks.Text);
        Assert.Empty(single.AlbumLinks.Links);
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
        shell.Click("QueueToggle");
        shell.VisibleTexts();
        var list = shell.Find<ListBox>("QueueList");
        var rows = shell.Player.Queue.ToList();
        var second = list.ContainerFromIndex(1)!.Bounds.Top;

        shell.Player.NextCommand.Execute(null);
        Assert.Equal(rows.Skip(1), shell.Player.Queue);
        Dispatcher.UIThread.RunJobs();

        // Hareket sürerken giden satır hâlâ ekrandadır; öteki satırlar yukarı kayar.
        Assert.Equal(rows.Count, list.ItemCount);
        await SettleRowsAsync(shell, list, rows.Count - 1);
        Assert.Same(rows[1], list.Items[0]);
        Assert.True(InteractionUiTests.DrawnTop(list, 0) < second);
        shell.Capture("kuyruk-sonraki");

        // Önceki şarkı geri gelir; soldan kayarak belirir.
        shell.Player.PreviousCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(rows.Count, list.ItemCount);
        Assert.Equal(rows[0].Id, ((QueueRow)list.Items[0]!).Id);
        Assert.True(list.ContainerFromIndex(0)!.Opacity < 1);
        await SettleRowsAsync(shell, list, rows.Count);
        Assert.Equal(1, list.ContainerFromIndex(0)!.Opacity);

        // Kuyruğa ekleme de aynı hareketledir.
        shell.Library.List.Actions.PlayNext([shell.Library.Songs.Last(row => row.CanPlay)]);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(rows.Count + 1, list.ItemCount);
        Assert.True(list.ContainerFromIndex(1)!.Opacity < 1);
        await SettleRowsAsync(shell, list, rows.Count + 1);

        // Art arda geçişte bekleyen hareket bitirilir; hiçbir satır takılı kalmaz.
        shell.Player.NextCommand.Execute(null);
        shell.Player.NextCommand.Execute(null);
        shell.Player.CycleRepeatCommand.Execute(null);
        await SettleRowsAsync(shell, list, rows.Count - 1);
        Assert.Equal(shell.Player.Queue, list.Items.Cast<QueueRow>());
        Assert.Contains("Tekrar açık: çalınan 2 şarkı sıra bitince yeniden gelir.", shell.VisibleTexts());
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
        var text = root as LinkedTextBlock ?? root.GetVisualDescendants().OfType<LinkedTextBlock>().First(item => item.Links?.Links.Contains(link) == true);
        var point = text.TranslatePoint(text.BoundsOf(link)[0].Center, shell.Window)!.Value;
        shell.Window.MouseMove(point);
        Assert.NotNull(text.Cursor);
        shell.Window.MouseDown(point, MouseButton.Left);
        shell.Window.MouseUp(point, MouseButton.Left);
        shell.VisibleTexts();
    }
}
