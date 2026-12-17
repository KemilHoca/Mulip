using System.Diagnostics;
using Avalonia.Headless.XUnit;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

/// <summary>
/// Belge 05 §6 hedefleri, 10.000 şarkılık gerçek dosyalarla. Süreler bilgisayara bağlı olduğu için yalnız istenince çalışır:
/// <c>MULIP_PERFORMANCE=1</c>, Release derleme. Pencere ekrana çizilmez; ekran kartının payı ölçüme girmez.
/// </summary>
public sealed class PerformanceTests
{
    private const int SongCount = 10_000;

    private readonly List<string> _report = [];

    [AvaloniaFact]
    public async Task Ten_thousand_songs_stay_within_the_targets()
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("MULIP_PERFORMANCE") == "1", "MULIP_PERFORMANCE=1 tanımlı değil.");
        var root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
        try
        {
            using (var first = await ShellFixture.OpenAsync(root: root))
            {
                Assert.True((await first.Service.ReplaceAllAsync(CreateLibrary())).Succeeded);
            }

            for (var run = 1; run <= 3; run++)
            {
                await MeasureAsync(root, run);
            }
        }
        finally
        {
            ShellFixture.DeleteFolder(root);
        }

        var text = string.Join(Environment.NewLine, _report);
        await File.WriteAllTextAsync(Path.Combine(Path.GetTempPath(), "mulip-performance.txt"), text, TestContext.Current.CancellationToken);
        Assert.DoesNotContain("AŞILDI", text);
    }

    private async Task MeasureAsync(string root, int run)
    {
        // Pencerenin ilk kuruluşu test düzeneğine özgüdür ve ölçülmez; gerçek açılış süresi Belge 05 §6'dadır.
        using var shell = await ShellFixture.StartAsync(root: root);
        var watch = Stopwatch.StartNew();
        _ = shell.Welcome.OpenDemoAsync();
        await shell.WaitAsync(() => shell.Host.Shell is { Library.IsLoading: false });
        Report("Kütüphaneyi açma", 2000);

        // İlk bütünlük kontrolü arkada sürer; bu sırada uygulama kullanılır.
        await shell.WaitForLibraryAsync();
        Report("Arka plandaki ilk kontrol", int.MaxValue);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.Settle();
        Report("Kütüphane ekranı", 2000);
        Assert.Equal(SongCount, shell.Library.Songs.Count);

        // Yazma bekleme süresi (250 ms) aramanın içindedir; kullanıcı da onu bekler.
        shell.Library.SearchText = "sarkisi 99";
        await shell.WaitAsync(() => shell.Library.Songs.Count is > 0 and < SongCount);
        Report("Kütüphanede arama", 500);
        shell.Library.ClearFiltersCommand.Execute(null);
        await shell.WaitAsync(() => shell.Library.Songs.Count == SongCount);
        watch.Restart();

        shell.Library.SelectedArtistFilter = shell.Library.ArtistFilters[5];
        shell.Settle();
        Assert.InRange(shell.Library.Songs.Count, 1, 100);
        Report("Sanatçı filtresi", 300);
        shell.Library.ClearFiltersCommand.Execute(null);
        await shell.WaitAsync(() => shell.Library.Songs.Count == SongCount);
        watch.Restart();

        shell.Library.SelectedGenre = shell.Library.GenreFilters[1];
        shell.Settle();
        Report("Tür filtresi", 300);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Search);
        shell.Settle();
        watch.Restart();
        shell.ViewModel.Search.Text = "sarkisi 99";
        await shell.WaitAsync(() => shell.ViewModel.Search is { IsSearching: false, HasSongs: true });
        Report("Genel arama", 500);

        foreach (var page in (AppPage[])[AppPage.Artists, AppPage.Albums, AppPage.Statistics, AppPage.Home])
        {
            shell.ViewModel.SelectedNavigationItem = shell.Page(page);
            shell.Settle();
            Report($"Sayfa: {page}", 2000);
        }

        var added = await shell.Service.AddSongAsync(new SongDraft("Yeni", "", "3:00"));
        shell.Settle();
        Report("Şarkı ekleme ve kaydetme", 1000);
        Assert.True((await shell.Service.MoveToTrashAsync(added.Id!.Value)).Succeeded);
        Assert.True((await shell.Service.EmptyTrashAsync()).Succeeded);
        _report.Add($"{run}. çalıştırma bellek: {Process.GetCurrentProcess().WorkingSet64 >> 20} MB");

        void Report(string name, int limit)
        {
            var elapsed = watch.ElapsedMilliseconds;
            _report.Add($"{run}. çalıştırma {name}: {elapsed} ms (hedef {(limit == int.MaxValue ? "yok" : limit)}){(elapsed > limit ? " AŞILDI" : "")}");
            watch.Restart();
        }
    }

    private static LibraryData CreateLibrary()
    {
        var now = DateTimeOffset.UtcNow;
        var artists = Enumerable.Range(0, 800).Select(i => new Artist { Id = Guid.NewGuid(), Name = $"Sanatçı {i}", LastModifiedAt = now }).ToList();
        var albums = Enumerable.Range(0, 1000).Select(i => new Album { Id = Guid.NewGuid(), Title = $"Albüm {i}", LastModifiedAt = now }).ToList();
        var genres = GenreCatalog.All.Take(20).ToList();
        var songs = Enumerable.Range(0, SongCount).Select(i => new Song
        {
            Id = Guid.NewGuid(), Title = $"Gecenin Şarkısı {i}", Duration = new(60 + (i % 500)), AddedAt = now.AddMinutes(-i), LastModifiedAt = now,
        }).ToList();
        return LibraryData.Empty with
        {
            Songs = songs,
            Artists = [Artist.Unknown, .. artists],
            SongArtists = [.. songs.Select((song, i) => SongArtistRelation.CreatePrimary(song.Id, artists[i / 10 % 800].Id, now))],
            Albums = albums,
            AlbumTracks = [.. songs.Select((song, i) => new AlbumTrack
            {
                Id = Guid.NewGuid(), AlbumId = albums[i / 10].Id, SongId = song.Id, DiscNumber = 1, TrackNumber = (i % 10) + 1, LastModifiedAt = now,
            })],
            Genres = genres,
            SongGenres = [.. songs.Select((song, i) => new SongGenre { Id = Guid.NewGuid(), SongId = song.Id, GenreId = genres[i % 20].Id, LastModifiedAt = now })],
        };
    }
}
