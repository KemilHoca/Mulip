using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Sözlerin eklenmesi, eşlenmesi, izlenmesi ve sağ panel sekmeleri; gerçek düğmelerle.</summary>
public sealed class LyricsUiTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => ShellFixture.DeleteFolder(_folder);

    [AvaloniaFact]
    public async Task Lyrics_are_written_timed_while_playing_and_followed()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        ShowTab(shell, SidePanelTab.Lyrics);
        Assert.Contains("Bu şarkının sözü yok. Elle yazabilir, TXT veya LRC dosyasından alabilirsiniz.", shell.VisibleTexts());

        shell.Click("AddLyrics");
        shell.Find<TextBox>("LyricsBox").Text = "Birinci satır\nİkinci satır\n\nÜçüncü satır\nDördüncü satır\nBeşinci satır\nAltıncı satır";
        shell.Click(shell.Find<RadioButton>("TimeMode"));
        foreach (var _ in Enumerable.Range(0, 6))
        {
            shell.Engine.Advance(TimeSpan.FromSeconds(2));
            shell.Click("Stamp");
        }

        shell.Capture("soz-duzenleyici");
        shell.Click("NudgeBack");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen && shell.Player.Lyrics.Lines.Count == 7);
        var version = Assert.Single(shell.Service.Current.Lyrics, lyrics => lyrics.SongId == song);
        Assert.Equal((song, true, ""), (version.SongId, version.IsSynced, version.Name));
        Assert.Equal([2, 4, -1, 6, 8, 10, 11.9], shell.Player.Lyrics.Lines.Select(line => Math.Round(line.Start?.TotalSeconds ?? -1, 1)));

        // Boş satır kıta arasıdır; komşu satır sayılmaz.
        shell.Player.SeekCommand.Execute(5.0);
        shell.Player.Lyrics.Follow();
        Assert.Equal([false, true, false, false, false, false, false], shell.Player.Lyrics.Lines.Select(line => line.IsActive));

        // Çalan satır beyaz, söylenmiş satır gri, sıradakiler siyah; uzaklaştıkça solar (boş kıta satırı sayılmaz).
        Assert.Equal([1, 1, 1, 1, 0.8, 0.62, 0.45], shell.Player.Lyrics.Lines.Select(line => line.Fade));
        Assert.Equal([true, false, false, false, false, false, false], shell.Player.Lyrics.Lines.Select(line => line.IsSung));
        Assert.All(shell.Player.Lyrics.Lines, line => Assert.False(line.IsPlain));
        shell.Capture("sozler-panel");
        var view = shell.Window.GetVisualDescendants().OfType<LyricsView>().Single();
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shell.VisibleTexts();
        var colors = view.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("lyric"))
            .Select(button => ((ISolidColorBrush)button.GetVisualDescendants().OfType<TextBlock>().Single().Foreground!).Color).ToList();
        Assert.Equal([Color.Parse("#C8CCD2"), Colors.White, Colors.Black, Colors.Black, Colors.Black, Colors.Black, Colors.Black], colors);

        // Bütün satırlar aynı boydadır; çalan satır büyümez.
        Assert.Single(view.GetVisualDescendants().OfType<Button>().Where(button => button.Classes.Contains("lyric"))
            .Select(button => button.GetVisualDescendants().OfType<TextBlock>().Single().FontSize).Distinct());

        // Satıra tıklamak o ana gider; elle kaydırmak takibi bırakır, düğme geri getirir.
        shell.Click(view.GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("lyric") && button.IsEnabled));
        Assert.Equal(2, shell.Player.PositionSeconds, 1);
        var center = view.TranslatePoint(new Point(80, 150), shell.Window)!.Value;
        shell.Window.MouseWheel(center, new Vector(0, -1));
        Assert.False(shell.Player.Lyrics.IsFollowing);
        shell.VisibleTexts();
        shell.Click("ReturnToActive");
        Assert.True(shell.Player.Lyrics.IsFollowing);
    }

    [AvaloniaFact]
    public async Task Lrc_file_is_loaded_exported_and_versions_are_chosen()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        ShowTab(shell, SidePanelTab.Lyrics);
        shell.Files.Lyrics = Path.Combine(_folder, "a.lrc");
        await File.WriteAllTextAsync(shell.Files.Lyrics, "[ar:Şule]\n[00:01.00]Çığlık\n[00:03.50]Gece", TestContext.Current.CancellationToken);
        shell.Click("AddLyrics");
        shell.Click("ImportLyrics");
        await shell.WaitAsync(() => ((LyricsEditorViewModel)shell.Dialogs.Current!).Rows.Count == 2);
        Assert.True(((LyricsEditorViewModel)shell.Dialogs.Current!).IsTiming);
        shell.Click("SaveForm");
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 2);

        // İkinci sürüm ayrı dildedir; seçilince o gösterilir.
        shell.Player.Lyrics.AddCommand.Execute(null);
        shell.VisibleTexts();
        shell.Find<TextBox>("LyricsName").Text = "Çeviri";
        shell.Find<TextBox>("LyricsLanguage").Text = "İngilizce";
        shell.Find<TextBox>("LyricsBox").Text = "Scream";
        shell.Click("SaveForm");
        await shell.WaitAsync(() => shell.Player.Lyrics.HasManyVersions && !shell.Dialogs.IsOpen);
        shell.Player.Lyrics.SelectedVersion = shell.Player.Lyrics.Versions[1];
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 1);
        Assert.Contains("Çeviri · İngilizce", shell.VisibleTexts());
        shell.Player.Lyrics.SelectedVersion = shell.Player.Lyrics.Versions[0];
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 2);

        // Sürüm kutusundan art arda seçim her seferinde çalışır; arada oynatıcı ilerler (kullanıcının bildirdiği hata).
        var box = shell.Find<ComboBox>("LyricsVersions");
        foreach (var (index, lines) in new[] { (1, 1), (0, 2), (1, 1), (0, 2) })
        {
            shell.Player.Tick();
            shell.VisibleTexts();
            box.SelectedIndex = index;
            await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == lines);
            shell.Player.Tick();
            shell.VisibleTexts();
            Assert.Equal(index, box.SelectedIndex);
        }

        shell.Files.LyricsTarget = Path.Combine(_folder, "cikti.lrc");
        await shell.Player.Lyrics.ExportCommand.ExecuteAsync(null);
        Assert.Equal("[ar:Şule]\r\n[00:01.00]Çığlık\r\n[00:03.50]Gece\r\n",
            await File.ReadAllTextAsync(shell.Files.LyricsTarget, TestContext.Current.CancellationToken));

        _ = shell.Player.Lyrics.DeleteCommand.ExecuteAsync(null);
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 1);
        Assert.Equal((TrashKind.Lyrics, "Orijinal", "Şehrin Şarkısı"), (shell.Trash.Items[0].Kind, shell.Trash.Items[0].Title, shell.Trash.Items[0].Detail));
        await shell.Trash.RestoreCommand.ExecuteAsync(shell.Trash.Items[0]);
        Assert.Equal(2, LibraryIndex.Of(shell.Service.Current).LyricsOf(song).Count());
    }

    [AvaloniaFact]
    public async Task Unsaved_lyrics_are_not_lost_without_asking()
    {
        using var shell = await ShellFixture.OpenAsync();
        Play(shell);
        ShowTab(shell, SidePanelTab.Lyrics);
        shell.Click("AddLyrics");
        shell.Click("CancelForm");
        Assert.False(shell.Dialogs.IsOpen);

        shell.Click("AddLyrics");
        shell.Find<TextBox>("LyricsBox").Text = "Yarım kalan";
        shell.Click("CancelForm");
        Assert.True(shell.Dialogs.IsOpen);
        shell.Capture("soz-kaydetmeden");
        shell.Click("KeepEditing");
        Assert.Equal("Yarım kalan", shell.Find<TextBox>("LyricsBox").Text);

        // Anlaşılmayan zaman eski değeri silmez.
        var editor = (LyricsEditorViewModel)shell.Dialogs.Current!;
        shell.Click(shell.Find<RadioButton>("TimeMode"));
        editor.Rows[0].TimeText = "abc";
        editor.CommitTime(editor.Rows[0]);
        Assert.Equal(("", "Zamanı 1:23 veya 1:23.45 biçiminde yazın."), (editor.Rows[0].TimeText, editor.Error));
        editor.Rows[0].TimeText = "0:07,5";
        editor.CommitTime(editor.Rows[0]);
        Assert.Equal("00:07.50", editor.Rows[0].TimeText);

        // Çalışma alanı kapanırken kutu ekranda kalmaz.
        await shell.Host.CloseAsync();
        Assert.False(shell.Dialogs.IsOpen);
    }

    [AvaloniaFact]
    public async Task Side_panel_tabs_are_ordered_and_hidden_in_settings()
    {
        using var shell = await ShellFixture.OpenAsync();
        Play(shell);
        Assert.Equal(["Şimdi Çalıyor", "Kuyruk", "Şarkı Sözleri", "Sanatçı"], shell.ViewModel.Tabs.Select(tab => tab.Title));
        ShowTab(shell, SidePanelTab.Artist);
        Assert.Contains("Kuzey Atölyesi", shell.VisibleTexts());
        shell.Capture("sanatci-panel");

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Settings);
        shell.VisibleTexts();
        var rows = shell.Find<ItemsControl>("SidePanelRows");
        rows.BringIntoView();
        shell.VisibleTexts();
        shell.Click(rows.GetVisualDescendants().OfType<CheckBox>().ElementAt(1));
        Assert.Equal(["Şimdi Çalıyor", "Şarkı Sözleri", "Sanatçı"], shell.ViewModel.Tabs.Select(tab => tab.Title));
        shell.VisibleTexts();
        shell.Click(rows.GetVisualDescendants().OfType<Button>().Last(button => button.Classes.Contains("up") && button.IsEnabled));
        Assert.Equal([SidePanelTab.NowPlaying, SidePanelTab.Artist, SidePanelTab.Lyrics], shell.Store.Saved!.SidePanelTabs);
        Assert.Equal(SidePanelTab.Artist, shell.ViewModel.SelectedTab!.Kind);
        shell.Capture("ayarlar-panel");

        // Kuyruk düğmesi gizlenen sekmeyi geri getirir.
        await shell.ViewModel.ToggleQueueCommand.ExecuteAsync(null);
        Assert.Equal(SidePanelTab.Queue, shell.ViewModel.SelectedTab!.Kind);
    }

    [AvaloniaFact]
    public async Task Full_screen_shows_lyrics_or_queue()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        var draft = new Application.Lyrics.LyricsDraft("", "", "", Core.Lyrics.LrcFormat.Parse(
            string.Join('\n', Enumerable.Range(1, 40).Select(i => $"[00:{i:00}.00]Gecenin içinden geçen {i}. satır"))));
        shell.Player.Lyrics.AddCommand.Execute(null);
        shell.VisibleTexts();
        var editor = (LyricsEditorViewModel)shell.Dialogs.Current!;
        editor.PlainText = Core.Lyrics.LrcFormat.Write(draft.Text);
        shell.Files.Lyrics = Path.Combine(_folder, "uzun.lrc");
        await File.WriteAllTextAsync(shell.Files.Lyrics, editor.PlainText, TestContext.Current.CancellationToken);
        await editor.ImportCommand.ExecuteAsync(null);
        await editor.SaveCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 40);

        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.VisibleTexts();
        shell.Click("FullScreenLyrics");
        shell.Player.SeekCommand.Execute(20.5);
        shell.Player.Lyrics.Follow();
        shell.VisibleTexts();
        await Task.Delay(400, TestContext.Current.CancellationToken);
        shell.Capture("sozler-tam-ekran");

        // Aktif satır görünen alanın ortasına yakındır.
        var view = shell.Window.GetVisualDescendants().OfType<LyricsView>().Single(item => item.Classes.Contains("large"));
        AssertActiveLineCentered();
        shell.Window.Width = 1600;
        await AssertStageCenteredAsync("LyricsPanel");
        // Kuyruk soldan açılır, sözler açık kalır; ikisi birlikteyken kapak ortadadır.
        shell.Click("FullScreenQueue");
        Assert.True(shell.Player.IsFullScreenLyricsOpen);
        Assert.True(shell.Player.IsFullScreenQueueOpen);
        Assert.Equal(song, shell.Player.Song!.Id);
        await AssertStageCenteredAsync("QueuePanel");
        await AssertStageCenteredAsync("LyricsPanel");
        shell.Capture("tam-ekran-sira-ve-sozler");

        // Panel genişliği değişince satırlar yeniden sarılır; çalan satır yine görünen alanın ortasına yakındır.
        AssertActiveLineCentered();

        shell.Click("FullScreenLyrics");
        Assert.False(shell.Player.IsFullScreenLyricsOpen);
        await AssertStageCenteredAsync("QueuePanel");

        // Dar pencerede paneller daralır; kapak yine panellerin altına girmez.
        shell.Click("FullScreenLyrics");
        shell.Window.Width = 1240;
        await AssertStageCenteredAsync("QueuePanel");
        await AssertStageCenteredAsync("LyricsPanel");
        Assert.InRange(shell.Find<Control>("LyricsPanel").Bounds.Width, 260, 459);

        // Önce panel daralır, kapak boyunu korur; panel sınırına (260) gelmeden kapak küçülmez.
        var artwork = shell.Find<Viewbox>("FrontArtwork");
        var full = artwork.Bounds.Width;
        foreach (var width in (int[])[1240, 1150, 1080, 1000, 900])
        {
            shell.Window.Width = width;
            await AssertStageCenteredAsync("LyricsPanel");
            Assert.True(
                artwork.Bounds.Width >= full - 1 || shell.Find<Control>("LyricsPanel").Bounds.Width < 261,
                $"{width}: kapak {artwork.Bounds.Width}, panel {shell.Find<Control>("LyricsPanel").Bounds.Width}");
        }

        Assert.True(artwork.Bounds.Width < full);
        shell.Capture("tam-ekran-dar");

        void AssertActiveLineCentered()
        {
            var line = view.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("active") && button.Classes.Contains("lyric"));
            var middle = line.TranslatePoint(new Point(0, line.Bounds.Height / 2), view)!.Value.Y;
            Assert.InRange(middle, view.Bounds.Height * 0.3, view.Bounds.Height * 0.7);
        }

        // Panel açılınca kapak ve yazılar ortada kalır, panelin altına girmez. Sözler sağda, sıra soldadır (karar: 18.12.2026).
        async Task AssertStageCenteredAsync(string panelName)
        {
            shell.Settle();
            await Task.Delay(400, TestContext.Current.CancellationToken);
            shell.Settle();
            var area = shell.Find<Panel>("StageArea");
            var stage = shell.Find<Grid>("Stage");
            var panel = shell.Find<Control>(panelName);
            var left = stage.TranslatePoint(default, area)!.Value.X;
            var right = left + stage.Bounds.Width;
            Assert.Equal(area.Bounds.Width / 2, (left + right) / 2, 1);
            var panelLeft = panel.TranslatePoint(default, area)!.Value.X;
            if (panelName == "QueuePanel")
            {
                Assert.True(panelLeft < 1 && left >= panelLeft + panel.Bounds.Width - 0.5, $"{panelName}: {left}");
            }
            else
            {
                Assert.True(right <= panelLeft + 0.5, $"{panelName}: {right}");
            }
        }
    }

    [AvaloniaFact]
    public async Task Demo_comes_with_synced_lyrics_in_two_languages()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], shell.Service.Current.Songs.Single(item => item.Title == "İlk Işık").Id);
        ShowTab(shell, SidePanelTab.Lyrics);
        await shell.WaitAsync(() => shell.Player.Lyrics.Lines.Count == 9);
        Assert.Equal(["Orijinal · Türkçe", "Çeviri · English"], shell.Player.Lyrics.Versions.Select(version => version.Label));
        shell.Player.SeekCommand.Execute(11.0);
        shell.Player.Lyrics.Follow();
        Assert.Equal("Adımlarım hafifledi", shell.Player.Lyrics.Lines[shell.Player.Lyrics.ActiveIndex].Text);
        shell.ViewModel.Settings.Theme = ThemeMode.Light;
        shell.VisibleTexts();
        await Task.Delay(300, TestContext.Current.CancellationToken);
        shell.Capture("sozler-acik-tema");
    }

    [Theory]
    [InlineData("#000000")]
    [InlineData("#FFFFFF")]
    [InlineData("#FF0000")]
    [InlineData("#0000FF")]
    [InlineData("#FFFF00")]
    [InlineData("#00A878")]
    [InlineData("#123456")]
    public void Every_cover_gives_a_tone_readable_with_white_and_black(string cover)
    {
        var tone = LyricsTone.From(Color.Parse(cover));
        Assert.True(LyricsTone.Contrast(tone, Colors.White) >= 4.5, $"{cover} → {tone} beyaz {LyricsTone.Contrast(tone, Colors.White):0.00}");
        Assert.True(LyricsTone.Contrast(tone, Colors.Black) >= 4.5, $"{cover} → {tone} siyah {LyricsTone.Contrast(tone, Colors.Black):0.00}");
        Assert.True(LyricsTone.Contrast(tone, Color.Parse("#F0F2F4")) >= 3);
    }

    /// <returns>Çalan şarkının kimliği.</returns>
    private static Guid Play(ShellFixture shell)
    {
        var song = shell.Service.Current.Songs.Single(item => item.Title == "Şehrin Şarkısı").Id;
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], song);
        shell.Player.Tick();
        return song;
    }

    private static void ShowTab(ShellFixture shell, SidePanelTab tab)
    {
        shell.ViewModel.SelectedTab = shell.ViewModel.Tabs.Single(item => item.Kind == tab);
        shell.VisibleTexts();
    }
}
