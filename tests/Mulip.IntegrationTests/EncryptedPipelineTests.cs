using System.Security.Cryptography;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Videos;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>
/// Şifreli hesabın yolu (FFmpeg borudan okur ve boruya yazar) ile şifresiz yol aynı sesi ve görüntüyü vermelidir. Sesler ve
/// videolar gerçek FFmpeg ile üretilir.
/// </summary>
public sealed class EncryptedPipelineTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly MasterKey _key = MasterKey.Generate();
    private readonly AccountMedia _media;
    private readonly EncryptedMediaStore _music;
    private readonly EncryptedVideoStore _videos;
    private readonly AudioConverter _converter = new(MediaFixture.Runner);
    private readonly VideoConverter _videoConverter = new(MediaFixture.Runner);

    public EncryptedPipelineTests()
    {
        MediaFixture.RequireFfmpeg();
        AtlDefaults.Apply();
        var account = Directory.CreateDirectory(Path.Combine(_root, "hesap")).FullName;
        _media = new AccountMedia(account, Guid.NewGuid(), _key);
        _music = new EncryptedMediaStore(_media, new MemoryDocuments(), () => true, () => { });
        _videos = new EncryptedVideoStore(_media, () => { });
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Plain => Path.Combine(_root, "duz.bin");

    public void Dispose()
    {
        _media.Close();
        _key.Dispose();
        _converter.Dispose();
        TestFolder.Delete(_root);
    }

    [Theory]
    [InlineData("a.wav", 44100, 2, "-c:a", "pcm_s16le")]
    [InlineData("a.wav", 96000, 2, "-c:a", "pcm_s24le")]
    [InlineData("a.flac", 48000, 1, "-c:a", "flac")]
    [InlineData("a.mp3", 44100, 2, "-c:a", "libmp3lame", "-b:a", "320k")]
    [InlineData("a.mp3", 48000, 2, "-c:a", "libmp3lame", "-q:a", "2")]
    [InlineData("a.mp3", 44100, 2, "-c:a", "libmp3lame", "-q:a", "4", "-write_xing", "0")]
    [InlineData("a.mp3", 22050, 1, "-c:a", "libmp3lame", "-b:a", "64k")]
    [InlineData("a.avi", 44100, 2, "-c:a", "libmp3lame", "-b:a", "192k")]
    [InlineData("a.m4a", 44100, 2, "-c:a", "aac", "-b:a", "256k")]
    [InlineData("a.m4a", 48000, 6, "-c:a", "aac", "-b:a", "384k")]
    [InlineData("a.mkv", 48000, 2, "-c:a", "aac", "-b:a", "192k")]
    // FFmpeg'in kendi Opus kodlayıcısı: libopus macOS derlemesinde yok.
    [InlineData("a.ogg", 48000, 2, "-c:a", "opus", "-strict", "-2", "-b:a", "128k")]
    public async Task Music_sounds_the_same_as_in_a_plain_account(string name, int rate, int channels, params string[] encoding)
    {
        var source = CreateAudio(name, 6, rate, channels, encoding);
        if (Path.GetExtension(name) is ".mp3" or ".m4a" or ".flac")
        {
            MediaFixture.Tag(source, track => (track.Title, track.Artist) = ("Çığlık", "Şule"));
        }

        var before = await File.ReadAllBytesAsync(source, Token);
        var expected = await _converter.ConvertAsync(source, Plain, cancellationToken: Token);
        var progress = new List<double>();
        await using var work = _music.CreateWork(".audio");
        var converted = await _converter.ConvertAsync(source, work, new Recorder(progress), Token);
        var id = Guid.NewGuid();
        _music.Commit(work, id, ArchiveFormat.ExtensionOf(converted.Archive));

        Assert.Equal(
            (expected.Archive with { SizeBytes = 0, BitRateKbps = 0 }, expected.Source, expected.IsBitExact),
            (converted.Archive with { SizeBytes = 0, BitRateKbps = 0 }, converted.Source, converted.IsBitExact));
        Assert.InRange((double)converted.Archive.BitRateKbps! / expected.Archive.BitRateKbps!.Value, 0.9, 1.1);
        Assert.Equal(expected.Duration.TotalSeconds, converted.Duration.TotalSeconds, 0.03);
        Assert.Equal((1, true), (progress[^1], progress.SequenceEqual(progress.Order())));
        Assert.Equal(before, await File.ReadAllBytesAsync(source, Token));

        var content = ReadAll(_music.OpenAudio(id));
        Assert.Equal((content.Length, Convert.ToHexStringLower(SHA256.HashData(content))), (converted.Archive.SizeBytes, converted.Sha256));
        Assert.Equal(-1, content.AsSpan().IndexOf("Şule"u8));
        var copy = Path.Combine(_root, "cozulmus" + ArchiveFormat.ExtensionOf(converted.Archive));
        await File.WriteAllBytesAsync(copy, content, Token);
        Assert.Equal(await SoundOfAsync(Plain), await SoundOfAsync(copy));

        // Oynatıcı aynı uzunluğu görür ve ortadan da aynı sesi verir.
        using var audio = new SoundFlowAudio();
        var decoders = new AudioDecoders(audio, MediaFixture.Runner);
        using var plain = decoders.Open(MediaInput.File(Plain).Open());
        using var encrypted = decoders.Open(_music.OpenAudio(id));
        Assert.InRange(encrypted.LengthFrames - plain.LengthFrames, -1200, 1200);
        foreach (var second in new[] { 0, 4, 1 })
        {
            Assert.True(plain.Seek(second * plain.SampleRate) && encrypted.Seek(second * encrypted.SampleRate));
            Assert.InRange(Difference(Read(plain, 20000), Read(encrypted, 20000)), 0, 0.001);
        }
    }

    [Fact]
    public async Task Loudness_and_exports_match_a_plain_account()
    {
        string[] sources =
        [
            CreateAudio("a.wav", 5, 44100, 2, "-c:a", "pcm_s16le", "-af", "volume=0.3"),
            CreateAudio("b.mp3", 4, 48000, 2, "-c:a", "libmp3lame", "-b:a", "192k"),
            CreateAudio("c.m4a", 6, 44100, 1, "-c:a", "aac", "-b:a", "128k"),
        ];
        var (plain, encrypted) = (new List<MediaInput>(), new List<MediaInput>());
        foreach (var source in sources)
        {
            // Dışa aktarma, kopyanın biçimini uzantısından tanır.
            var target = Path.Combine(_root, $"{plain.Count}{ArchiveFormat.Extensions[plain.Count]}");
            await _converter.ConvertAsync(source, target, cancellationToken: Token);
            plain.Add(MediaInput.File(target));
            encrypted.Add(await ImportAsync(source));
        }

        var analyzer = new LoudnessAnalyzer(MediaFixture.Runner);
        foreach (var range in new[] { 0..1, 1..2, 2..3, 0..3 })
        {
            var expected = (await analyzer.AnalyzeAsync(plain[range], Token))!;
            var actual = (await analyzer.AnalyzeAsync(encrypted[range], Token))!;
            Assert.Equal(expected.Gain, actual.Gain, 0.11);
            Assert.Equal(expected.Peak, actual.Peak, 0.02);
        }

        var exporter = new AudioExporter(MediaFixture.Runner);
        for (var i = 0; i < sources.Length; i++)
        {
            foreach (var format in new[] { MusicFormat.Mp3, MusicFormat.Flac, MusicFormat.M4a })
            {
                var (first, second) = (Path.Combine(_root, $"x{i}.{format}".ToLowerInvariant()), Path.Combine(_root, $"y{i}.{format}".ToLowerInvariant()));
                await exporter.ExportAsync(plain[i], first, format, Tags, cancellationToken: Token);
                await exporter.ExportAsync(encrypted[i], second, format, Tags, cancellationToken: Token);
                Assert.Equal($"{i} {format} {await SoundOfAsync(first)}", $"{i} {format} {await SoundOfAsync(second)}");
            }
        }
    }

    [Theory]
    [InlineData("a.mp4", 30, "-c:v", "mpeg4", "-g", "50", "-bf", "2", "-q:v", "3", "-c:a", "aac")]
    [InlineData("a.mkv", 24, "-c:v", "ffv1", "-c:a", "flac")]
    [InlineData("a.mp4", 60, "-c:v", "mpeg4", "-q:v", "3", "-an")]
    public async Task Video_shows_the_same_frames_as_in_a_plain_account(string name, int rate, params string[] encoding)
    {
        MediaFixture.RequireVideoEncoder();
        var source = CreateVideo(name, 7, rate, encoding);
        var plainInfo = await _videoConverter.ConvertAsync(source, Plain, cancellationToken: Token);
        await using var work = _videos.CreateWork();
        var info = await _videoConverter.ConvertAsync(source, work, cancellationToken: Token);
        var id = Guid.NewGuid();
        _videos.Commit(work, ManagedFileKind.Video, id);
        var video = _videos.Find(ManagedFileKind.Video, id)!;

        Assert.Equal((plainInfo.Width, plainInfo.Height, plainInfo.HasAudio), (info.Width, info.Height, info.HasAudio));
        Assert.Equal(plainInfo.FrameRate, info.FrameRate, 0.05);
        Assert.Equal(plainInfo.Duration.TotalSeconds, info.Duration.TotalSeconds, 0.08);
        Assert.Equal(video.Length, info.SizeBytes);
        foreach (var second in new[] { 0, 0.05, 2.5, 4, 6.5 })
        {
            var start = TimeSpan.FromSeconds(second);
            var expected = Frames(new VideoRequest(MediaInput.File(Plain), plainInfo), start, 12);
            var actual = Frames(new VideoRequest(video, info with { FrameRate = plainInfo.FrameRate }), start, 12);
            Assert.Equal(expected, actual);
            if (info.HasAudio)
            {
                // Atlanan an tam bir anahtar kareyse FFmpeg düz dosyanın sesini ısınmadan çözer ve ilk AAC karesi (21 ms) bozuk çıkar;
                // şifreli dosya 0,2 saniye önceden başladığı için doğrudur. Anahtar karelerin yeri kodlayıcıya göre değişir (macOS, 29.12.2026).
                var warmUp = second > 0 ? 1024 * 2 : 0;
                Assert.InRange(Difference(Sound(MediaInput.File(Plain), plainInfo, start)[warmUp..], Sound(video, info, start)[warmUp..]), 0, 0.001);
            }
        }

        Assert.Equal(
            await _videoConverter.ReadPosterAsync(MediaInput.File(Plain), info, Token), await _videoConverter.ReadPosterAsync(video, info, Token));
    }

    [Fact]
    public async Task Canvas_repeats_without_a_gap()
    {
        MediaFixture.RequireVideoEncoder();
        var source = CreateVideo("a.mp4", 5, 30, "-c:v", "mpeg4", "-q:v", "2", "-an");
        await using var work = _videos.CreateWork();
        var info = await _videoConverter.ConvertCanvasAsync(source, work, new VideoClip(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)), cancellationToken: Token);
        var id = Guid.NewGuid();
        _videos.Commit(work, ManagedFileKind.Canvas, id);
        var canvas = _videos.Find(ManagedFileKind.Canvas, id)!;

        Assert.False(info.HasAudio);
        Assert.Equal(3, info.Duration.TotalSeconds, 0.05);
        var count = (int)Math.Round(info.Duration.TotalSeconds * info.FrameRate);
        var once = Frames(new VideoRequest(canvas, info), TimeSpan.Zero, count);
        Assert.Equal(count, once.Distinct().Count());
        Assert.Equal([.. once, .. once, .. once[..10]], Frames(new VideoRequest(canvas, info, IsLoop: true), TimeSpan.Zero, (2 * count) + 10));
    }

    [Fact]
    public async Task Broken_files_and_a_locked_account_are_reported_as_errors()
    {
        MediaFixture.RequireVideoEncoder();
        await using var work = _videos.CreateWork();
        var info = await _videoConverter.ConvertAsync(CreateVideo("a.mp4", 3, 30, "-c:v", "mpeg4", "-an"), work, cancellationToken: Token);
        var id = Guid.NewGuid();
        _videos.Commit(work, ManagedFileKind.Video, id);
        var video = _videos.Find(ManagedFileKind.Video, id)!;
        var music = await ImportAsync(CreateAudio("a.wav", 3, 44100, 2, "-c:a", "pcm_s16le"));

        // Bozuk kaynak "dönüştürülemedi" değil, okuma hatasıdır; geçici dosya kalmaz.
        await using (var broken = _music.CreateWork(".audio"))
        {
            await File.WriteAllTextAsync(Plain, "bu bir ses değil", Token);
            await Assert.ThrowsAsync<MediaException>(() => _converter.ConvertAsync(Plain, broken, cancellationToken: Token));
        }

        using var playing = new FrameReader(MediaFixture.Runner, new VideoRequest(video, info), TimeSpan.Zero, 64, 36);
        using var stream = music.Open();
        Assert.Equal(1, stream.Read(new byte[1]));
        _media.Close();
        Assert.Throws<IOException>(() => stream.Read(new byte[1]));
        Assert.Throws<IOException>(() => music.Open());
        Assert.Throws<IOException>(() => _music.CreateWork(".audio"));
        Assert.Throws<IOException>(() => new FrameReader(MediaFixture.Runner, new VideoRequest(video, info), TimeSpan.Zero, 64, 36));
        Assert.Null(await _videoConverter.ReadPosterAsync(video, info, Token));
    }

    /// <summary>Bozuk bir dosya yalnız kendi işini durdurur: ölçüm boş döner, dışa aktarma şarkıyı başarısız sayar.</summary>
    [Fact]
    public async Task Unreadable_song_stops_neither_the_measurement_nor_the_export()
    {
        var good = await ImportAsync(CreateAudio("a.mp3", 2, 44100, 2, "-c:a", "libmp3lame", "-b:a", "192k"));
        var content = ReadAll(good.Open());
        var closed = MediaInput.Decrypted(".mp3", () => throw new IOException("bozuk"));
        var broken = MediaInput.Decrypted(".mp3", () => new BrokenStream(content, content.Length / 2));
        var analyzer = new LoudnessAnalyzer(MediaFixture.Runner);

        Assert.Null(await analyzer.AnalyzeAsync([closed], Token));
        Assert.Null(await analyzer.AnalyzeAsync([good, closed], Token));

        foreach (var source in new[] { closed, broken })
        {
            var exception = await Assert.ThrowsAsync<MediaException>(() => new AudioExporter(MediaFixture.Runner).ExportAsync(
                source, Path.Combine(_root, $"{Guid.NewGuid():N}.mp3"), MusicFormat.Mp3, Tags, cancellationToken: Token));
            Assert.Equal(ImportError.SourceUnreadable, exception.Error);
        }
    }

    /// <summary>Ortası bozuk video, sonuna gelmiş gibi değil hata olarak görünür. Sağlam video sonunda hata vermez.</summary>
    [Fact]
    public async Task Video_broken_in_the_middle_is_a_failure_and_not_the_end()
    {
        MediaFixture.RequireVideoEncoder();
        await using var work = _videos.CreateWork();
        var info = await _videoConverter.ConvertAsync(CreateVideo("a.mp4", 6, 30, "-c:v", "mpeg4", "-an"), work, cancellationToken: Token);
        var content = ReadAll(work.Content.Open());

        Assert.False(FailsAt(MediaInput.Decrypted(".mp4", () => new MemoryStream(content))));
        Assert.True(FailsAt(MediaInput.Decrypted(".mp4", () => new BrokenStream(content, content.Length / 2))));

        bool FailsAt(MediaInput source)
        {
            using var reader = new FrameReader(MediaFixture.Runner, new VideoRequest(source, info), TimeSpan.Zero, 64, 36);
            var (pixels, shown) = (new byte[64 * 36 * 4], 0L);
            Assert.True(SpinWait.SpinUntil(
                () => reader.TryCopy(TimeSpan.FromHours(1), pixels, 64 * 4, 64, 36, ref shown) && false || reader.HasEnded, 15000));
            Assert.True(shown > 0);
            return reader.HasFailed;
        }
    }

    /// <summary>Hazırlanmış bir MP4 yalnız "bozuk dosya" hatası verebilir; başka hata uygulamayı kapatırdı.</summary>
    [Fact]
    public async Task Malformed_mp4_never_causes_an_unexpected_error()
    {
        MediaFixture.RequireVideoEncoder();
        await using var work = _videos.CreateWork();
        await _videoConverter.ConvertAsync(CreateVideo("a.mp4", 3, 30, "-c:v", "mpeg4", "-c:a", "aac"), work, cancellationToken: Token);
        var video = ReadAll(work.Content.Open());
        var music = ReadAll((await ImportAsync(CreateAudio("a.m4a", 3, 44100, 2, "-c:a", "aac"))).Open());
        var random = new Random(7);
        var refused = 0;
        foreach (var (content, isVideo) in new[] { (video, true), (music, false) })
        {
            // Boylar ve adlar kutu başlıklarındadır; bozulmaların yarısı onlara denk getirilir.
            var boxes = Enumerable.Range(4, content.Length - 8).Where(at => Names.Any(name => content.AsSpan(at, 4).SequenceEqual(name))).ToList();
            Assert.True(boxes.Count > 10);
            for (var i = 0; i < 4000; i++)
            {
                var copy = (byte[])content.Clone();
                var box = boxes[random.Next(boxes.Count)];
                if (i % 2 == 0)
                {
                    copy[box - 1] = (byte)random.Next(24);
                    copy[box - 2] = 0;
                }
                else
                {
                    copy[Math.Min(copy.Length - 1, box + random.Next(40))] = (byte)random.Next(256);
                }

                try
                {
                    if (isVideo)
                    {
                        FragmentedVideo.Read(new MemoryStream(copy));
                        using var loop = new LoopingVideoStream(new MemoryStream(copy));
                        loop.ReadExactly(new byte[content.Length * 2]);
                    }
                    else
                    {
                        AacIndex.Read(new MemoryStream(copy));
                    }
                }
                catch (Exception exception) when (exception is InvalidDataException or IOException)
                {
                    refused++;
                }
            }
        }

        Assert.True(refused > 1000, $"{refused}");
    }

    private static byte[][] Names { get; } = [.. new[]
    {
        "moov", "trak", "tkhd", "mdia", "mdhd", "hdlr", "minf", "stbl", "stsd", "esds", "edts", "elst", "mvex", "trex",
        "moof", "traf", "tfhd", "tfdt", "trun", "mfra", "tfra", "mfro",
    }.Select(System.Text.Encoding.ASCII.GetBytes)];

    /// <summary>Verilen yerden sonra okuma hatası veren içerik.</summary>
    private sealed class BrokenStream(byte[] content, int end) : MemoryStream
    {
        public override long Length => content.Length;

        public override long Position { get; set; }

        public override long Seek(long offset, SeekOrigin origin) => Position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => Position + offset,
            _ => Length + offset,
        };

        public override int Read(Span<byte> buffer)
        {
            if (Position >= end)
            {
                throw new IOException("bozuk");
            }

            var part = content.AsSpan((int)Position, (int)Math.Min(buffer.Length, end - Position));
            part.CopyTo(buffer);
            Position += part.Length;
            return part.Length;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));
    }

    private static SongTags Tags { get; } = new() { Title = "Çığlık", Artists = ["Şule"] };

    private async Task<MediaInput> ImportAsync(string source)
    {
        await using var work = _music.CreateWork(".audio");
        var converted = await _converter.ConvertAsync(source, work, cancellationToken: Token);
        var id = Guid.NewGuid();
        _music.Commit(work, id, ArchiveFormat.ExtensionOf(converted.Archive));
        return _music.Find(id)!;
    }

    private string CreateAudio(string name, double seconds, int rate, int channels, params string[] encoding)
    {
        var path = Path.Combine(_root, name);
        var sound = FormattableString.Invariant($"aevalsrc='0.4*sin(2*PI*t*(200+20*t))':d={seconds}:s={rate}");
        MediaFixture.Run(["-f", "lavfi", "-i", sound, "-ac", $"{channels}", .. encoding, path]);
        return path;
    }

    private string CreateVideo(string name, double seconds, int rate, params string[] encoding)
    {
        var path = Path.Combine(_root, name);
        MediaFixture.Run(
            ["-f", "lavfi", "-i", $"testsrc2=s=320x180:r={rate}:d={seconds}", "-f", "lavfi", "-i", $"aevalsrc='0.4*sin(2*PI*t*(200+20*t))':d={seconds}:s=48000", .. encoding, path]);
        return path;
    }

    private static async Task<string> SoundOfAsync(string path) => (await MediaFixture.Runner.RunAsync(
        "ffmpeg", ["-nostdin", "-v", "error", "-i", path, "-map", "0:a:0", "-c:a", "pcm_s32le", "-f", "md5", "pipe:1"], null, Token)).Output.Trim();

    private static List<string> Frames(VideoRequest request, TimeSpan start, int count)
    {
        const int Width = 160, Height = 90;
        using var reader = new FrameReader(MediaFixture.Runner, request, start, Width, Height);
        var (frames, pixels, shown) = (new List<string>(), new byte[Width * Height * 4], 0L);
        for (var i = 0; i < count; i++)
        {
            var position = start + TimeSpan.FromSeconds((i + 0.5) / Math.Min(request.Info.FrameRate, 60));
            Assert.True(SpinWait.SpinUntil(() => reader.TryCopy(position, pixels, Width * 4, Width, Height, ref shown) || reader.HasEnded, 15000));
            if (shown != i + 1)
            {
                break;
            }

            frames.Add(Convert.ToHexStringLower(MD5.HashData(pixels)));
        }

        return frames;
    }

    private static float[] Sound(MediaInput source, VideoInfo info, TimeSpan start)
    {
        using var reader = new SoundReader(MediaFixture.Runner, new VideoRequest(source, info), start);
        Assert.True(SpinWait.SpinUntil(() => reader.IsReady, 15000));
        var samples = new float[4000];
        reader.Take(samples);
        return samples;
    }

    private static float[] Read(IAudioDecoder decoder, int frames)
    {
        var target = new float[frames * decoder.Channels];
        for (var filled = 0; filled < target.Length && decoder.Read(target.AsSpan(filled)) is > 0 and var read;)
        {
            filled += read * decoder.Channels;
        }

        return target;
    }

    private static double Difference(float[] expected, float[] actual) => expected.Zip(actual, (first, second) => Math.Abs(first - second)).Average();

    private static byte[] ReadAll(Stream stream)
    {
        using (stream)
        {
            var target = new MemoryStream();
            stream.CopyTo(target);
            return target.ToArray();
        }
    }

    private sealed class Recorder(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }
}
