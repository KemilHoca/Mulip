using System.Text;
using ATL;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using Mulip.Application.Accounts;
using Mulip.Application.Import;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Infrastructure.Media;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>İçe Aktar sayfasını gerçek düğmeler, gerçek dosyalar ve gerçek FFmpeg ile dener.</summary>
public sealed class ImportUiTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly string _music;

    public ImportUiTests()
    {
        MediaFixture.RequireFfmpeg();
        _music = Path.Combine(_root, "Müzik");
    }

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Folder_is_previewed_approved_imported_and_shown_in_the_library()
    {
        CreateSongs(4);
        using var shell = await OpenAsync();
        Assert.Contains("Müzik dosyalarını, klasörleri veya videoları buraya bırakın", shell.VisibleTexts());
        shell.Capture("ice-aktar-bos");

        await PickFolderAsync(shell);
        Assert.Equal(["Gece 1", "Gece 2", "Gece 3", "Gece 4"], shell.ViewModel.Import.Rows.Select(row => row.Title));
        Assert.False(shell.Find<Button>("StartImport").IsEffectivelyEnabled);

        shell.Click("ApproveAll");
        shell.ViewModel.Import.Rows[3].IsApproved = false;
        shell.VisibleTexts();
        shell.Capture("ice-aktar-onizleme");
        shell.Click("StartImport");
        await FinishedAsync(shell);

        Assert.Contains("3 başarılı, 0 başarısız, 0 bekliyor", shell.VisibleTexts());
        shell.Capture("ice-aktar-sonuc");
        shell.Click("GoToLibrary");
        shell.VisibleTexts();
        Assert.Equal(15, shell.Library.Songs.Count);
        Assert.Equal(["Gece 1", "Gece 2", "Gece 3"], shell.Library.Songs.Take(3).Select(song => song.Title));

        shell.Click(shell.Find<ListBox>("SongList").ContainerFromIndex(0)!);
        await shell.WaitAsync(() => shell.Window.GetVisualDescendants().OfType<ArtworkView>().Count(view => view.HasImage) >= 4);
        var song = shell.Library.SelectedSong!;
        Assert.Contains("Gece Albümü (disk 1, parça 1)", song.Profile);
        Assert.Contains("Kaynak: MP3, 44,1 kHz", song.Technical.Replace("44.1", "44,1"));
        Assert.Contains("Mulip kopyası: MP3", song.Technical);
        shell.Capture("kutuphane-kapakli");

        // Süre dosyadan gelir; formda değiştirilemez.
        shell.Click("UpdateSong");
        Assert.False(shell.Find<TextBox>("DurationBox").IsEffectivelyEnabled);
        shell.Find<TextBox>("TitleBox").Text = "Yeni Ad";
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Equal(("Yeni Ad", song.Duration), (shell.Library.SelectedSong!.Title, shell.Library.SelectedSong.Duration));
    }

    [AvaloniaFact]
    public async Task Bulk_edit_changes_only_checked_fields_of_unapproved_rows()
    {
        CreateSongs(3);
        var cover = Path.Combine(_root, "yeni.png");
        MediaFixture.Run("-f", "lavfi", "-i", "color=c=red:s=32x32", "-frames:v", "1", cover);
        using var shell = await OpenAsync();
        await PickFolderAsync(shell);
        var rows = shell.ViewModel.Import.Rows;
        rows[2].IsApproved = true;

        shell.Find<ListBox>("ImportList").SelectAll();
        shell.VisibleTexts();
        var editor = shell.ViewModel.Import.Editor!;
        Assert.Equal("2 şarkıyı düzenle", editor.Heading);
        Assert.DoesNotContain(editor.Fields, field => field.Label is "Şarkı adı" or "Parça no");
        Assert.Equal("Değiştirmek istediğiniz alanları işaretleyin.", editor.EffectText);

        editor.Fields.Single(field => field.Label == "Albüm").Picker!.Text = "Toplu Albüm";
        editor.Fields.Single(field => field.Label == "Yayın tarihi").Value = "2019-13";
        shell.Files.Image = cover;
        editor.ChooseArtworkCommand.Execute(null);
        shell.VisibleTexts();
        Assert.Equal("2 şarkıda değişecek: Albüm, Yayın tarihi, Kapak", editor.EffectText);
        shell.Capture("toplu-duzenleme");
        shell.Click("ApplyEdit");
        Assert.Equal("Gece Albümü", rows[0].Album);
        Assert.Contains("Tarih geçersiz.", shell.VisibleTexts());

        editor.Fields.Single(field => field.Label == "Yayın tarihi").Value = "2019-05";
        shell.Click("ApplyEdit");

        Assert.Equal(["Toplu Albüm", "Toplu Albüm", "Gece Albümü"], rows.Select(row => row.Album));
        Assert.Equal(["2019-05", "2019-05", ""], rows.Select(row => row.Fields.ReleaseDate));
        Assert.All(rows, row => Assert.Equal("Ana Sanatçı, Konuk", row.Artist));

        // Onay kaldırılınca satır yeniden düzenlenebilir.
        rows[2].IsApproved = false;
        Assert.Equal("3 şarkıyı düzenle", shell.ViewModel.Import.Editor!.Heading);
    }

    [AvaloniaFact]
    public async Task Artist_album_and_genres_are_chosen_from_the_list()
    {
        CreateSongs(2);
        using var shell = await OpenAsync();
        await PickFolderAsync(shell);
        shell.Find<ListBox>("ImportList").SelectedIndex = 0;
        shell.VisibleTexts();
        var pickers = shell.Find<ItemsControl>("EditorFields").GetVisualDescendants().OfType<ProfilePicker>().Where(picker => picker.IsVisible).ToList();
        Assert.Equal(4, pickers.Count);

        // Ok düğmesi, bir şey yazmadan bütün listeyi açar.
        var genres = pickers[3];
        genres.BringIntoView();
        shell.VisibleTexts();
        var model = (ProfilePickerViewModel)genres.DataContext!;
        shell.Click(genres.FindControl<Button>("ShowAll")!);
        Assert.True(genres.FindControl<Avalonia.Controls.Primitives.Popup>("SuggestionPopup")!.IsOpen);
        Assert.InRange(model.Suggestions.Count + model.Selected.Count, 48, 60);
        shell.Capture("ice-aktar-tur-listesi");
        model.PickCommand.Execute(model.Suggestions.Single(option => option.Label == "Hip Hop"));
        Assert.False(genres.FindControl<Avalonia.Controls.Primitives.Popup>("SuggestionPopup")!.IsOpen);

        // Kütüphanedeki sanatçı ve albüm kimliğiyle seçilir.
        var library = shell.Library;
        var artist = Pick(pickers[0]);
        var album = Pick(pickers[2]);
        shell.Click("ApplyEdit");
        var fields = shell.ViewModel.Import.Rows[0].Fields;
        Assert.Equal((artist.Name, album.Name, album.Id), (fields.PrimaryArtist, fields.Album, fields.AlbumId));
        Assert.Equal(artist.Id, fields.ChosenArtists[artist.Name]);
        Assert.Contains("Hip Hop", fields.Genres);
        shell.VisibleTexts();
        shell.Capture("ice-aktar-secili");

        static Mulip.Application.Library.ProfileRef Pick(ProfilePicker picker)
        {
            var model = (ProfilePickerViewModel)picker.DataContext!;
            model.ShowsAll = true;
            var option = model.Suggestions.First(option => option.Profile.Id is not null);
            model.PickCommand.Execute(option);
            return option.Profile;
        }
    }

    [AvaloniaFact]
    public async Task Files_can_be_dropped_anywhere_on_the_page()
    {
        CreateSongs(2);
        using var shell = await OpenAsync();
        var page = shell.Window.GetVisualDescendants().OfType<ImportView>().Single();
        var files = Directory.GetFiles(_music).Order().ToList();

        // Boş sayfada çerçevenin yazısız köşesi, dolu sayfada listenin altındaki ve sayfanın kenarındaki boşluk.
        await DropAsync(files[0], new(60, page.Bounds.Height - 60));
        await DropAsync(files[1], new(120, page.Bounds.Height / 2));
        var folder = Path.Combine(_root, "Diğer");
        await DropAsync(MediaFixture.CreateAudio(folder, "Kenar.flac", "flac", 0.5), new(4, page.Bounds.Height / 2));
        Assert.Equal(["Gece 1", "Gece 2", "Kenar"], shell.ViewModel.Import.Rows.Select(row => row.Title));

        async Task DropAsync(string path, Point place)
        {
            shell.VisibleTexts();
            using var file = (await shell.Window.StorageProvider.TryGetFileFromPathAsync(new Uri(path)))!;
            var data = new DataTransfer();
            data.Add(DataTransferItem.CreateFile(file));
            var point = page.TranslatePoint(place, shell.Window)!.Value;
            var count = shell.ViewModel.Import.Rows.Count;
            foreach (var type in new[] { RawDragEventType.DragEnter, RawDragEventType.DragOver, RawDragEventType.Drop })
            {
                shell.Window.DragDrop(point, type, data, DragDropEffects.Copy);
            }

            await shell.WaitAsync(() => shell.ViewModel.Import.Rows.Count == count + 1);
        }
    }

    private static RawInputModifiers RowKeys => ShellFixture.CommandKey | RawInputModifiers.Shift;

    [AvaloniaFact]
    public async Task Rows_can_be_reordered_by_dragging_and_keyboard()
    {
        CreateSongs(3);
        using var shell = await OpenAsync();
        await PickFolderAsync(shell);
        var list = shell.Find<ListBox>("ImportList");
        var handle = list.ContainerFromIndex(0)!.GetVisualDescendants().OfType<Border>().Single(border => border.Cursor is not null);
        var from = handle.TranslatePoint(new(10, 16), shell.Window)!.Value;
        var target = list.ContainerFromIndex(2)!;
        var to = target.TranslatePoint(new(20, target.Bounds.Height - 4), shell.Window)!.Value;

        shell.Window.MouseDown(from, MouseButton.Left);
        shell.Window.MouseMove(to);
        shell.Window.MouseUp(to, MouseButton.Left);
        shell.VisibleTexts();
        Assert.Equal(["Gece 2", "Gece 3", "Gece 1"], shell.ViewModel.Import.Rows.Select(row => row.Title));

        list.SelectedIndex = 2;
        list.ContainerFromIndex(2)!.Focus();
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowUp, RowKeys);
        Assert.Equal(["Gece 2", "Gece 1", "Gece 3"], shell.ViewModel.Import.Rows.Select(row => row.Title));

        // Odak satırda kalır; ikinci basış da çalışır.
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowUp, RowKeys);
        Assert.Equal(["Gece 1", "Gece 2", "Gece 3"], shell.ViewModel.Import.Rows.Select(row => row.Title));
    }

    [AvaloniaFact]
    public async Task Problems_in_selected_files_are_explained()
    {
        CreateSongs(1);
        var text = Path.Combine(_root, "notlar.txt");
        File.WriteAllText(text, "x");
        var broken = Path.Combine(_root, "bozuk.mp3");
        File.WriteAllText(broken, "x");
        using var shell = await OpenAsync();
        shell.Files.AudioFiles = [Directory.GetFiles(_music)[0], text, broken];

        shell.Click("PickFiles");
        await shell.WaitAsync(() => shell.ViewModel.Import is { IsScanning: false, HasRows: true });
        Assert.Equal("Desteklenmeyen dosya eklenmedi: notlar.txt. Okunamadı: bozuk.mp3.", shell.ViewModel.Import.Message);

        shell.Files.AudioFiles = [Directory.GetFiles(_music)[0]];
        shell.Click("PickFiles");
        await shell.WaitAsync(() => shell.ViewModel.Import.Message!.StartsWith("Zaten listede", StringComparison.Ordinal));
        Assert.Single(shell.ViewModel.Import.Rows);
    }

    [AvaloniaFact]
    public async Task Stopped_import_offers_three_choices_and_can_be_undone()
    {
        CreateSongs(8, seconds: 20);
        using var shell = await OpenAsync();
        await PickFolderAsync(shell);
        shell.Click("ApproveAll");
        shell.Click("StartImport");
        shell.VisibleTexts();
        shell.Capture("ice-aktar-ilerleme");
        shell.Click("StopImport");
        await shell.WaitAsync(() => shell.ViewModel.Import.IsPaused);

        var texts = shell.VisibleTexts();
        Assert.Contains("Kaldığı Yerden Devam Et", texts);
        Assert.Contains("Aktarılanlarla Bitir", texts);
        Assert.Contains("Bütün Oturumu Geri Al", texts);
        shell.Capture("ice-aktar-duraklatildi");

        shell.Click("RollBackImport");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.ViewModel.Import.IsEmpty);
        Assert.Equal(12, shell.Library.Songs.Count);
        Assert.Equal(8, Directory.GetFiles(_music).Length);
    }

    [AvaloniaFact]
    public async Task Interrupted_import_is_announced_on_the_next_launch()
    {
        CreateSongs(6, seconds: 20);
        using (var shell = await OpenAsync())
        {
            await PickFolderAsync(shell);
            shell.Click("ApproveAll");
            shell.Click("StartImport");
            await shell.WaitAsync(() => shell.ViewModel.Import.HasSession);
        }

        using var reopened = await ShellFixture.OpenAsync(root: Path.Combine(_root, "MulipData"));
        Assert.Contains(reopened.VisibleTexts(), text => text.StartsWith("Yarıda kalan bir içe aktarma var.", StringComparison.Ordinal));
        reopened.ViewModel.SelectedNavigationItem = reopened.Page(AppPage.Import);
        reopened.Click("ResumeImport");
        await FinishedAsync(reopened);
        Assert.Equal(18, reopened.Library.Songs.Count);
    }

    /// <summary>Şifreli hesap, şifresiz hesabın yaptığını yapar; klasöründe açık müzik, video, ad veya kaynak yolu bulunmaz.</summary>
    [AvaloniaFact]
    public async Task Encrypted_account_imports_plays_and_exports_music_and_video()
    {
        CreateSongs(2);
        MediaFixture.RequireVideoEncoder();
        var video = Path.Combine(_root, "GizliVideo.mkv");
        MediaFixture.Run("-f", "lavfi", "-i", "testsrc2=s=640x360:r=25:d=4", "-f", "lavfi", "-i", "sine=d=4", "-c:v", "mpeg4", "-q:v", "4", video);
        using var shell = await ShellFixture.StartAsync(root: Path.Combine(_root, "MulipData"));
        shell.Welcome.ShowCreate();
        var create = (CreateAccountViewModel)shell.Welcome.Step!;
        create.Name = "Ada";
        (create.Password.Password, create.Password.Repeated) = ("ana parola 1", "ana parola 1");
        (create.BackupPassword.Password, create.BackupPassword.Repeated) = ("yedek parola", "yedek parola");
        await shell.CompleteCreateFormAsync();
        var key = (RecoveryKeyViewModel)shell.Welcome.Step!;
        key.Key.IsConfirmed = true;
        key.CreateCommand.Execute(null);
        await shell.WaitForLibraryAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Import);
        await PickFolderAsync(shell);
        shell.Click("ApproveAll");

        // Eski sürümlerin hesabı açamayacağı ilk eklemeden önce söylenir; vazgeçen hiçbir şeyi değiştirmez.
        shell.Click("StartImport");
        await shell.WaitAsync(() => shell.Dialogs.IsOpen);
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Hesap yeni biçime geçecek; Mulip 1.0.1", StringComparison.Ordinal));
        shell.Capture("sifreli-hesap-ilk-muzik");
        shell.Click("CancelDialog");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.True(shell.Host.Account!.Media.ChangesAccountFormat);
        Assert.Equal(2, shell.ViewModel.Import.Rows.Count);

        shell.Click("StartImport");
        await shell.WaitAsync(() => shell.Dialogs.IsOpen);
        shell.Click("ConfirmDialog");
        await FinishedAsync(shell);
        Assert.Contains("2 başarılı, 0 başarısız, 0 bekliyor", shell.VisibleTexts());
        Assert.False(shell.Host.Account.Media.ChangesAccountFormat);
        shell.Click("GoToLibrary");
        shell.VisibleTexts();

        // Bildirim bir kez gösterilir; video sorusuz eklenir.
        shell.Files.Videos = [video];
        var song = shell.Library.Songs[0].Id;
        await shell.Library.List.Actions.Videos.AddAsync([song]);
        Assert.False(shell.Dialogs.IsOpen);
        await shell.WaitAsync(() => shell.Library.List.Actions.Videos.Videos.Count == 1);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Videos);
        shell.VisibleTexts();
        shell.Capture("sifreli-hesap-videolar");
        shell.ViewModel.Video.Open(shell.Library.List.Actions.Videos.Videos[0].Id, song);
        Assert.Null(Assert.Single(shell.VideoPlayers.Opened).Request.Source.Path);
        shell.ViewModel.Video.CloseCommand.Execute(null);

        var media = shell.Host.Account.Media;
        await using (var audio = media.OpenAudio(media.List()[0]))
        {
            Assert.True(audio.Length > 10_000);
        }

        shell.Files.Target = Path.Combine(_root, "dışarı.mp3");
        var export = shell.Library.List.Actions.Exports.RunAsync([song]);
        await shell.WaitAsync(() => shell.Dialogs.IsOpen);
        Assert.Contains(shell.VisibleTexts(), text => text.EndsWith("Oluşan dosyalar şifresizdir.", StringComparison.Ordinal));
        shell.Click("StartExport");
        await shell.WaitAsync(() => export.IsCompleted);
        Assert.True(new FileInfo(shell.Files.Target).Length > 10_000);

        var folder = shell.Host.Account.Folder;
        shell.Click("LeaveWorkspace");
        await shell.WaitForCloseAsync();
        byte[][] secrets = [.. new[] { "Gece", "GizliVideo", "Müzik", "LAME", "Lavf", "ftyp", "moof", "JFIF" }.Select(Encoding.UTF8.GetBytes)];
        foreach (var file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            var content = await File.ReadAllBytesAsync(file, TestContext.Current.CancellationToken);
            Assert.All(secrets, secret => Assert.Equal(-1, content.AsSpan().IndexOf(secret)));
        }
    }

    private async Task<ShellFixture> OpenAsync()
    {
        var shell = await ShellFixture.OpenAsync(root: Path.Combine(_root, "MulipData"));
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Import);
        shell.VisibleTexts();
        return shell;
    }

    private async Task PickFolderAsync(ShellFixture shell)
    {
        shell.Files.Folder = _music;
        shell.Click("PickFolder");
        await shell.WaitAsync(() => shell.ViewModel.Import is { IsScanning: false, HasRows: true });
    }

    private static Task FinishedAsync(ShellFixture shell) => shell.WaitAsync(() => shell.ViewModel.Import.IsFinished);

    private void CreateSongs(int count, double seconds = 2)
    {
        var cover = Path.Combine(_root, "kapak.png");
        MediaFixture.Run("-f", "lavfi", "-i", "testsrc=s=300x300", "-frames:v", "1", cover);
        for (var index = 1; index <= count; index++)
        {
            var file = MediaFixture.CreateAudio(_music, $"{index:00}.mp3", "libmp3lame", seconds, 300 + (index * 40));
            MediaFixture.Tag(file, track =>
            {
                track.Title = $"Gece {index}";
                track.Artist = $"Ana Sanatçı{Settings.DisplayValueSeparator}Konuk";
                track.Album = "Gece Albümü";
                track.TrackNumber = index;
                track.Genre = "Pop";
                track.EmbeddedPictures.Add(PictureInfo.fromBinaryData(File.ReadAllBytes(cover), PictureInfo.PIC_TYPE.Front));
            });
        }
    }
}
