using System.Security.Cryptography;
using ATL;
using Mulip.Application.Import;
using Mulip.Application.Storage;
using Mulip.Infrastructure.Media;
using Mulip.Tests.Shared;
using SkiaSharp;

namespace Mulip.IntegrationTests;

/// <summary>Gerçek FFmpeg ile okuma ve dönüştürme.</summary>
public sealed class MediaConversionTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly MediaReader _reader = new(MediaFixture.Runner);
    private readonly AudioConverter _converter = new(MediaFixture.Runner);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Target => Path.Combine(_root, "cikti", "a.flac");

    public MediaConversionTests() => Directory.CreateDirectory(Path.GetDirectoryName(Target)!);

    public void Dispose() => TestFolder.Delete(_root);

    [Theory]
    [InlineData("a.ogg", "libvorbis", false, 16)]
    [InlineData("a.wma", "wmav2", false, 16)]
    [InlineData("a.m4a", "alac", true, 16)]
    [InlineData("a.wav", "pcm_s16le", true, 16)]
    [InlineData("a.wav", "pcm_s24le", true, 24)]
    [InlineData("a.wav", "pcm_f32le", false, 24)]
    [InlineData("a.wav", "pcm_u8", true, 16)]
    [InlineData("a.flac", "flac", true, 16)]
    public async Task Every_other_format_becomes_verified_flac(string name, string codec, bool isBitExact, int archiveDepth)
    {
        var source = MediaFixture.CreateAudio(_root, name, codec);
        MediaFixture.Tag(source, track =>
        {
            track.Title = "Çığlık";
            track.Artist = "Şule";
            track.Album = "Gece";
        });
        var before = Fingerprint(source);
        var progress = new List<double>();

        var metadata = await _reader.ReadAsync(source, Token);
        var converted = await _converter.ConvertAsync(source, Target, new SyncProgress(progress.Add), Token);

        Assert.Equal(("Çığlık", "Şule", "Gece"), (metadata.Title, metadata.Artists[0], metadata.Album));
        Assert.Equal(("flac", 44100, 2, (int?)archiveDepth),
            (converted.Archive.Codec, converted.Archive.SampleRate, converted.Archive.Channels, converted.Archive.BitDepth));
        Assert.Equal(isBitExact, converted.IsBitExact);
        Assert.InRange(converted.Duration.TotalSeconds, 1.9, 2.2);
        Assert.Equal(1, progress[^1]);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(Target, Token))), converted.Sha256);

        // Arşivde açıklayıcı etiket ve kapak tutulmaz; kaynak bayt bayt aynı kalır.
        var archive = new Track(Target);
        Assert.Equal("", archive.Title + archive.Artist + archive.Album);
        Assert.Empty(archive.EmbeddedPictures);
        Assert.Equal(before, Fingerprint(source));
    }

    [Fact]
    public async Task High_resolution_source_keeps_its_sample_rate_and_channels()
    {
        var source = MediaFixture.CreateAudio(_root, "a.wav", "pcm_s24le", sampleRate: 192000, channels: 6);

        var converted = await _converter.ConvertAsync(source, Target, cancellationToken: Token);

        Assert.Equal((192000, 6, (int?)24, true),
            (converted.Archive.SampleRate, converted.Archive.Channels, converted.Archive.BitDepth, converted.IsBitExact));
    }

    [Fact]
    public async Task Tags_are_read_without_inventing_missing_values()
    {
        var source = MediaFixture.CreateAudio(_root, "03 - Dosya Adı.mp3", "libmp3lame");
        var empty = await _reader.ReadAsync(source, Token);
        Assert.Equal("03 - Dosya Adı", empty.Title);
        Assert.Empty(empty.Artists);
        Assert.Equal(("", null, null, null), (empty.Album, empty.ReleaseDate, empty.TrackNumber, empty.DiscNumber));

        MediaFixture.Run("-i", source, "-c", "copy", "-metadata", "date=2019", "-metadata", "track=7/12", "-metadata", "disc=2",
            "-metadata", "artist=Birinci & İkinci", "-metadata", "genre=Anadolu Rock", "-metadata", "OZEL_ALAN=özel değer",
            Path.Combine(_root, "etiketli.mp3"));
        var tagged = await _reader.ReadAsync(Path.Combine(_root, "etiketli.mp3"), Token);

        Assert.Equal("2019", tagged.ReleaseDate.ToString());
        Assert.Equal((7, 2), (tagged.TrackNumber, tagged.DiscNumber));
        Assert.Equal(["Birinci & İkinci"], tagged.Artists);
        Assert.Equal(["Anadolu Rock"], tagged.Genres);
        Assert.Contains(tagged.AdditionalMetadata, field => field is { Key: "OZEL_ALAN", Value: "özel değer" });
    }

    [Fact]
    public async Task Multiple_artists_become_primary_and_guests()
    {
        var source = MediaFixture.CreateAudio(_root, "a.flac", "flac");
        MediaFixture.Tag(source, track => track.Artist = $"Ana{Settings.DisplayValueSeparator}Konuk 1{Settings.DisplayValueSeparator}Konuk 2");

        Assert.Equal(["Ana", "Konuk 1", "Konuk 2"], (await _reader.ReadAsync(source, Token)).Artists);
    }

    [Theory]
    [InlineData("bu bir ses dosyası değil")]
    [InlineData("#EXTM3U\n#EXTINF:1,\nfile:///C:/Windows/win.ini\n")]
    [InlineData("ffconcat version 1.0\nfile 'C:/Windows/win.ini'\n")]
    [InlineData("")]
    public async Task File_that_is_not_audio_is_rejected(string content)
    {
        MediaFixture.RequireFfmpeg();
        var source = Path.Combine(_root, "sahte.mp3");
        await File.WriteAllTextAsync(source, content, Token);

        var error = await Assert.ThrowsAsync<MediaException>(() => _reader.ReadAsync(source, Token));

        Assert.Contains(error.Error, new[] { ImportError.SourceUnreadable, ImportError.UnsupportedContent });
    }

    [Fact]
    public async Task Truncated_lossless_source_does_not_pass_silently()
    {
        var source = MediaFixture.CreateAudio(_root, "a.flac", "flac", seconds: 5);
        var content = await File.ReadAllBytesAsync(source, Token);
        Random.Shared.NextBytes(content.AsSpan(content.Length / 2, 2000));
        await File.WriteAllBytesAsync(source, content.AsMemory(0, content.Length * 3 / 4), Token);

        var converted = await Record.ExceptionAsync(async () =>
        {
            var result = await _converter.ConvertAsync(source, Target, cancellationToken: Token);
            Assert.True(result.Duration.TotalSeconds < 4.9, "Eksik dosya tam gibi bildirildi.");
        });

        Assert.True(converted is null or MediaException, converted?.ToString());
    }

    [Fact]
    public async Task Cancelled_conversion_stops_ffmpeg()
    {
        var source = MediaFixture.CreateAudio(_root, "uzun.wav", "pcm_s24le", seconds: 600, sampleRate: 96000);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _converter.ConvertAsync(source, Target, new SyncProgress(_ => cancel.Cancel()), cancel.Token));

        // Süreç kapandıysa çıktı dosyası silinebilir; Windows kilidi biraz geç bırakabilir.
        await WorkFile.DeleteAsync(Target, "test");
        Assert.False(File.Exists(Target));
    }

    [Fact]
    public async Task Loudness_matches_replaygain_reference()
    {
        var quiet = MediaFixture.CreateAudio(_root, "a.flac", "flac", seconds: 4);
        var loud = Path.Combine(_root, "b.flac");
        MediaFixture.Run("-i", quiet, "-af", "volume=12dB", loud);
        var silent = Path.Combine(_root, "c.flac");
        MediaFixture.Run("-f", "lavfi", "-i", "anullsrc=d=3", silent);
        var analyzer = new LoudnessAnalyzer(MediaFixture.Runner);

        var first = (await analyzer.AnalyzeAsync([quiet], Token))!;
        var second = (await analyzer.AnalyzeAsync([loud], Token))!;
        var album = (await analyzer.AnalyzeAsync([quiet, loud], Token))!;

        Assert.Equal(12, first.Gain - second.Gain, 0.2);
        Assert.InRange(album.Gain, second.Gain, first.Gain);
        Assert.Equal(second.Peak, album.Peak, 0.01);
        Assert.Null(await analyzer.AnalyzeAsync([silent], Token));
        Assert.Null(await analyzer.AnalyzeAsync([Path.Combine(_root, "yok.flac")], Token));
    }

    [Fact]
    public async Task Video_becomes_h264_mp4_at_full_resolution()
    {
        MediaFixture.RequireVideoEncoder();
        // Tek sayılı boyut: H.264 bunu doğrudan kabul etmez.
        var source = Path.Combine(_root, "video.mkv");
        MediaFixture.Run("-f", "lavfi", "-i", "testsrc=s=1281x721:r=25:d=2", "-f", "lavfi", "-i", "sine=d=2",
            "-c:v", "ffv1", "-pix_fmt", "bgr0", "-c:a", "libvorbis", source);
        Assert.Equal(["ffv1,1281,721", "vorbis"], await StreamsOfAsync(source));
        var target = Path.Combine(_root, "video.mp4");

        await new VideoConverter(MediaFixture.Runner).ConvertAsync(source, target, cancellationToken: Token);

        Assert.Equal(["h264,1282,722", "aac"], await StreamsOfAsync(target));
    }

    private static async Task<string[]> StreamsOfAsync(string path)
    {
        var (output, _) = await MediaFixture.Runner.RunAsync("ffprobe",
            ["-v", "error", "-show_entries", "stream=codec_name,width,height", "-of", "csv=p=0", path], null, Token);
        return output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public void Artwork_becomes_jpeg_with_black_background(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(300, 200, SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.DrawRect(0, 0, 150, 200, new SKPaint { Color = SKColors.Red });
        }

        using var encoded = bitmap.Encode(format, 100);
        using var result = SKBitmap.Decode(new ArtworkProcessor().ToJpeg(encoded.ToArray()));

        Assert.Equal((300, 200), (result.Width, result.Height));
        Assert.InRange(result.GetPixel(50, 100).Red, 245, 255);
        Assert.Equal(0, result.GetPixel(250, 100).Red + result.GetPixel(250, 100).Green + result.GetPixel(250, 100).Blue, 6.0);
    }

    /// <summary>1.1.1, 10. madde: büyük görsel uzun kenarı 1200 piksel olacak kadar küçülür, küçük olan büyütülmez.</summary>
    [Theory]
    [InlineData(5000, 5000, 1200, 1200)]
    [InlineData(1500, 3000, 600, 1200)]
    [InlineData(1201, 800, 1200, 799)]
    [InlineData(1200, 1200, 1200, 1200)]
    [InlineData(640, 480, 640, 480)]
    public void Large_artwork_is_made_smaller(int width, int height, int expectedWidth, int expectedHeight)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.White);
            canvas.DrawRect(0, 0, width / 2f, height, new SKPaint { Color = SKColors.Blue });
        }

        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        using var result = SKBitmap.Decode(new ArtworkProcessor().ToJpeg(encoded.ToArray()));

        // Görüntü kırpılmaz ve kaymaz: renklerin sınırı tam ortada kalır.
        Assert.Equal((expectedWidth, expectedHeight), (result.Width, result.Height));
        Assert.InRange(result.GetPixel((expectedWidth / 2) - 12, expectedHeight / 2).Red, 0, 12);
        Assert.InRange(result.GetPixel((expectedWidth / 2) + 12, expectedHeight / 2).Red, 243, 255);
    }

    [Fact]
    public void Unreadable_artwork_is_ignored() => Assert.Null(new ArtworkProcessor().ToJpeg([1, 2, 3, 4]));

    private static string Fingerprint(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))) + File.GetLastWriteTimeUtc(path).Ticks;

    private sealed class SyncProgress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}
