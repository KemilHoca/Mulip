using System.IO.Compression;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Mulip.Application.Export;
using Mulip.Core.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

/// <summary>Demo'daki gerçek melodilerin menüden dışa aktarılması. FLAC, FFmpeg gerektirmez.</summary>
public sealed class MusicExportUiTests : IDisposable
{
    private readonly string _out = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => ShellFixture.DeleteFolder(_out);

    [AvaloniaFact]
    public async Task One_song_is_exported_as_one_file()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = shell.Service.Current.Media[0].SongId;
        var title = shell.Service.Current.NameOf(song)!;
        shell.Library.List.Select(song);
        shell.Files.Target = Path.Combine(_out, "tek.flac");

        shell.Library.List.ExportCommand.Execute(null);
        shell.Settle();
        var dialog = Assert.IsType<MusicExportViewModel>(shell.Dialogs.Current);
        dialog.Format = dialog.Formats.Single(format => format.Value == MusicFormat.Flac);
        Assert.Contains(shell.VisibleTexts(), text => text.Contains("şifresizdir", StringComparison.Ordinal));
        shell.Capture("muzik-disa-aktar");
        shell.Click("StartExport");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        Assert.Equal($"{ExportNames.Clean(title)}.flac", shell.Files.SuggestedName);
        Assert.True(File.Exists(Path.Combine(_out, "tek.flac")));
        Assert.Contains(shell.VisibleTexts(), text => text.StartsWith("Aktarıldı: tek.flac.", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public async Task Playlist_page_exports_a_zip_with_a_turkish_report()
    {
        using var shell = await ShellFixture.OpenAsync();
        var withFiles = shell.Service.Current.Media.Select(media => media.SongId).Take(2).ToList();
        var withoutFile = shell.Service.Current.Songs.First(song => shell.Service.Current.Media.All(media => media.SongId != song.Id)).Id;
        var list = (await shell.Service.AddPlaylistAsync(new("Dışa: aktar"), [.. withFiles, withoutFile])).Id!.Value;
        shell.Files.Target = Path.Combine(_out, "liste.zip");
        Navigate(shell, list);

        shell.Click("ExportDetail");
        shell.Settle();
        var dialog = Assert.IsType<MusicExportViewModel>(shell.Dialogs.Current);
        dialog.Format = dialog.Formats.Single(format => format.Value == MusicFormat.Flac);
        shell.Click("StartExport");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);

        Assert.Equal("Dışa aktar.zip", shell.Files.SuggestedName);
        Assert.Contains("3 şarkıdan 2 tanesi aktarıldı: liste.zip. Aktarılamayanlar ve nedenleri ZIP içindeki raporda.", shell.VisibleTexts());
        using var zip = ZipFile.OpenRead(Path.Combine(_out, "liste.zip"));
        Assert.Equal(3, zip.Entries.Count);
        using var reader = new StreamReader(zip.GetEntry("Dışa_Aktarma_Raporu.txt")!.Open());
        var report = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.Contains("Seçilen: 3, başarılı: 2, başarısız: 1", report);
        Assert.Contains($"{shell.Service.Current.NameOf(withoutFile)}: Şarkının müzik dosyası yok.", report);
        Assert.Equal("Müzik dışa aktarma", shell.ViewModel.Settings.Operations.Rows[0].Title);
    }

    private static void Navigate(ShellFixture shell, Guid playlist)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Playlists);
        shell.Settle();
        var page = Assert.IsType<CollectionPageViewModel>(shell.ViewModel.CurrentPage);
        page.Actions.OpenCommand.Execute(page.Cards.Single(card => card.Id == playlist && card.Kind == LibraryEntity.Playlist));
        shell.Settle();
    }
}
