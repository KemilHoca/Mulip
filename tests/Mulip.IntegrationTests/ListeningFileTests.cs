using System.Text;
using System.Text.Json;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Lyrics;
using Mulip.Application.Search;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Lyrics;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;
using SkiaSharp;

namespace Mulip.IntegrationTests;

/// <summary>Dinleme geçmişi, söz dizini ve dışa aktarılan dosyalar gerçek diskte.</summary>
public sealed class ListeningFileTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public async Task History_is_split_into_monthly_files_and_a_damaged_month_is_set_aside()
    {
        var history = new ListeningHistory(new JsonDocumentStore(_root));
        await history.LoadAsync(Token);
        await history.AddAsync(Create("Kasım", new(2026, 11, 30, 23, 59, 0, TimeSpan.Zero)));
        await history.AddAsync(Create("Aralık", new(2026, 12, 1, 0, 1, 0, TimeSpan.Zero)));
        var november = Path.Combine(_root, "History", "2026", "11.json");
        Assert.True(File.Exists(november));
        Assert.Contains("Aralık", await File.ReadAllTextAsync(Path.Combine(_root, "History", "2026", "12.json"), Token));

        await File.WriteAllTextAsync(november, "{ yarım", Token);
        var reopened = new ListeningHistory(new JsonDocumentStore(_root));
        await reopened.LoadAsync(Token);
        Assert.Equal(1, reopened.DamagedMonths);
        Assert.Equal("Aralık", Assert.Single(reopened.Events).Song.Title);
        Assert.Equal("{ yarım", await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(Path.GetDirectoryName(november)!, "11.corrupt-*")), Token));

        // Kenara ayrılan dosya sonraki açılışta yeniden hata sayılmaz.
        var third = new ListeningHistory(new JsonDocumentStore(_root));
        await third.LoadAsync(Token);
        Assert.Equal(0, third.DamagedMonths);
    }

    [Fact]
    public async Task A_damaged_search_index_is_rebuilt_from_the_lyrics_files()
    {
        var paths = new MulipDataPaths(_root);
        var workspace = new DemoWorkspace(paths);
        var library = new LibraryService(workspace.Library, TimeProvider.System, lyrics: workspace.Lyrics);
        await library.LoadAsync(Token);
        var song = (await library.AddSongAsync(new SongDraft("Şarkı", "Biri", "1:00"))).Id!.Value;
        await new LyricsService(workspace, library, null!).SaveAsync(song, null, new("Ana", "", "", LrcFormat.Parse("Saklı bir dize")));
        await new LyricsIndex(workspace, library).RefreshAsync(Token);
        var file = Directory.GetFiles(_root, $"{DocumentNames.SearchIndex}.json", SearchOption.AllDirectories).Single();

        await File.WriteAllTextAsync(file, "bozuk", Token);
        var index = new LyricsIndex(workspace, library);
        await index.RefreshAsync(Token);
        Assert.Single(GlobalSearch.Find(library.Current, "sakli bir", index.Lines, Token).Lyrics);
        Assert.Contains("Saklı bir dize", await File.ReadAllTextAsync(file, Token));
    }

    [Fact]
    public void Csv_opens_with_turkish_letters_and_never_runs_as_a_formula()
    {
        var events = new[] { Create("=HYPERLINK(\"x\")", new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero)), Create("Çağrı; \"canlı\"", new(2026, 12, 1, 21, 30, 0, TimeSpan.Zero)) };
        var bytes = ListeningExport.HistoryCsv(
            events, TimeZoneInfo.CreateCustomTimeZone("test", TimeSpan.FromHours(3), null, null),
            new("Tarih", "Saat", "Şarkı", "Sanatçı", "Konuk", "Albüm", "Tür", "Saniye", "Sayıldı", "Evet", "Hayır"), ';');
        Assert.Equal(Encoding.UTF8.GetPreamble(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("Tarih;Saat;Şarkı;Sanatçı;Konuk;Albüm;Tür;Saniye;Sayıldı", lines[0]);
        Assert.Equal("2026-12-01;13:00:00;\"'=HYPERLINK(\"\"x\"\")\";Biri;;;;60;Evet", lines[1]);

        // Yerel saatle ertesi güne geçen dinleme.
        Assert.StartsWith("2026-12-02;00:30:00;\"Çağrı; \"\"canlı\"\"\"", lines[2], StringComparison.Ordinal);

        using var json = JsonDocument.Parse(ListeningExport.HistoryJson(events));
        Assert.Equal("2026-12-01T10:00:00Z", json.RootElement[0].GetProperty("startedAt").GetString());
        Assert.Equal("=HYPERLINK(\"x\")", json.RootElement[0].GetProperty("title").GetString());
    }

    [Fact]
    public void Report_is_drawn_as_pdf_and_png()
    {
        var rows = Enumerable.Range(1, 25).Select(i => new ReportRow($"Çok uzun adı olan bir şarkı, numarası {i} ve devamı", 1000 - (i * 30), $"{i} dk")).ToList();
        var report = new ListeningReport("Mulip dinleme istatistikleri", "1 Aralık – 31 Aralık 2026",
            [new("Dinleme süresi", 3600, "1 sa"), new("Dinlenme", 42, "42"), new("Farklı şarkı", 10, "10"), new("Farklı sanatçı", 5, "5"), new("En uzun seri", 9, "9 gün")],
            [
                new("Zaman içinde", [.. Enumerable.Range(1, 31).Select(day => new ReportRow($"{day} Ara", day * 7 % 20, $"{day * 7 % 20} dk"))], IsTimeline: true),
                new("En çok dinlenen şarkılar", rows, IsTimeline: false), new("Sanatçılar", rows, IsTimeline: false), new("Boş", [], IsTimeline: false),
            ]);
        var renderer = new ReportRenderer(_ => null);
        var pdf = renderer.ToPdf(report);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf[..4]));
        Assert.Equal(2, Encoding.Latin1.GetString(pdf).Split("/Type /Page\n").Length - 1);

        var png = renderer.ToPng(report);
        using var image = SKBitmap.Decode(png);
        Assert.Equal(1190, image.Width);
        Assert.True(image.Height > 2000);
        if (Environment.GetEnvironmentVariable("MULIP_SCREENSHOT_DIR") is { Length: > 0 } directory)
        {
            File.WriteAllBytes(Path.Combine(directory, "10-rapor.png"), png);
            File.WriteAllBytes(Path.Combine(directory, "10-rapor.pdf"), pdf);
        }
    }

    private static ListeningEvent Create(string title, DateTimeOffset at) => new()
    {
        Id = Guid.NewGuid(), SongId = Guid.NewGuid(), StartedAt = at, EndedAt = at.AddMinutes(1), Listened = TimeSpan.FromMinutes(1), End = ListeningEnd.Finished,
        Song = new() { Title = title, Duration = TimeSpan.FromMinutes(1), Artist = new(Guid.NewGuid(), "Biri") },
    };
}
