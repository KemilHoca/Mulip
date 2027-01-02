using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Application.Notifications;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using SkiaSharp;

namespace Mulip.UI.Tests;

/// <summary>Sanatçı, albüm, liste, favori, toplu işlem ve geri al akışlarını gerçek düğmelerle dener.</summary>
public sealed class OrganizationUiTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [AvaloniaFact]
    public async Task Artist_page_shows_profile_gallery_and_song_tabs()
    {
        using var shell = await ShellFixture.OpenAsync();
        Open(shell, AppPage.Artists);
        await WaitForImagesAsync();
        shell.Capture("sanatcilar");
        Assert.Contains("Mavi Fener Topluluğu", shell.VisibleTexts());

        shell.Click(Card(shell, "Mavi Fener Topluluğu"));
        var page = shell.ViewModel.ArtistPage;
        Assert.Contains("Türkiye · Doğum/kuruluş: 2015 · İlk yayın: 2019-11-08", shell.VisibleTexts());
        Assert.Equal(4, page.List.Songs.Count);
        shell.Find<TabStrip>("ArtistTabs").SelectedIndex = 2;
        Assert.Equal(["Gece Yolu"], page.List.Songs.Select(song => song.Title));

        shell.Files.Image = CreateImage("birinci.png", SKColors.Teal);
        shell.Click("ChangePhoto");
        await shell.WaitAsync(() => page.Gallery.Count == 1);
        shell.Find<Expander>("ArtistProfile").IsExpanded = true;
        shell.Files.Image = CreateImage("ikinci.png", SKColors.OrangeRed);
        shell.Click("AddImage");
        await shell.WaitAsync(() => page.Gallery.Count == 2);
        Assert.Equal([true, false], page.Gallery.Select(image => image.IsMain));
        page.MakeMainCommand.Execute(page.Gallery[1]);
        await shell.WaitAsync(() => page.Gallery[1].IsMain);
        await WaitForImagesAsync();
        shell.Capture("sanatci-sayfasi");

        page.OpenImageCommand.Execute(page.Gallery[0]);
        shell.VisibleTexts();
        shell.Click("NextImage");
        Assert.Contains("2 / 2", shell.VisibleTexts());
        await WaitForImagesAsync();
        shell.Capture("galeri");
        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        page.RemoveImageCommand.Execute(page.Gallery[0]);
        await shell.WaitAsync(() => page.Gallery.Count == 1);
        Assert.Contains(shell.Trash.Items, item => item is { Kind: TrashKind.Image, Detail: "Mavi Fener Topluluğu" });

        shell.Click("PageBack");
        Assert.IsType<CollectionPageViewModel>(shell.ViewModel.CurrentPage);
    }

    [AvaloniaFact]
    public async Task Artist_is_created_edited_and_deleted_without_losing_songs()
    {
        using var shell = await ShellFixture.OpenAsync();
        Open(shell, AppPage.Artists);
        shell.Click("AddCollection");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => shell.VisibleTexts().Contains("Bir ad yazın."));
        shell.Find<TextBox>("NameBox").Text = "Yeni Ses";
        shell.Find<TextBox>("BornBox").Text = "1990";
        var countries = shell.Find<ComboBox>("CountryBox");
        Assert.Equal(250, countries.ItemCount);
        countries.SelectedItem = countries.Items.Cast<Choice<string>>().Single(choice => choice.Label == "Almanya");
        await PickAsync(shell, "GenrePicker", "cazibe", "Cazibe");
        shell.Capture("sanatci-formu");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => shell.ViewModel.CurrentPage is ArtistViewModel && !shell.Dialogs.IsOpen);
        Assert.Contains("Almanya · Doğum/kuruluş: 1990 · cazibe", shell.VisibleTexts());

        Open(shell, AppPage.Artists);
        shell.Click(Card(shell, "Mavi Fener Topluluğu"));
        shell.Click("DeleteDetail");
        Assert.Contains(shell.VisibleTexts(), text => text.Contains("İlişkili 4 şarkı silinmez"));
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.ViewModel.CurrentPage is CollectionPageViewModel);
        Assert.Equal(12, shell.Library.Songs.Count);
        Assert.Contains(shell.Library.Songs, song => song is { Title: "İlk Işık", Artist: "Bilinmeyen Sanatçı" });

        // Mesajdaki "Geri al" sanatçıyı ve bağlarını döndürür.
        shell.Click("UndoLast");
        await shell.WaitAsync(() => shell.Library.Songs.Any(song => song is { Title: "İlk Işık", Artist: "Mavi Fener Topluluğu" }));
    }

    [AvaloniaFact]
    public async Task Album_is_created_from_selected_songs_reordered_and_played()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectSongs(shell, "İlk Işık", "Gece Yolu", "Uzak İskele");
        Assert.Contains("4 öğe seçili", shell.VisibleTexts());
        shell.Capture("coklu-secim");
        shell.Library.List.AlbumChoices[0].Command.Execute(null);
        shell.VisibleTexts();
        shell.Find<TextBox>("NameBox").Text = "Yol Albümü";
        shell.Files.Image = CreateImage("kapak.png", SKColors.SlateBlue);
        shell.Click("ChooseImage");
        shell.Capture("album-formu");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => shell.Library.Songs.Count(song => song.Album == "Yol Albümü") == 4);

        Open(shell, AppPage.Albums);
        await WaitForImagesAsync();
        shell.Capture("albumler");
        shell.Click(Card(shell, "Yol Albümü"));
        var page = shell.ViewModel.CollectionPage;
        var before = page.List.Songs.Select(song => song.Id).ToList();
        Assert.Equal(["1.01", "1.02", "1.03", "1.04"], page.List.Songs.Select(song => song.TrackNumber));

        await DragRowAsync(shell, 0, 2);
        await shell.WaitAsync(() => page.List.Songs[2].Id == before[0]);
        Assert.Equal(["1.01", "1.02", "1.03", "1.04"], page.List.Songs.Select(song => song.TrackNumber));

        // Eski mesajdaki "Geri al" artık bu işleme ait olmadığı için görünmez.
        await shell.WaitAsync(() => !shell.VisibleTexts().Contains("“Yol Albümü” oluşturuldu."));

        // İkinci diske taşınan şarkı ayrı başlık altında görünür.
        page.List.Select(before[0]);
        page.List.DiscChoices[1].Command.Execute(null);
        await shell.WaitAsync(() => page.List.Songs[^1].TrackNumber == "2.01");
        Assert.Contains("Disk 2", shell.VisibleTexts());
        await WaitForImagesAsync();
        shell.Capture("album-sayfasi");

        // Şarkılar başka sıralarda da görünür; albümün kendi sırası ve diskleri saklı kalır (1.1.1, 15. madde).
        var album = page.List.Songs.Select(song => song.Title).ToList();
        var sort = shell.Find<ComboBox>("CollectionSongSort");
        Assert.Equal(["Albüm sırası", "Şarkı adı", "Sanatçı", "Süre", "Son eklenen"], page.Sorts.Select(choice => choice.Label));
        sort.SelectedIndex = 1;
        shell.Settle();
        Assert.Equal(album.Order(StringComparer.CurrentCulture), page.List.Songs.Select(song => song.Title));
        Assert.False(page.List.CanArrange);
        Assert.DoesNotContain("Disk 2", shell.VisibleTexts());
        shell.Capture("album-ada-gore");
        sort.SelectedIndex = 3;

        // Çalma listesinin seçimi ayrıdır; albümün "Süre" seçimi onu etkilemez.
        Open(shell, AppPage.Playlists);
        shell.Click(Card(shell, "Akşam Listesi"));
        Assert.Equal("Özel sıra", page.SelectedSort!.Label);
        Open(shell, AppPage.Albums);
        shell.Click(Card(shell, "Yol Albümü"));
        Assert.Equal("Süre", page.SelectedSort!.Label);
        shell.Find<ComboBox>("CollectionSongSort").SelectedIndex = 0;
        shell.Settle();
        Assert.Equal(album, page.List.Songs.Select(song => song.Title));
        Assert.Contains("Disk 2", shell.VisibleTexts());

        shell.Click("PlayAll");
        Assert.True(shell.Player.IsPlaying);
        Assert.Equal(
            page.List.Songs.Where(song => song.CanPlay).Select(song => song.Title), shell.Player.Queue.Select(row => row.Title));
    }

    [AvaloniaFact]
    public async Task Playlist_keeps_its_custom_order_and_rejects_duplicates()
    {
        using var shell = await ShellFixture.OpenAsync();
        Open(shell, AppPage.Playlists);
        shell.Click(Card(shell, "Akşam Listesi"));
        var page = shell.ViewModel.CollectionPage;
        string[] original = ["Gece Yolu", "İlk Işık", "Şehrin Şarkısı", "Kâğıttan Gemiler"];
        Assert.Equal(original, page.List.Songs.Select(song => song.Title));
        shell.Capture("liste-sayfasi");

        shell.Find<ComboBox>("CollectionSongSort").SelectedIndex = 1;
        Assert.Equal(original.Order(StringComparer.CurrentCulture), page.List.Songs.Select(song => song.Title));
        Assert.False(page.List.CanArrange);
        shell.Find<ComboBox>("CollectionSongSort").SelectedIndex = 0;
        Assert.Equal(original, page.List.Songs.Select(song => song.Title));

        page.List.Select(page.List.Songs[3].Id);
        shell.VisibleTexts();
        shell.Find<ListBox>("SongList").ContainerFromIndex(3)!.Focus();
        var keys = ShellFixture.CommandKey | RawInputModifiers.Shift;
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowUp, keys);
        await shell.WaitAsync(() => page.List.Songs[2].Title == "Kâğıttan Gemiler");

        // Odak taşınan satırda kalır; ikinci basış da çalışır.
        await shell.WaitAsync(() => (shell.Window.FocusManager?.GetFocusedElement() as ListBoxItem)?.DataContext is SongRow { Title: "Kâğıttan Gemiler" });
        await PressUntilAtAsync(PhysicalKey.ArrowUp, 1);
        await PressUntilAtAsync(PhysicalKey.ArrowDown, 2);

        // Bir taşıma bitmeden gelen basış bilerek yok sayılır; yavaş bilgisayarda tek basış ona denk gelebilir (24.12.2026, GitHub).
        Task PressUntilAtAsync(PhysicalKey key, int place) => shell.WaitAsync(() =>
        {
            if (page.List.Songs[place].Title == "Kâğıttan Gemiler")
            {
                return true;
            }

            shell.Window.KeyPressQwerty(key, keys);
            return false;
        });

        Open(shell, AppPage.Library);
        SelectSongs(shell, "İlk Işık", "Çağrı");
        shell.Library.List.PlaylistChoices[1].Command.Execute(null);
        await shell.WaitAsync(() => shell.VisibleTexts().Contains("1 şarkı “Akşam Listesi” içine eklendi; 1 şarkı zaten listedeydi."));

        // Artık ikisi de listede: liste menüde işaretli görünür, yeniden eklemek onay değil uyarı verir (1.1.2).
        await shell.WaitAsync(() => shell.Library.List.PlaylistChoices[1].IsChecked);
        Assert.False(shell.Library.List.PlaylistChoices[0].IsChecked);
        var menu = shell.Find<ListBox>("SongList").ContextMenu!;
        menu.Open(shell.Find<ListBox>("SongList"));
        shell.Settle();
        var lists = menu.Items.OfType<MenuItem>().Single(item => Equals(item.Header, "Çalma listesine ekle"));
        lists.Open();
        shell.Settle();
        Assert.Equal([false, true], lists.GetRealizedContainers().Cast<MenuItem>().Select(item => item.IsChecked));
        shell.Capture("listeye-ekle-isaretli");
        menu.Close();

        var shown = new List<Notification>();
        var notices = shell.Get<NotificationService>();
        notices.PropertyChanged += (_, _) =>
        {
            if (notices.Current is { } notice)
            {
                shown.Add(notice);
            }
        };
        var undo = shell.Service.NextUndo;
        shell.Library.List.PlaylistChoices[1].Command.Execute(null);
        await shell.WaitAsync(() => shown.Count > 0);
        Assert.Equal(new Notification("Eklenmedi: seçilen şarkıların hepsi zaten “Akşam Listesi” listesinde.", NoticeLevel.Warning), shown[0]);
        Assert.Equal(undo, shell.Service.NextUndo);
        SelectSongs(shell, "Çağrı");
        shell.Library.List.PlaylistChoices[1].Command.Execute(null);
        await shell.WaitAsync(() => shown.Count > 1);
        Assert.Equal("Eklenmedi: şarkı zaten “Akşam Listesi” listesinde.", shown[1].Text);
    }

    /// <summary>Sanatçı sayfasında hiç sıralama yoktu; sıralama değişince listeler başa döner (1.1.2).</summary>
    [AvaloniaFact]
    public async Task Artist_songs_are_sorted_and_a_new_order_starts_from_the_top()
    {
        using var shell = await ShellFixture.OpenAsync();
        var artist = shell.Library.Songs.GroupBy(song => song.Artist).MaxBy(group => group.Count())!;
        shell.Library.List.Actions.OpenArtist(artist.First().Id);
        shell.Settle();
        var page = shell.ViewModel.ArtistPage;
        var sort = shell.Find<ComboBox>("ArtistSongSort");
        Assert.Equal(["Son eklenen", "Şarkı adı", "Albüm", "Yayın tarihi", "Süre", "En çok dinlenen"], page.Sorts.Select(choice => choice.Label));
        Assert.Equal(0, sort.SelectedIndex);
        Assert.True(page.List.Songs.Count > 1);
        sort.SelectedIndex = 1;
        shell.Settle();
        Assert.Equal(page.List.Songs.Select(song => song.Title).Order(StringComparer.CurrentCultureIgnoreCase), page.List.Songs.Select(song => song.Title));
        sort.SelectedIndex = 4;
        shell.Settle();
        var lengths = page.List.Songs.Select(row => shell.Service.Current.Songs.Single(song => song.Id == row.Id).Duration.TotalSeconds).ToList();
        Assert.Equal(lengths.Order(), lengths);
        shell.Capture("sanatci-siralama");

        // Başka sekmede de aynı sıra sürer.
        page.Tab = 1;
        shell.Settle();
        Assert.Equal("Süre", page.SelectedSort!.Label);

        Open(shell, AppPage.Library);
        shell.Window.Height = 420;
        shell.Settle();
        var list = shell.Find<ListBox>("SongList");
        foreach (var change in new Action[]
        {
            () => shell.Library.SelectedSort = shell.Library.Sorts.First(choice => choice.Value == SongSort.Title),
            () => shell.Library.IsReversed = true,
        })
        {
            shell.Library.List.Select(shell.Library.Songs[^1].Id);
            list.ScrollIntoView(shell.Library.Songs.Count - 1);
            shell.Settle();
            Assert.True(list.Scroll!.Offset.Y > 0);
            change();
            shell.Settle();
            Assert.Equal(0, list.Scroll.Offset.Y);
        }

        // Sütun göstermek gibi sırayı değiştirmeyen ayarlar yeri bozmaz.
        list.ScrollIntoView(shell.Library.Songs.Count - 1);
        shell.Settle();
        shell.Library.ShowsGenres = !shell.Library.ShowsGenres;
        shell.Settle();
        Assert.True(list.Scroll!.Offset.Y > 0);
    }

    [AvaloniaFact]
    public async Task Favorites_collect_every_kind_and_unmarking_keeps_the_song()
    {
        using var shell = await ShellFixture.OpenAsync();
        Open(shell, AppPage.Favorites);
        var page = shell.ViewModel.Favorites;
        Assert.Equal(["İlk Işık", "Gece Yolu"], page.List.Songs.Select(song => song.Title));
        shell.Capture("favoriler");
        shell.Find<TabStrip>("FavoriteTabs").SelectedIndex = 2;
        Assert.Equal("Kuzey Işıkları", Assert.Single(page.Cards).Title);
        shell.Find<TabStrip>("FavoriteTabs").SelectedIndex = 3;
        Assert.Contains("Henüz favori çalma listesi yok.", shell.VisibleTexts());
        shell.Find<TabStrip>("FavoriteTabs").SelectedIndex = 0;

        page.List.ToggleRowFavoriteCommand.Execute(page.List.Songs[0]);
        await shell.WaitAsync(() => page.List.Songs.Count == 1);
        Assert.Equal(12, shell.Library.Songs.Count);

        // Oynatıcıdaki kalp aynı işareti değiştirir.
        page.PlayAllCommand.Execute(null);
        shell.Click("PlayerFavorite");
        await shell.WaitAsync(() => page.List.Songs.Count == 0);
        Assert.Contains("Henüz favori şarkı yok. Bir şarkının yanındaki kalbe tıklayın.", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Bulk_edit_previews_its_effect_and_undo_restores_everything()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectSongs(shell, "Çağrı", "Rüzgâr Gülü", "Uzak İskele");
        var before = shell.Library.List.Selected.ToList();
        shell.Click("UpdateSong");
        Assert.False(shell.Find<Button>("SaveForm").IsEffectivelyEnabled);
        var dialog = (BulkEditViewModel)shell.Dialogs.Current!;
        var pickers = shell.Window.GetVisualDescendants().OfType<ProfilePicker>().Where(picker => picker.IsEffectivelyVisible).ToList();
        Assert.Equal(4, pickers.Count);
        await PickAsync(shell, pickers[2], "Toplu Albüm", "Toplu Albüm");
        await PickAsync(shell, pickers[3], "jaz", "Caz", expectSuggestion: false);
        dialog.Fields[4].Text = "dün";
        shell.Click("SaveForm");
        Assert.Contains("Tarihi 2019, 2019-05 veya 2019-05-03 biçiminde yazın.", shell.VisibleTexts());
        dialog.Fields[4].Text = "2020";
        dialog.FavoriteIndex = 1;
        Assert.Contains("3 şarkıda değişecek:", dialog.EffectText);
        Assert.Contains("Albüm → Toplu Albüm", dialog.EffectText);
        shell.Capture("toplu-duzenle");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        Assert.All(shell.Library.List.Selected, song => Assert.Equal(("Toplu Albüm", "2020", true), (song.Album, song.ReleaseDate, song.IsFavorite)));
        Assert.Equal(before.Select(song => song.AllArtists), shell.Library.List.Selected.Select(song => song.AllArtists));

        shell.Window.Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.Z, RawInputModifiers.Control);
        await shell.WaitAsync(() => shell.Library.List.Selected.All(song => song.Album != "Toplu Albüm"));
        Assert.Contains("Geri alındı: şarkı düzenleme", shell.VisibleTexts());
        shell.Click("Redo");
        await shell.WaitAsync(() => shell.Library.List.Selected.All(song => song.Album == "Toplu Albüm"));
    }

    [AvaloniaFact]
    public async Task Song_form_edits_guests_album_genres_date_and_cover()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectSongs(shell, "Adsız Kayıt");
        shell.Click("UpdateSong");
        shell.Find<Expander>("MoreFields").IsExpanded = true;
        shell.VisibleTexts();
        await PickAsync(shell, "GuestPicker", "harita", "Sessiz Harita");
        await PickAsync(shell, "AlbumPicker", "şehir", "Şehir Defteri");
        await PickAsync(shell, "GenrePicker", "tekno", "Techno", expectSuggestion: false);
        await PickAsync(shell, "GenrePicker", "techno", "Techno");
        shell.Find<TextBox>("ReleaseDateBox").Text = "2022-02-30";
        shell.Click("SaveForm");
        Assert.True(shell.Dialogs.IsOpen);
        shell.Find<TextBox>("ReleaseDateBox").Text = "2022-02";
        shell.Files.Image = CreateImage("kapak.png", SKColors.Gold);
        shell.Click("ChooseImage");
        shell.Capture("sarki-formu-tam");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        var song = shell.Library.SelectedSong!;
        Assert.Equal(("Bilinmeyen Sanatçı, Sessiz Harita", "Şehir Defteri", "1.03", "2022-02"),
            (song.AllArtists, song.Album, song.TrackNumber, song.ReleaseDate));
        Assert.NotNull(song.Artwork);
    }

    [AvaloniaTheory]
    [InlineData(SongLayout.Grid, SongGrouping.None, "izgara")]
    [InlineData(SongLayout.Compact, SongGrouping.Album, "kompakt-gruplu")]
    [InlineData(SongLayout.List, SongGrouping.Artist, "gruplu")]
    public async Task Layout_and_grouping_are_shown_saved_and_keep_the_selection(SongLayout layout, SongGrouping grouping, string name)
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectSongs(shell, "İlk Işık");
        shell.Library.SelectedLayout = shell.Library.Layouts.Single(choice => choice.Value == layout);
        shell.Library.SelectedGrouping = shell.Library.Groupings.Single(choice => choice.Value == grouping);
        shell.Library.ShowsGenres = true;
        await WaitForImagesAsync();
        shell.VisibleTexts();
        shell.Capture($"kutuphane-{name}");

        Assert.Equal((layout, grouping, true), (
            shell.Store.Saved!.LibraryView.Layout, shell.Store.Saved.LibraryView.Grouping, shell.Store.Saved.LibraryView.ShowsGenres));
        Assert.Equal("İlk Işık", shell.Library.SelectedSong!.Title);
        var list = shell.Find<ListBox>("SongList");
        Assert.Equal(shell.Library.SelectedSong, list.SelectedItem);
        Assert.Equal(grouping == SongGrouping.None, list.Items.OfType<SongGroup>().FirstOrDefault() is null);

        // Ctrl+A başlıkları değil, yalnız şarkıları seçer.
        list.ContainerFromItem(list.SelectedItem!)!.Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.A, RawInputModifiers.Control);
        Assert.Equal(12, shell.Library.List.Selected.Count);
    }

    [AvaloniaFact]
    public async Task Filters_combine_and_custom_order_is_dragged_and_reset()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Click("MoreFilters");
        shell.Capture("filtreler");
        Assert.Equal("Tüm albümler", $"{shell.Library.SelectedAlbum}");
        shell.Library.OnlyFavorites = true;
        shell.Library.SelectedGenre = shell.Library.GenreFilters.Single(choice => choice.Label == "Ambient");
        shell.Library.SelectedMembership = shell.Library.MembershipFilters.Single(choice => choice.Value == AlbumMembership.Single);
        Assert.Equal(["Gece Yolu"], shell.Library.Songs.Select(song => song.Title));
        Assert.Equal("Filtreler (3)", shell.Library.FilterText);
        shell.Find<Button>("MoreFilters").Flyout!.Hide();
        shell.Click("ClearFilters");
        Assert.Equal(12, shell.Library.Songs.Count);

        shell.Find<ComboBox>("SongSort").SelectedItem = shell.Library.Sorts.Single(choice => choice.Value == SongSort.Custom);
        var first = shell.Library.Songs[0].Id;
        await DragRowAsync(shell, 0, 2);
        await shell.WaitAsync(() => shell.Library.Songs[2].Id == first);
        shell.Library.OnlyFavorites = true;
        Assert.False(shell.Library.List.CanArrange);
        shell.Library.OnlyFavorites = false;
        shell.Click("ResetOrder");
        await shell.WaitAsync(() => shell.Library.Songs[0].Id == first);
    }

    [AvaloniaFact]
    public async Task Trash_filters_restores_many_and_reports_links_that_could_not_return()
    {
        using var shell = await ShellFixture.OpenAsync();
        SelectSongs(shell, "İlk Işık", "Çağrı");
        shell.Click("DeleteSong");
        Assert.Contains("2 şarkı silinsin mi?", shell.VisibleTexts());
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Trash.Items.Count == 2);
        Open(shell, AppPage.Albums);
        shell.Click(Card(shell, "Kuzey Işıkları"));
        shell.Click("DeleteDetail");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Trash.Items.Count == 3);

        Open(shell, AppPage.Trash);
        shell.Find<ComboBox>("TrashKind").SelectedItem = shell.Trash.Kinds.Single(choice => choice.Value == TrashKind.Song);
        Assert.Equal(2, shell.Trash.Items.Count);
        shell.Find<TextBox>("TrashSearch").Text = "kuzey";
        Assert.Equal("Çağrı", Assert.Single(shell.Trash.Items).Title);
        shell.Find<TextBox>("TrashSearch").Text = "";
        shell.Click(shell.Find<CheckBox>("CheckAll"));
        shell.Capture("cop-kutusu-secim");
        shell.Click("RestoreChecked");
        await shell.WaitAsync(() => shell.Library.Songs.Count == 12);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("2 öğe geri yüklendi. 1 bağ eski yerine konamadı", StringComparison.Ordinal));
        shell.Find<ComboBox>("TrashKind").SelectedIndex = 0;
        Assert.Equal(TrashKind.Album, Assert.Single(shell.Trash.Items).Kind);
    }

    [AvaloniaFact]
    public async Task Selected_songs_are_dragged_together_and_their_count_follows_the_pointer()
    {
        using var shell = await ShellFixture.OpenAsync();
        var actions = shell.ViewModel.Collections.Actions;
        var playlist = shell.Service.Current.Playlists[0];
        var ids = shell.Service.Current.Songs.Take(5).Select(song => song.Id).ToList();
        await shell.Service.AddToPlaylistAsync(playlist.Id, ids);
        actions.OpenCommand.Execute(actions.ToCard(playlist));
        shell.VisibleTexts();
        var page = shell.ViewModel.CollectionPage;
        var before = page.List.Songs.Select(song => song.Id).ToList();
        var list = shell.Find<ListBox>("SongList");
        list.SelectedItems!.Clear();
        list.SelectedItems.Add(page.List.Songs[0]);
        list.SelectedItems.Add(page.List.Songs[2]);
        shell.Settle();

        Point Center(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new(200, 20), shell.Window)!.Value;
        var (start, end) = (Center(0), Center(3));
        shell.Window.MouseDown(start, MouseButton.Left);
        shell.Window.MouseMove(start + new Vector(0, 10));
        shell.Window.MouseMove(end);
        Assert.Contains("2 şarkı", shell.VisibleTexts());
        shell.Capture("surukleme");
        shell.Window.MouseUp(end, MouseButton.Left);
        Assert.DoesNotContain("2 şarkı", shell.VisibleTexts());

        await shell.WaitAsync(() => page.List.Songs[0].Id == before[1]);
        Assert.Equal([before[1], before[3], before[0], before[2], .. before.Skip(4)], page.List.Songs.Select(song => song.Id));
    }

    [AvaloniaFact]
    public async Task Trash_is_sorted_by_artist_and_items_without_an_artist_come_last()
    {
        using var shell = await ShellFixture.OpenAsync();
        var library = shell.Service.Current;
        foreach (var name in (string[])["Sessiz Harita", "Kuzey Atölyesi", "Mavi Fener Topluluğu"])
        {
            var artist = library.Artists.First(item => item.Name == name);
            await shell.Service.MoveToTrashAsync(LibraryIndex.Of(library).SongsOfArtist(artist.Id, ArtistRole.Primary).First().Id);
        }

        Assert.True((await shell.Service.MoveToTrashAsync(LibraryEntity.Album, [library.Albums[0].Id])).Succeeded);
        var trash = shell.Trash;
        trash.SelectedSort = trash.Sorts.Single(choice => choice.Value == TrashSort.Artist);
        Assert.Equal(["Kuzey Atölyesi", "Mavi Fener Topluluğu", "Sessiz Harita"], trash.Items.Take(3).Select(row => row.Detail));
        Assert.Equal(TrashKind.Album, trash.Items[^1].Kind);
    }

    [AvaloniaFact]
    public async Task Retention_and_custom_genres_are_managed_in_settings()
    {
        using var shell = await ShellFixture.OpenAsync();
        Open(shell, AppPage.Settings);
        shell.Find<ComboBox>("Retention").SelectedIndex = 6;
        Assert.Equal(0, shell.Store.Saved!.TrashRetentionDays);
        Assert.Equal("Silinen öğeler siz kaldırana kadar burada kalır.", shell.Trash.InfoText);

        var genres = shell.Find<Expander>("GenreExpander");
        Assert.False(genres.IsExpanded);
        genres.IsExpanded = true;
        shell.Settle();
        shell.Find<TextBox>("NewGenre").Text = "Uzay Müziği";
        shell.Click("AddGenre");
        await shell.WaitAsync(() => shell.ViewModel.Settings.Genres.Genres.Count == 1);
        shell.Find<TextBox>("NewGenre").Text = "caz";
        shell.Click("AddGenre");
        await shell.WaitAsync(() => shell.VisibleTexts().Contains("Bu adda bir tür zaten var."));
        shell.Find<Border>("GenreSettings").BringIntoView();
        shell.VisibleTexts();
        shell.Capture("ayarlar-turler");
        shell.ViewModel.Settings.Genres.DeleteCommand.Execute(shell.ViewModel.Settings.Genres.Genres[0]);
        shell.VisibleTexts();
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.ViewModel.Settings.Genres.Genres.Count == 0);
    }

    [AvaloniaFact]
    public async Task Pages_work_in_english_and_light_theme()
    {
        using var shell = await ShellFixture.OpenAsync("en-US", new(
            AppPreferences.Default with { Theme = ThemeMode.Light }, Mulip.Application.Preferences.PreferencesLoadStatus.Loaded));
        Open(shell, AppPage.Artists);
        shell.Click(Card(shell, "Mavi Fener Topluluğu"));
        Assert.Contains("Türkiye · Born/formed: 2015 · First release: 2019-11-08", shell.VisibleTexts());
        await WaitForImagesAsync();
        shell.Capture("sanatci-ingilizce-acik");
        Open(shell, AppPage.Albums);
        shell.Click(Card(shell, "Kuzey Işıkları"));
        await WaitForImagesAsync();
        shell.Capture("album-ingilizce-acik");
        Assert.Contains("Edit", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Large_library_stays_virtualized_and_responsive()
    {
        using var shell = await ShellFixture.OpenAsync();
        var now = DateTimeOffset.UtcNow;
        var artists = Enumerable.Range(0, 400).Select(index => new Artist { Id = Guid.NewGuid(), Name = $"Sanatçı {index}", LastModifiedAt = now }).ToList();
        var songs = Enumerable.Range(0, 5000).Select(index => new Song
        {
            Id = Guid.NewGuid(), Title = $"Şarkı {index}", Duration = new(60 + (index % 500)), AddedAt = now.AddSeconds(-index), LastModifiedAt = now,
        }).ToList();
        var library = LibraryData.Empty with
        {
            Songs = songs,
            Artists = [Artist.Unknown, .. artists],
            SongArtists = [.. songs.Select((song, index) => SongArtistRelation.CreatePrimary(song.Id, artists[index % 400].Id, now))],
        };
        var service = shell.Service;
        Assert.True((await service.ReplaceAllAsync(library)).Succeeded);
        shell.VisibleTexts();

        var watch = System.Diagnostics.Stopwatch.StartNew();
        foreach (var layout in shell.Library.Layouts)
        {
            shell.Library.SelectedLayout = layout;
            shell.VisibleTexts();
            var realized = shell.Window.GetVisualDescendants().OfType<ListBoxItem>().Count(item => item.DataContext is SongRow);
            Assert.InRange(realized, 1, 80);
            shell.Find<ListBox>("SongList").ScrollIntoView(4900);
            shell.VisibleTexts();
            Assert.NotNull(shell.Find<ListBox>("SongList").ContainerFromIndex(4900));
        }

        foreach (var sort in shell.Library.Sorts)
        {
            shell.Library.SelectedSort = sort;
        }

        Open(shell, AppPage.Artists);
        Assert.InRange(shell.Window.GetVisualDescendants().OfType<ListBoxItem>().Count(item => item.DataContext is CollectionCard), 1, 60);
        TestContext.Current.SendDiagnosticMessage("5000 şarkı: {0} ms", watch.ElapsedMilliseconds);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(12), $"Çok yavaş: {watch.Elapsed}");
    }

    private static void Open(ShellFixture shell, AppPage page)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(page);
        shell.VisibleTexts();
    }

    private static Control Card(ShellFixture shell, string title)
    {
        shell.VisibleTexts();
        return shell.Window.GetVisualDescendants().OfType<ListBoxItem>()
            .Single(item => item.IsEffectivelyVisible && item.DataContext is CollectionCard card && card.Title == title);
    }

    private static void SelectSongs(ShellFixture shell, params string[] titles)
    {
        shell.Library.List.SetSelection(shell.Library.Songs.Where(song => titles.Contains(song.Title)).Select(song => song.Id));
        shell.Library.List.Show(shell.Library.Songs);
        shell.VisibleTexts();
    }

    private static async Task DragRowAsync(ShellFixture shell, int from, int to)
    {
        var list = shell.Find<ListBox>("SongList");
        shell.VisibleTexts();
        Point Center(int index) => list.ContainerFromIndex(index)!.TranslatePoint(new(200, 20), shell.Window)!.Value;
        var target = Center(to);
        var places = Enumerable.Range(0, to + 1).Select(index => list.ContainerFromIndex(index)!.Bounds.Top).ToList();
        shell.Window.MouseDown(Center(from), MouseButton.Left);
        shell.Window.MouseMove(Center(from) + new Vector(0, 10));
        shell.Window.MouseMove(target);

        // Sürüklerken aradaki satırlar yer açar (14. madde); sürüklenen hedefte görünür.
        await InteractionUiTests.SettleAsync(shell, list, (from, places[to]), (to, places[to - 1]));
        Assert.Equal(places[to], InteractionUiTests.DrawnTop(list, from), 1);
        Assert.Equal(places[to - 1], InteractionUiTests.DrawnTop(list, to), 1);
        shell.Window.MouseUp(target, MouseButton.Left);
        shell.VisibleTexts();
    }

    private static Task PickAsync(ShellFixture shell, string picker, string text, string expected, bool expectSuggestion = true) =>
        PickAsync(shell, shell.Find<ProfilePicker>(picker), text, expected, expectSuggestion);

    /// <summary>Kutuya yazar ve Enter ile ilk öneriyi seçer.</summary>
    private static async Task PickAsync(ShellFixture shell, ProfilePicker picker, string text, string expected, bool expectSuggestion = true)
    {
        var viewModel = (ProfilePickerViewModel)picker.DataContext!;
        var box = picker.GetVisualDescendants().OfType<TextBox>().Single();
        box.BringIntoView();
        box.Focus();
        box.Text = text;
        shell.VisibleTexts();
        if (!expectSuggestion)
        {
            // Yalnız "yeni oluştur" önerilir; seçilmeden silinir.
            Assert.DoesNotContain(viewModel.Suggestions, option => option.Label == expected);
            box.Text = "";
            return;
        }

        shell.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        await shell.WaitAsync(() => viewModel.Selected.Any(option => string.Equals(option.Label, expected, StringComparison.CurrentCultureIgnoreCase)));
        Assert.True(shell.Dialogs.IsOpen);
    }

    /// <summary>Kapaklar arka planda çözülür; görüntü almadan önce kısa süre beklenir.</summary>
    private static async Task WaitForImagesAsync()
    {
        await Task.Delay(250, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
    }

    private string CreateImage(string name, SKColor color)
    {
        var path = Path.Combine(_folder, name);
        using var bitmap = new SKBitmap(300, 300);
        bitmap.Erase(color);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }
}
