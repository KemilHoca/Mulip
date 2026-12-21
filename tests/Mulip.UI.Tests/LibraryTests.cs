using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Infrastructure.Storage;

namespace Mulip.UI.Tests;

/// <summary>Rubrikteki işlemleri gerçek düğme ve alanlarla, gerçek JSON dosyası üzerinde dener.</summary>
public sealed class LibraryTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private string LibraryFile => new MulipDataPaths(_root).DemoLibraryFile;

    public void Dispose() => ShellFixture.DeleteFolder(_root);

    [AvaloniaFact]
    public async Task Add_button_opens_the_import_page()
    {
        using var shell = await OpenAsync();
        shell.Click("AddSong");
        Assert.IsType<ImportViewModel>(shell.ViewModel.CurrentPage);
        Assert.False(shell.Dialogs.IsOpen);
    }

    [AvaloniaFact]
    public async Task Added_song_is_listed_and_saved()
    {
        using (var shell = await OpenAsync())
        {
            await AddAsync(shell, "Iğdır'ın Çiçeği", "Yeni Topluluk", "3:45");
            Assert.Contains("13 şarkı", shell.VisibleTexts());
            Assert.Contains("Iğdır'ın Çiçeği", await ReadFileAsync());
        }

        using var reopened = await OpenAsync();
        Assert.Contains(reopened.Library.Songs, song => song is { Title: "Iğdır'ın Çiçeği", Artist: "Yeni Topluluk", Duration: "3:45" });
    }

    [AvaloniaFact]
    public async Task Invalid_form_stays_open_with_messages_and_saves_nothing()
    {
        using var shell = await OpenAsync();
        await AddAsync(shell, "Dosyasız", "", "3:00");
        var before = await ReadSongsAsync();
        SelectRow(shell, 0);
        shell.Click("UpdateSong");
        shell.Find<TextBox>("TitleBox").Text = "";
        shell.Find<TextBox>("DurationBox").Text = "-3:00";

        shell.Click("SaveForm");

        await shell.WaitAsync(() => Form(shell).TitleError is not null);
        var texts = shell.VisibleTexts();
        Assert.Contains("Şarkı adını yazın.", texts);
        Assert.Contains(texts, text => text.StartsWith("Süre geçersiz.", StringComparison.Ordinal));
        Assert.Equal(before, await ReadSongsAsync());
        shell.Capture("form-hatali");

        shell.Click("CancelForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Equal(13, shell.Library.Songs.Count);
    }

    [AvaloniaFact]
    public async Task Update_and_delete_are_disabled_with_a_hint_until_a_song_is_selected()
    {
        using var shell = await OpenAsync();
        var update = shell.Find<Button>("UpdateSong");
        var delete = shell.Find<Button>("DeleteSong");

        Assert.False(update.IsEffectivelyEnabled);
        Assert.False(delete.IsEffectivelyEnabled);
        Assert.Equal("Önce listeden bir şarkı seçin", ToolTip.GetTip(delete));
        shell.Click(delete);
        Assert.False(shell.Dialogs.IsOpen);

        SelectRow(shell, 0);

        Assert.True(update.IsEffectivelyEnabled);
        Assert.True(delete.IsEffectivelyEnabled);
        Assert.Null(ToolTip.GetTip(delete));
    }

    [AvaloniaFact]
    public async Task Selecting_a_song_shows_its_details()
    {
        using var shell = await OpenAsync();

        SelectRow(shell, 1);

        var song = shell.Library.SelectedSong!;
        Assert.Equal(("Gece Yolu", "Sessiz Harita", "0:32"), (song.Title, song.Artist, song.Duration));
        Assert.True(shell.Find<StackPanel>("SongDetails").IsVisible);
        shell.Capture("ayrinti");
    }

    [AvaloniaFact]
    public async Task Update_changes_the_selected_one_of_two_same_named_songs()
    {
        using var shell = await OpenAsync();
        SelectRow(shell, 1);
        var selected = shell.Library.SelectedSong!;
        var other = shell.Library.Songs[0];

        shell.Click("UpdateSong");
        Assert.Equal("Gece Yolu", shell.Find<TextBox>("TitleBox").Text);
        Assert.Equal("0:32", shell.Find<TextBox>("DurationBox").Text);
        Assert.Equal("Sessiz Harita", Form(shell).ArtistName);
        shell.Find<TextBox>("TitleBox").Text = "Sabah Yolu";
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        Assert.Equal(("Sabah Yolu", "Sessiz Harita"),
            (shell.Library.SelectedSong!.Title, shell.Library.SelectedSong.Artist));
        Assert.Equal(selected.Id, shell.Library.SelectedSong.Id);
        Assert.Contains(other, shell.Library.Songs);
        Assert.Contains("“Sabah Yolu” güncellendi.", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Delete_with_filter_open_removes_exactly_the_selected_song()
    {
        using var shell = await OpenAsync();
        await SearchAsync(shell, "gece yolu", expected: 2);
        SelectRow(shell, 1);
        var selected = shell.Library.SelectedSong!;
        var other = shell.Library.Songs[0];

        shell.Click("DeleteSong");
        Assert.Contains("Şarkı silinsin mi?", shell.VisibleTexts());
        Assert.Contains(shell.VisibleTexts(), text => text.Contains("“Gece Yolu” (Sessiz Harita)"));
        shell.Capture("silme-onayi");
        shell.Click("CancelDialog");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Equal(2, shell.Library.Songs.Count);

        shell.Click("DeleteSong");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Library.Songs.Count == 1);

        Assert.Equal(other, Assert.Single(shell.Library.Songs));
        Assert.Equal(selected.Id, Assert.Single(shell.Trash.Items).Id);
        Assert.Null(shell.Library.SelectedSong);
        Assert.False(shell.Find<Button>("DeleteSong").IsEffectivelyEnabled);
    }

    [AvaloniaFact]
    public async Task Selection_follows_the_song_not_the_row_number()
    {
        using var shell = await OpenAsync();
        SelectRow(shell, 1);
        var selected = shell.Library.SelectedSong!;

        shell.Library.SelectedArtistFilter = shell.Library.ArtistFilters.Single(filter => filter.Label.StartsWith("Sessiz"));
        shell.VisibleTexts();
        Assert.Equal(0, shell.Find<ListBox>("SongList").SelectedIndex);
        Assert.Equal(selected, shell.Library.SelectedSong);

        // Seçili şarkı artık görünmüyorsa seçim kalkar; görünmeyen kayıt silinemez.
        await SearchAsync(shell, "iskele", expected: 1);
        Assert.Null(shell.Library.SelectedSong);
        Assert.Equal(-1, shell.Find<ListBox>("SongList").SelectedIndex);
    }

    [AvaloniaFact]
    public async Task Search_filter_and_clear_work_together()
    {
        using var shell = await OpenAsync();
        Assert.False(shell.Find<Button>("ClearFilters").IsVisible);

        await SearchAsync(shell, "sarki", expected: 1);
        Assert.Contains("12 şarkıdan 1 tanesi gösteriliyor", shell.VisibleTexts());

        await SearchAsync(shell, "olmayan", expected: 0);
        Assert.Contains("Sonuç bulunamadı", shell.VisibleTexts());

        shell.Click("ClearFilters");
        Assert.Equal(12, shell.Library.Songs.Count);
        Assert.Equal("", shell.Find<TextBox>("SearchBox").Text);

        // Sanatçı seçimi Filtreler düğmesinin altındadır ve sayıya girer.
        shell.Click("MoreFilters");
        shell.Find<ComboBox>("ArtistFilter").SelectedIndex = 1;
        shell.VisibleTexts();
        Assert.Equal("Filtreler (1)", shell.Library.FilterText);
        var artist = shell.Library.SelectedArtistFilter!;
        Assert.NotNull(artist.ArtistId);
        Assert.All(shell.Library.Songs, song => Assert.StartsWith(song.Artist, artist.Label));
        Assert.InRange(shell.Library.Songs.Count, 1, 11);

        // Açık panelin dışına ilk tıklama yalnız paneli kapatır; bu yüzden önce kapatılır.
        shell.Find<Button>("MoreFilters").Flyout!.Hide();
        shell.Click("ClearFilters");
        Assert.Equal(12, shell.Library.Songs.Count);
        Assert.Null(shell.Library.SelectedArtistFilter?.ArtistId);
        Assert.Equal("Filtreler", shell.Library.FilterText);
        if (!shell.Find<Button>("MoreFilters").Flyout!.IsOpen)
        {
            shell.Click("MoreFilters");
        }

        shell.VisibleTexts();
        Assert.Equal(0, shell.Find<ComboBox>("ArtistFilter").SelectedIndex);
        shell.Find<Button>("MoreFilters").Flyout!.Hide();
    }

    [AvaloniaFact]
    public async Task Ambiguous_artist_name_asks_the_user()
    {
        using var shell = await OpenAsync();
        SelectRow(shell, 0);
        shell.Click("UpdateSong");
        var title = Form(shell).SongTitle;
        Form(shell).ArtistName = "Kuzey Atölyesi";
        Assert.Equal(3, Form(shell).ArtistChoices.Count);
        Assert.Null(Form(shell).SelectedArtist);

        shell.Click("SaveForm");
        await shell.WaitAsync(() => Form(shell).ArtistError is not null);
        shell.Capture("sanatci-secimi");

        shell.Find<ComboBox>("ArtistChoice").SelectedIndex = 1;
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        Assert.Equal((title, "Kuzey Atölyesi"),
            (shell.Library.SelectedSong!.Title, shell.Library.SelectedSong.Artist));
    }

    [AvaloniaFact]
    public async Task Trash_page_restores_deletes_and_empties()
    {
        using var shell = await OpenAsync();
        for (var count = 1; count <= 3; count++)
        {
            SelectRow(shell, 0);
            shell.Click("DeleteSong");
            shell.Click("ConfirmDialog");
            await shell.WaitAsync(() => shell.Trash.Items.Count == count);
        }

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Trash);
        Assert.Contains("30 gün kaldı", shell.VisibleTexts());
        Assert.Equal(["İlk Işık", "Gece Yolu", "Gece Yolu"], shell.Trash.Items.Select(item => item.Title));
        shell.Capture("cop-kutusu");

        shell.Click(Buttons(shell, "Geri Yükle").First(button => button.DataContext is TrashRow));
        await shell.WaitAsync(() => shell.Trash.Items.Count == 2);
        Assert.Contains(shell.Library.Songs, song => song.Title == "İlk Işık");

        shell.Click(shell.Window.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("danger") && button.DataContext is TrashRow));
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Trash.Items.Count == 1);

        shell.Click("EmptyTrash");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Trash.IsEmpty);
        Assert.Contains("Çöp Kutusu boş", shell.VisibleTexts());
        Assert.False(shell.Find<Button>("EmptyTrash").IsEffectivelyEnabled);
        Assert.Equal(10, shell.Library.Songs.Count);
    }

    [AvaloniaFact]
    public async Task Demo_reset_needs_confirmation()
    {
        using var shell = await OpenAsync();
        await AddAsync(shell, "Geçici", "", "1:00");
        Assert.Equal("Bilinmeyen Sanatçı", shell.Library.Songs.Single(song => song.Title == "Geçici").Artist);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();

        shell.Click("ResetDemo");
        shell.Click("CancelDialog");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Equal(13, shell.Library.Songs.Count);

        shell.Click("ResetDemo");
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Library.Songs.Count == 12);
        Assert.DoesNotContain(shell.Library.Songs, song => song.Title == "Geçici");
    }

    [AvaloniaFact]
    public async Task Corrupt_library_offers_recovery_and_blocks_editing()
    {
        using (var shell = await OpenAsync())
        {
            await AddAsync(shell, "Bir", "", "1:00");
            await AddAsync(shell, "İki", "", "1:00");
        }

        await File.WriteAllTextAsync(LibraryFile, "{ bozuk", TestContext.Current.CancellationToken);
        using var broken = await OpenAsync();
        Assert.Contains("Kütüphane dosyası okunamadı", broken.VisibleTexts());
        Assert.False(broken.Find<Button>("AddSong").IsEffectivelyEnabled);
        Assert.Equal("{ bozuk", await ReadFileAsync());
        broken.Capture("bozuk-dosya");

        broken.Click("RestorePrevious");
        await broken.WaitAsync(() => broken.Library.IsReady);

        Assert.Equal(13, broken.Library.Songs.Count);
        Assert.Contains(broken.Library.Songs, song => song.Title == "Bir");
    }

    [AvaloniaFact]
    public async Task Deleted_library_file_opens_as_an_empty_list()
    {
        (await OpenAsync()).Dispose();
        File.Delete(LibraryFile);

        using var shell = await OpenAsync();

        Assert.Empty(shell.Library.Songs);
        Assert.Contains("Kütüphaneniz boş", shell.VisibleTexts());
        shell.Capture("bos-kutuphane");
    }

    [AvaloniaFact]
    public async Task Dialogs_work_with_the_keyboard()
    {
        using var shell = await OpenAsync();
        SelectRow(shell, 0);
        var add = shell.Find<Button>("UpdateSong");
        add.Focus();

        shell.Window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        shell.Window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
        shell.VisibleTexts();
        Assert.True(shell.Find<TextBox>("TitleBox").IsFocused);
        Assert.False(add.IsEffectivelyEnabled);

        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.True(add.IsFocused);
    }

    [AvaloniaFact]
    public async Task Language_change_updates_library_texts()
    {
        using var shell = await OpenAsync();

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        shell.Find<RadioButton>("EnglishLanguage").BringIntoView();
        shell.Click(shell.Find<RadioButton>("EnglishLanguage"));
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);

        Assert.Contains("12 songs", shell.VisibleTexts());
        Assert.Contains(shell.Library.Songs, song => song.Artist == "Unknown Artist");
    }

    private static SongFormViewModel Form(ShellFixture shell) =>
        Assert.IsType<SongFormViewModel>(shell.Dialogs.Current);

    private static void SelectRow(ShellFixture shell, int index)
    {
        shell.VisibleTexts();
        shell.Click(shell.Find<ListBox>("SongList").ContainerFromIndex(index)!);
    }

    private static IEnumerable<Button> Buttons(ShellFixture shell, string content) =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(shell.Window)
            .OfType<Button>().Where(button => Equals(button.Content, content));

    private static async Task SearchAsync(ShellFixture shell, string text, int expected)
    {
        shell.Find<TextBox>("SearchBox").Text = text;
        await shell.WaitAsync(() => shell.Library.HasActiveFilter && shell.Library.Songs.Count == expected);
    }

    /// <summary>Elle ekleme formu kaldırıldı; testler kaydı hizmet katmanından ekler (içe aktarmanın son adımı da budur).</summary>
    private static async Task AddAsync(ShellFixture shell, string title, string artist, string duration)
    {
        var count = shell.Library.Songs.Count;
        Assert.True((await shell.Service.AddSongAsync(new Mulip.Application.Library.SongDraft(title, artist, duration))).Succeeded);
        await shell.WaitAsync(() => shell.Library.Songs.Count == count + 1);
    }

    private Task<ShellFixture> OpenAsync() => ShellFixture.OpenAsync(root: _root);

    /// <summary>Yalnız şarkılar: albüm ses ölçümü arka planda aynı dosyaya yazabilir.</summary>
    private async Task<string> ReadSongsAsync() => JsonNode.Parse(await ReadFileAsync())!["songs"]!.ToJsonString();

    private Task<string> ReadFileAsync() => File.ReadAllTextAsync(LibraryFile, TestContext.Current.CancellationToken);
}
