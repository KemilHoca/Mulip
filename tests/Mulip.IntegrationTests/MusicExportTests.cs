using System.IO.Compression;
using System.Text;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>Müziği dışa aktarma; gerçek FFmpeg ve gerçek dosyalarla.</summary>
public sealed class MusicExportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly DemoWorkspace _workspace;
    private readonly LibraryService _library;
    private readonly MusicExportService _export;

    public MusicExportTests()
    {
        _workspace = new DemoWorkspace(new MulipDataPaths(Path.Combine(_root, "veri")));
        _library = new LibraryService(_workspace.Library, TimeProvider.System, _workspace.Media, _workspace.Artwork, null, _workspace.Lyrics,
            operations: new OperationLog(_workspace.Documents, TimeProvider.System));
        _export = new MusicExportService(_workspace, _library, new AudioExporter(MediaFixture.Runner), TimeProvider.System);
        Directory.CreateDirectory(Out);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Out => Path.Combine(_root, "çıktı");

    public void Dispose()
    {
        _library.Dispose();
        TestFolder.Delete(_root);
    }

    [Theory]
    [InlineData(MusicFormat.Mp3, "mp3")]
    [InlineData(MusicFormat.Wav, "pcm_s16le")]
    [InlineData(MusicFormat.Flac, "flac")]
    [InlineData(MusicFormat.M4a, "aac")]
    [InlineData(MusicFormat.Ogg, "vorbis")]
    [InlineData(MusicFormat.Wma, "wmav2")]
    public async Task Every_format_keeps_the_sound_length_tags_and_cover(MusicFormat format, string codec)
    {
        var id = await AddFullSongAsync();
        var source = _workspace.Media!.PathOf(_library.Current.Media[0].Id);
        var before = await File.ReadAllBytesAsync(source, Token);
        var path = Path.Combine(Out, $"şarkı{MusicExportService.ExtensionOf(format)}");
        var progress = new Recorder();

        var result = await _export.ExportAsync([id], format, path, isArchive: false, "Bilinmeyen", _ => "", progress, Token);

        Assert.Equal(MusicExportError.None, result.Error);
        Assert.Equal([path], Directory.GetFiles(Out));
        Assert.Equal(before, await File.ReadAllBytesAsync(source, Token));
        Assert.Equal(1, progress.Last);

        var read = await new MediaReader(MediaFixture.Runner).ReadAsync(path, Token);
        Assert.Equal(codec, read.Audio.Codec);
        Assert.InRange(read.Duration.TotalSeconds, 1.9, 2.2);
        Assert.Equal("Iğdır'ın Gülü", read.Title);
        Assert.Equal(["Şule", "Çağrı", "AC/DC"], read.Artists);
        Assert.Equal("Güz Albümü", read.Album);
        Assert.Equal(["Türkçe Pop", "Rock"], read.Genres);
        Assert.Equal((2, 7), (read.DiscNumber, read.TrackNumber));
        Assert.Equal("2019-05-03", read.ReleaseDate.ToString());
        Assert.Equal("Açıklama\nikinci satır", read.Description.ReplaceLineEndings("\n"));
        var picture = Path.Combine(_root, "kapak.jpg");
        MediaFixture.Run("-i", path, "-map", "0:v:0", "-c", "copy", "-frames:v", "1", "-update", "1", picture);
        Assert.Equal(Cover, await File.ReadAllBytesAsync(picture, Token));
        Assert.Equal("İlk satır", new MediaReader(MediaFixture.Runner).ReadLyrics(path)?.Lines[0].DisplayText);

        // Kişisel not hiçbir biçimde yazılmaz; sessizce atlanmaz, raporda görünür.
        Assert.Equal([ExportField.Notes], Assert.Single(result.Report!.MissingTags).Fields);
    }

    [Fact]
    public async Task Mp3_and_wav_tags_are_written_where_windows_reads_them()
    {
        var id = await AddFullSongAsync();
        var mp3 = Path.Combine(Out, "şarkı.mp3");
        var wav = Path.Combine(Out, "şarkı.wav");
        await _export.ExportAsync([id], MusicFormat.Mp3, mp3, isArchive: false, "Bilinmeyen", _ => "", null, Token);
        await _export.ExportAsync([id], MusicFormat.Wav, wav, isArchive: false, "Bilinmeyen", _ => "", null, Token);

        // Kapak çerçevesinde "veri uzunluğu" bayrağı olursa Windows kapağı göstermiyor (ID3v2.4, bayrak 0x01).
        var tag = await File.ReadAllBytesAsync(mp3, Token);
        var apic = tag.AsSpan().IndexOf("APIC"u8);
        Assert.True(apic > 0);
        Assert.Equal(0, tag[apic + 9] & 0x01);

        // Gezgin bilgileri yalnız ses verisinden sonra gelen INFO bölümünden okur.
        var bytes = await File.ReadAllBytesAsync(wav, Token);
        var order = new List<string>();
        var info = Array.Empty<byte>();
        for (var at = 12; at + 8 <= bytes.Length;)
        {
            var size = BitConverter.ToInt32(bytes, at + 4);
            var name = Encoding.ASCII.GetString(bytes, at, 4);
            order.Add(name);
            if (name == "LIST")
            {
                info = bytes[(at + 8)..(at + 8 + size)];
            }

            at += 8 + size + (size & 1);
        }

        Assert.Equal(["fmt ", "data", "id3 ", "LIST"], order);
        Assert.Equal(bytes.Length - 8, BitConverter.ToInt32(bytes, 4));
        if (OperatingSystem.IsWindows() && CodePagesEncodingProvider.Instance.GetEncoding(0) is { CodePage: 1254 } turkish)
        {
            Assert.Contains("Iğdır'ın Gülü", turkish.GetString(info), StringComparison.Ordinal);
        }

        // Mulip dosyayı geri okurken zengin etiketleri kullanır; hiçbir şey kaybolmaz.
        var read = await new MediaReader(MediaFixture.Runner).ReadAsync(wav, Token);
        Assert.Equal(("Iğdır'ın Gülü", "Güz Albümü"), (read.Title, read.Album));
        Assert.Equal(["Şule", "Çağrı", "AC/DC"], read.Artists);
        Assert.InRange(read.Duration.TotalSeconds, 1.9, 2.2);
    }

    /// <summary>Etiketler dosyayı büyütür; başlıktaki boyut eski kalırsa FFmpeg kullanan programlar süreyi yanlış gösterir.</summary>
    [Fact]
    public async Task Wma_with_a_large_cover_shows_the_right_length()
    {
        var id = await AddFullSongAsync();
        var cover = CreateLargeCover();
        _workspace.Artwork.Save(_library.Current.Songs[0].ArtworkId!.Value, cover);
        var path = Path.Combine(Out, "şarkı.wma");

        var result = await _export.ExportAsync([id], MusicFormat.Wma, path, isArchive: false, "Bilinmeyen", _ => "", null, Token);

        Assert.Equal([ExportField.Notes], Assert.Single(result.Report!.MissingTags).Fields);
        var bytes = await File.ReadAllBytesAsync(path, Token);
        Assert.True(bytes.Length > cover.Length);
        var probed = await new AudioProbe(MediaFixture.Runner).ProbeAsync(path, Token);
        Assert.False(probed.IsDurationEstimated);
        Assert.InRange(probed.Duration.TotalSeconds, 1.9, 2.2);

        // ASF dosya bilgisi nesnesi: boyut, nesnenin başından 40 bayt sonradır.
        var at = bytes.AsSpan().IndexOf((ReadOnlySpan<byte>)[0xA1, 0xDC, 0xAB, 0x8C, 0x47, 0xA9, 0xCF, 0x11]);
        Assert.Equal(bytes.Length, BitConverter.ToInt64(bytes, at + 40));
        MediaFixture.Run("-xerror", "-i", path, "-map", "0:a:0", "-f", "null", "-");
    }

    [Fact]
    public async Task Archive_has_folders_by_artist_unique_names_and_a_report()
    {
        var ids = new List<Guid>
        {
            await AddSongAsync("Aynı Ad", "Şule"),
            await AddSongAsync("aynı ad", "Şule"),
            await AddSongAsync("Ne? Nasıl: \"iyi\"/kötü", "AC/DC"),
            await AddSongAsync("CON", ""),
            await AddSongAsync("Dosyasız", "Şule", hasFile: false),
            await AddSongAsync("Bozuk", "Şule"),
        };
        var broken = _library.Current.Media.Single(media => media.SongId == ids[5]).Id;
        await File.WriteAllTextAsync(_workspace.Media!.PathOf(broken), "ses değil", Token);
        var path = Path.Combine(Out, "müzik.zip");

        var result = await _export.ExportAsync(ids, MusicFormat.Mp3, path, isArchive: true, "Bilinmeyen", report => $"Başarısız: {report.Failures.Count}", null, Token);

        Assert.Equal(MusicExportError.None, result.Error);
        Assert.Equal((6, 4), (result.Report!.Selected, result.Report.Succeeded));
        Assert.Equal([("Dosyasız", null), ("Bozuk", ImportError.UnsupportedContent)], result.Report.Failures.Select(item => (item.Title, item.Error)));
        Assert.InRange(result.Report.Music.TotalSeconds, 4, 10);
        Assert.Equal([path], Directory.GetFiles(Out));
        using var zip = ZipFile.OpenRead(path);
        Assert.Equal(
            ["Müzik/Şule/Aynı Ad.mp3", "Müzik/Şule/aynı ad (1).mp3", "Müzik/AC DC/Ne Nasıl iyi kötü.mp3", "Müzik/Bilinmeyen/CON_.mp3", "Dışa_Aktarma_Raporu.txt"],
            zip.Entries.Select(entry => entry.FullName));
        using var reader = new StreamReader(zip.GetEntry("Dışa_Aktarma_Raporu.txt")!.Open(), Encoding.UTF8);
        Assert.Equal("Başarısız: 2", await reader.ReadToEndAsync(Token));

        var log = new OperationLog(_workspace.Documents, TimeProvider.System);
        await log.LoadAsync(Token);
        Assert.Equal((OperationKinds.ExportMusic, true, 4), (log.Items[0].Kind, log.Items[0].Succeeded, log.Items[0].Count));
    }

    [Fact]
    public async Task Cancelled_export_leaves_the_old_file_and_no_leftovers()
    {
        var ids = new List<Guid> { await AddSongAsync("A", "X"), await AddSongAsync("B", "X"), await AddSongAsync("C", "X") };
        var path = Path.Combine(Out, "müzik.zip");
        await File.WriteAllTextAsync(path, "eski", Token);
        using var cancel = new CancellationTokenSource();

        var result = await _export.ExportAsync(ids, MusicFormat.Ogg, path, true, "Bilinmeyen", _ => "", new Recorder(value =>
        {
            if (value > 0.4)
            {
                cancel.Cancel();
            }
        }), cancel.Token);

        Assert.Equal(MusicExportError.Cancelled, result.Error);
        Assert.Equal([path], Directory.GetFiles(Out));
        Assert.Equal("eski", await File.ReadAllTextAsync(path, Token));
    }

    [Fact]
    public async Task Nothing_is_written_when_no_song_can_be_exported()
    {
        var id = await AddSongAsync("Dosyasız", "X", hasFile: false);
        var path = Path.Combine(Out, "a.flac");

        var result = await _export.ExportAsync([id], MusicFormat.Flac, path, false, "Bilinmeyen", _ => "", null, Token);

        Assert.Equal(MusicExportError.NothingExported, result.Error);
        Assert.Empty(Directory.GetFiles(Out));
        Assert.Equal(
            MusicExportError.StorageFailed,
            (await _export.ExportAsync([await AddSongAsync("Var", "X")], MusicFormat.Flac, Path.Combine(Out, "yok", "a.zip"), true, "Bilinmeyen", _ => "", null, Token)).Error);
    }

    [Fact]
    public async Task High_resolution_and_year_only_songs_are_not_misrepresented()
    {
        var id = await AddSongAsync("Yıl", "X", sampleRate: 96000, codecOptions: ["-sample_fmt", "s32", "-bits_per_raw_sample", "24"]);
        Assert.True(PartialDate.TryParse("1987", out var year));
        await _library.ReplaceAllAsync(_library.Current with { Songs = [.. _library.Current.Songs.Select(song => song with { ReleaseDate = year })] });

        foreach (var format in Enum.GetValues<MusicFormat>())
        {
            var path = Path.Combine(Out, $"a{MusicExportService.ExtensionOf(format)}");
            Assert.True((await _export.ExportAsync([id], format, path, false, "Bilinmeyen", _ => "", null, Token)).Succeeded);
            var read = await new MediaReader(MediaFixture.Runner).ReadAsync(path, Token);
            Assert.True(read.ReleaseDate.ToString() == "1987", $"{format}: {read.ReleaseDate}");
            if (format is MusicFormat.Wav or MusicFormat.Flac)
            {
                Assert.Equal((96000, 24), (read.Audio.SampleRate, read.Audio.BitDepth));
            }
        }
    }

    [Theory]
    [InlineData("Işık & Gölge", "Işık & Gölge")]
    [InlineData("..\\..\\kaçak", "kaçak")]
    [InlineData("a/b:c*d?", "a b c d")]
    [InlineData("nul.txt", "nul.txt_")]
    [InlineData("   ", "Mulip")]
    [InlineData("Son nokta. ", "Son nokta")]
    public void File_names_are_safe_on_every_system(string name, string expected) => Assert.Equal(expected, ExportNames.Clean(name));

    private static byte[] Cover { get; } = CreateCover();

    private static byte[] CreateCover()
    {
        using var bitmap = new SkiaSharp.SKBitmap(32, 32);
        using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>Rastgele noktalar iyi sıkışmaz; kapak, iki saniyelik sesten kat kat büyük olur.</summary>
    private static byte[] CreateLargeCover()
    {
        var random = new Random(1);
        using var bitmap = new SkiaSharp.SKBitmap(600, 600);
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, new SkiaSharp.SKColor((uint)random.Next() | 0xFF000000));
            }
        }

        using var data = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Jpeg, 95);
        return data.ToArray();
    }

    /// <summary>Bütün bilgileri dolu şarkı.</summary>
    private async Task<Guid> AddFullSongAsync()
    {
        var id = await AddSongAsync("Iğdır'ın Gülü", "Şule");
        Assert.True(PartialDate.TryParse("2019-05-03", out var date));
        var changes = new SongChanges
        {
            Guests = [new(null, "Çağrı"), new(null, "AC/DC")],
            Album = new(new(null, "Güz Albümü")),
            Genres = [new(null, "Türkçe Pop"), new(null, "Rock")],
            ReleaseDate = new(date),
            Description = "Açıklama\nikinci satır",
            Notes = "Kişisel not",
        };
        Assert.True((await _library.EditSongsAsync([id], changes)).Succeeded);
        var (artwork, text) = (Guid.NewGuid(), Guid.NewGuid());
        _workspace.Artwork.Save(artwork, Cover);
        LyricsService.Write(_workspace.Lyrics, text, LrcFormat.Parse("[00:00.50]İlk satır\n[00:01.20]İkinci satır"));
        var now = DateTimeOffset.UtcNow;
        Assert.True((await _library.ReplaceAllAsync(_library.Current with
        {
            Songs = [.. _library.Current.Songs.Select(song => song with
            {
                ArtworkId = artwork,
                AdditionalMetadata = new Dictionary<string, string> { ["COMPOSER"] = "Besteci Ğ", ["ISRC"] = "TRA001900001" },
            })],
            AlbumTracks = [.. _library.Current.AlbumTracks.Select(track => track with { DiscNumber = 2, TrackNumber = 7 })],
            Lyrics = [new LyricsVersion { Id = Guid.NewGuid(), SongId = id, TextId = text, Order = 0, IsActive = true, IsSynced = true, LastModifiedAt = now }],
        })).Succeeded);
        return id;
    }

    private async Task<Guid> AddSongAsync(
        string title, string artist, bool hasFile = true, int sampleRate = 44100, string[]? codecOptions = null)
    {
        if (_library.State != LibraryState.Ready)
        {
            await _library.LoadAsync(Token);
        }

        var id = (await _library.AddSongAsync(new SongDraft(title, artist, "0:02"))).Id!.Value;
        if (!hasFile)
        {
            return id;
        }

        var media = Guid.NewGuid();
        var work = _workspace.Media!.CreateWorkFile(".flac");
        MediaFixture.RequireFfmpeg();
        MediaFixture.Run(["-f", "lavfi", "-i", $"sine=frequency=440:sample_rate={sampleRate}:duration=2", "-ac", "2", "-c:a", "flac", .. codecOptions ?? [], work]);
        _workspace.Media.Commit(work, media, ArchiveFormat.Flac);
        var info = new AudioInfo { Codec = "flac", SampleRate = sampleRate, Channels = 2, BitDepth = 16, SizeBytes = 1 };
        Assert.True((await _library.ReplaceAllAsync(_library.Current with
        {
            Media = [.. _library.Current.Media, new MediaAsset { Id = media, SongId = id, Source = info, Archive = info, Sha256 = "", IsBitExact = true, LastModifiedAt = DateTimeOffset.UtcNow }],
        })).Succeeded);
        return id;
    }

    private sealed class Recorder(Action<double>? action = null) : IProgress<double>
    {
        public double Last { get; private set; }

        public void Report(double value)
        {
            Last = value;
            action?.Invoke(value);
        }
    }
}
