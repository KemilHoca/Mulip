using System.Diagnostics;
using System.Security.Cryptography;
using ATL;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Core.Library;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>MP3 ve AAC olduğu gibi saklanır ve çalınır (Belge 01 §7, 23.12.2026). Sesler gerçek FFmpeg ile üretilir.</summary>
public sealed class KeptAudioTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly AudioConverter _converter = new(MediaFixture.Runner);
    private readonly SoundFlowAudio _audio = new();
    private readonly AudioDecoders _decoders;

    public KeptAudioTests()
    {
        // ATL ayarı bütün süreçte ortaktır; başka bir testin önce çalışıp çalışmamasına bağlı kalınmaz.
        AtlDefaults.Apply();
        MediaFixture.RequireFfmpeg();
        _decoders = new AudioDecoders(_audio, MediaFixture.Runner);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Target => Path.Combine(_root, "kopya.audio");

    public void Dispose()
    {
        _converter.Dispose();
        _audio.Dispose();
        TestFolder.Delete(_root);
    }

    /// <summary>Sesin kendisi karşılaştırılır: kopya çözülünce kaynakla aynı örnekleri verir, dosya büyümez, etiket kalmaz.</summary>
    [Theory]
    [InlineData("a.mp3", "mp3", 44100, 2, "-c:a", "libmp3lame", "-b:a", "320k")]
    [InlineData("a.mp3", "mp3", 48000, 2, "-c:a", "libmp3lame", "-q:a", "2")]
    [InlineData("a.mp3", "mp3", 44100, 2, "-c:a", "libmp3lame", "-q:a", "4", "-write_xing", "0")]
    [InlineData("a.mp3", "mp3", 44100, 2, "-c:a", "libmp3lame", "-b:a", "128k", "-write_xing", "0")]
    [InlineData("a.mp3", "mp3", 22050, 1, "-c:a", "libmp3lame", "-b:a", "64k")]
    [InlineData("a.mp3", "mp3", 11025, 1, "-c:a", "libmp3lame", "-b:a", "32k")]
    [InlineData("a.avi", "mp3", 44100, 2, "-c:a", "libmp3lame", "-b:a", "192k")]
    [InlineData("a.m4a", "aac", 44100, 2, "-c:a", "aac", "-b:a", "256k")]
    [InlineData("a.m4a", "aac", 48000, 1, "-c:a", "aac", "-b:a", "96k")]
    [InlineData("a.m4a", "aac", 48000, 6, "-c:a", "aac", "-b:a", "384k")]
    [InlineData("a.mkv", "aac", 48000, 2, "-c:a", "aac", "-b:a", "192k")]
    [InlineData("a.ts", "aac", 48000, 2, "-c:a", "aac", "-b:a", "192k")]
    public async Task Compressed_sound_is_copied_unchanged(string name, string codec, int rate, int channels, params string[] encoding)
    {
        var source = Create(name, 6, rate, channels, encoding);
        if (Path.GetExtension(name) is ".mp3" or ".m4a")
        {
            MediaFixture.Tag(source, track => (track.Title, track.Artist) = ("Çığlık", "Şule"));
        }

        var before = await File.ReadAllBytesAsync(source, Token);
        var progress = new List<double>();

        var kept = await _converter.ConvertAsync(source, Target, new Recorder(progress), Token);

        Assert.Equal((codec, rate, channels, true), (kept.Archive.Codec, kept.Archive.SampleRate, kept.Archive.Channels, kept.IsBitExact));
        Assert.Equal(await SoundOfAsync(source), await SoundOfAsync(Target));
        Assert.True(new FileInfo(Target).Length < (before.Length * 1.05) + 4096, $"{before.Length} -> {new FileInfo(Target).Length}");
        Assert.Equal(new FileInfo(Target).Length, kept.Archive.SizeBytes);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(Target, Token))), kept.Sha256);
        Assert.InRange(kept.Duration.TotalSeconds, 5.95, 6.15);
        Assert.Equal((1, true), (progress[^1], progress.SequenceEqual(progress.Order())));

        Assert.Equal(("", ""), (new Track(Target).Title, new Track(Target).Artist));
        Assert.Equal(before, await File.ReadAllBytesAsync(source, Token));
    }

    /// <summary>Kapaklı ve bozuk bölümlü MP3 de kopyalanır veya FLAC olur; ses her iki yolda kaynaktakiyle aynıdır.</summary>
    [Fact]
    public async Task Damaged_mp3_still_sounds_like_its_source()
    {
        var source = Create("a.mp3", 8, 44100, 2, "-c:a", "libmp3lame", "-b:a", "192k");
        var bytes = await File.ReadAllBytesAsync(source, Token);
        Random.Shared.NextBytes(bytes.AsSpan(bytes.Length / 2, 3000));
        await File.WriteAllBytesAsync(source, bytes.AsMemory(0, bytes.Length * 9 / 10), Token);

        var converted = await _converter.ConvertAsync(source, Target, cancellationToken: Token);

        Assert.InRange(converted.Duration.TotalSeconds, 6.5, 7.6);
        if (converted.IsBitExact)
        {
            Assert.Equal(await SoundOfAsync(source), await SoundOfAsync(Target));
        }

        using var stream = File.OpenRead(Target);
        using var decoder = _decoders.Open(stream);
        Assert.Equal(converted.Duration.TotalSeconds, ReadAll(decoder).Length / 2 / 44100.0, 0.15);
    }

    /// <summary>Yarım inmiş dosya, yazdığı süreden kısa olduğu için eklenmez; sessizce eksik şarkı oluşmaz.</summary>
    [Theory]
    [InlineData("a.mp3", "-c:a", "libmp3lame", "-b:a", "192k")]
    [InlineData("a.m4a", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart")]
    public async Task Half_downloaded_file_is_rejected(string name, params string[] encoding)
    {
        var source = Create(name, 20, 44100, 2, encoding);
        var bytes = await File.ReadAllBytesAsync(source, Token);
        await File.WriteAllBytesAsync(source, bytes.AsMemory(0, bytes.Length / 2), Token);

        var error = await Assert.ThrowsAsync<MediaException>(() => _converter.ConvertAsync(source, Target, cancellationToken: Token));

        Assert.Equal(ImportError.VerificationFailed, error.Error);
    }

    /// <summary>Süresi okunamayan WMA'da FFmpeg'in tahmini yanlıştır; sağlam şarkı bu yüzden reddedilmez.</summary>
    [Fact]
    public async Task Song_with_an_estimated_length_is_accepted()
    {
        var source = Create("a.wma", 20, 44100, 2, "-c:a", "wmav2", "-b:a", "128k");
        var bytes = await File.ReadAllBytesAsync(source, Token);

        // Dosya, başlığında yazan boydan çok büyükse FFmpeg yazılı süreye güvenmez; büyük kapak eklenmiş WMA'da böyle olur.
        await File.WriteAllBytesAsync(source, [.. bytes, .. new byte[bytes.Length / 2]], Token);

        var converted = await _converter.ConvertAsync(source, Target, cancellationToken: Token);

        Assert.Equal("flac", converted.Archive.Codec);
        Assert.InRange(converted.Duration.TotalSeconds, 19.9, 20.2);
    }

    /// <summary>Oynatıcının bütün dosyayı ve ileri sarılan yerleri doğru çaldığı, FFmpeg'in çözdüğü sesle karşılaştırılır.</summary>
    [Theory]
    [InlineData("a.mp3", 44100, 2, "-c:a", "libmp3lame", "-b:a", "320k")]
    [InlineData("a.mp3", 44100, 2, "-c:a", "libmp3lame", "-q:a", "2")]
    [InlineData("a.mp3", 22050, 1, "-c:a", "libmp3lame", "-b:a", "8k")]
    [InlineData("a.mp3", 32000, 2, "-c:a", "libmp3lame", "-b:a", "64k")]
    [InlineData("a.mp3", 48000, 2, "-c:a", "libmp3lame", "-q:a", "4", "-write_xing", "0")]
    [InlineData("a.m4a", 44100, 2, "-c:a", "aac", "-b:a", "192k", "-aac_pns", "0")]
    [InlineData("a.m4a", 48000, 1, "-c:a", "aac", "-b:a", "96k", "-aac_pns", "0")]
    [InlineData("a.mkv", 48000, 2, "-c:a", "aac", "-b:a", "192k", "-aac_pns", "0")]
    [InlineData("a.ts", 48000, 6, "-c:a", "aac", "-b:a", "384k", "-aac_pns", "0")]
    public async Task Player_plays_and_seeks_to_the_right_place(string name, int rate, int channels, params string[] encoding)
    {
        var source = Create(name, 40, rate, channels, encoding);
        await _converter.ConvertAsync(source, Target, cancellationToken: Token);
        var expected = await DecodeAsync(Target);
        using var stream = File.OpenRead(Target);
        using var decoder = _decoders.Open(stream);
        Assert.Equal((rate, channels), (decoder.SampleRate, decoder.Channels));
        Assert.Equal(expected.Length / channels / (double)rate, decoder.LengthFrames / (double)rate, 0.03);

        var all = ReadAll(decoder);
        Assert.Equal(expected.Length / channels / (double)rate, all.Length / channels / (double)rate, 0.03);
        Assert.True(Difference(expected, 0, all, Math.Min(all.Length, expected.Length)) < 0.001);

        foreach (var second in (double[])[25.3, 0, 39.5, 3.01, 0.01, 31])
        {
            var frame = (long)(second * rate);
            Assert.True(decoder.Seek(frame));
            var heard = new float[rate / 5 * channels];
            Assert.Equal(heard.Length / channels, Fill(decoder, heard));
            var difference = Difference(expected, (int)frame * channels, heard, heard.Length);
            Assert.True(difference < 0.001, $"{second} sn: fark {difference}");
        }

        Assert.True(decoder.Seek(decoder.LengthFrames));
        Assert.Equal(0, decoder.Read(new float[4096 * channels]));
    }

    /// <summary>FFmpeg dosyayı kendisi açmaz: çalan AAC şarkı da kalıcı olarak silinebilir ve süreç geride kalmaz.</summary>
    [Fact]
    public async Task Playing_aac_can_be_deleted_and_leaves_no_process()
    {
        var store = new DemoMediaStore(new MulipDataPaths(_root));
        var id = Guid.NewGuid();
        var work = store.CreateWorkFile(".audio");
        await _converter.ConvertAsync(Create("a.m4a", 60, 48000, 2, "-c:a", "aac", "-b:a", "192k"), work, cancellationToken: Token);
        store.Commit(work, id, ArchiveFormat.Aac);
        var voice = new Voice(new EngineTrack(Guid.NewGuid(), () => store.OpenAudio(id), 1), TimeSpan.FromSeconds(20), _decoders);
        Assert.True(SpinWait.SpinUntil(() => voice.LengthFrames > 0, 5000));
        var path = store.PathOf(id);

        Assert.True(store.Delete(id));

        Assert.False(File.Exists(path));
        voice.Dispose();
        Assert.True(SpinWait.SpinUntil(() => !Directory.Exists(_root) || CanRecreate(path), 5000));
        Assert.Equal(60, voice.LengthFrames / 48000.0, 0.1);
    }

    [Fact]
    public async Task Broken_files_are_reported_instead_of_ending_silently()
    {
        await _converter.ConvertAsync(Create("a.m4a", 30, 44100, 2, "-c:a", "aac", "-b:a", "192k"), Target, cancellationToken: Token);
        var good = await File.ReadAllBytesAsync(Target, Token);

        // Kesilmiş, başlığı bozulmuş ve hiç ses olmayan dosyalar açılmaz.
        foreach (var length in (int[])[6, 30, 300, good.Length / 2, good.Length - 1])
        {
            Assert.Throws<InvalidDataException>(() => _decoders.Open(new MemoryStream(good[..length])));
        }

        for (var at = 0; at < 900; at++)
        {
            var damaged = (byte[])good.Clone();
            damaged[at] ^= 0xFF;
            var error = Record.Exception(() => _decoders.Open(new MemoryStream(damaged)).Dispose());
            Assert.True(error is null or InvalidDataException, $"{at}: {error}");
        }

        // Okunurken kopan disk: parça bitmiş sayılmaz.
        using var decoder = _decoders.Open(new FailingStream(good, good.Length / 2));
        Assert.Throws<IOException>(() => ReadAll(decoder));
    }

    /// <summary>Şifreli müzik ileride aynı yoldan çalınacak: AAC, diske yazılmadan şifreli akıştan da çözülür.</summary>
    [Fact]
    public async Task Aac_plays_from_an_encrypted_stream()
    {
        await _converter.ConvertAsync(Create("a.m4a", 60, 44100, 2, "-c:a", "aac", "-b:a", "320k", "-aac_pns", "0"), Target, cancellationToken: Token);
        var plain = await File.ReadAllBytesAsync(Target, Token);
        using var key = MasterKey.Generate();
        var (account, song) = (Guid.NewGuid(), Guid.NewGuid());
        var encrypted = new MemoryStream();
        EncryptedMedia.Encrypt(key, account, song, new MemoryStream(plain), encrypted);

        using var expected = _decoders.Open(new MemoryStream(plain));
        using var opened = EncryptedMedia.OpenRead(key, account, song, new MemoryStream(encrypted.ToArray()));
        using var actual = _decoders.Open(opened);
        foreach (var second in (int[])[0, 45, 7])
        {
            Assert.True(expected.Seek(second * 44100) && actual.Seek(second * 44100));
            var (left, right) = (new float[40000], new float[40000]);
            Assert.Equal((20000, 20000), (Fill(expected, left), Fill(actual, right)));
            Assert.Equal(left, right);
        }
    }

    /// <summary>Kütüphanedeki eski FLAC'lar ile yeni MP3 ve AAC'ler yan yana durur; denetim, silme ve dışa aktarma hepsinde çalışır.</summary>
    [Fact]
    public async Task Mixed_library_is_inspected_measured_exported_and_deleted()
    {
        var workspace = new DemoWorkspace(new MulipDataPaths(Path.Combine(_root, "veri")));
        using var library = new LibraryService(workspace.Library, TimeProvider.System, workspace.Media, workspace.Artwork);
        await library.LoadAsync(Token);
        var exporter = new MusicExportService(workspace, library, new AudioExporter(MediaFixture.Runner), TimeProvider.System);
        (string Name, string Codec, string Extension, string[] Encoding)[] kinds =
        [
            ("a.wav", "flac", ".flac", ["-c:a", "pcm_s16le"]),
            ("b.mp3", "mp3", ".mp3", ["-c:a", "libmp3lame", "-b:a", "192k"]),
            ("c.m4a", "aac", ".m4a", ["-c:a", "aac", "-b:a", "192k"]),
        ];
        var songs = new List<Guid>();
        foreach (var kind in kinds)
        {
            var song = (await library.AddSongAsync(new SongDraft(kind.Name, "Şule", "0:03"))).Id!.Value;
            var work = workspace.Media.CreateWorkFile(".audio");
            var converted = await _converter.ConvertAsync(Create(kind.Name, 3, 44100, 2, kind.Encoding), work, cancellationToken: Token);
            var media = new MediaAsset
            {
                Id = Guid.NewGuid(), SongId = song, Source = converted.Source, Archive = converted.Archive, Sha256 = converted.Sha256,
                IsBitExact = converted.IsBitExact, LastModifiedAt = DateTimeOffset.UtcNow,
            };
            workspace.Media.Commit(work, media.Id, ArchiveFormat.ExtensionOf(converted.Archive));
            await library.ReplaceAllAsync(library.Current with { Media = [.. library.Current.Media, media] });
            Assert.Equal(kind.Extension, Path.GetExtension(workspace.Media.PathOf(media.Id)));
            songs.Add(song);
        }

        await library.LoadAsync(Token);
        Assert.Equal(["flac", "mp3", "aac"], library.Current.Media.Select(media => media.Archive.Codec));
        Assert.Empty(await workspace.InspectAllAsync(Token));
        Assert.Equal(3, workspace.Media.List().Count);
        var files = library.Current.Media.Select(media => workspace.Media.PathOf(media.Id)).ToList();
        Assert.NotNull(await new LoudnessAnalyzer(MediaFixture.Runner).AnalyzeAsync(files, Token));

        for (var index = 0; index < songs.Count; index++)
        {
            foreach (var format in Enum.GetValues<MusicFormat>())
            {
                var path = Path.Combine(_root, $"{index}{MusicExportService.ExtensionOf(format)}");
                Assert.True((await exporter.ExportAsync([songs[index]], format, path, false, "?", _ => "", null, Token)).Succeeded);
                var read = await new MediaReader(MediaFixture.Runner).ReadAsync(path, Token);
                Assert.Equal((kinds[index].Name, "Şule"), (read.Title, read.Artists[0]));
                Assert.InRange(read.Duration.TotalSeconds, 2.9, 3.2);

                // Kopya zaten bu biçimdeyse ses bir daha sıkıştırılmaz; kayıpsız biçimlerde de aynı kalır.
                var isSameFormat = (kinds[index].Codec, format) is ("flac", MusicFormat.Flac) or ("mp3", MusicFormat.Mp3) or ("aac", MusicFormat.M4a);
                if (isSameFormat)
                {
                    Assert.Equal(await SoundOfAsync(files[index]), await SoundOfAsync(path));
                }
            }
        }

        // Kayıp dosya kendi adıyla bildirilir, fazladan dosya bulunur.
        File.Move(files[1], Path.Combine(Path.GetDirectoryName(files[1])!, $"{Guid.NewGuid():D}.mp3"));
        Assert.Equal(2, (await workspace.InspectAllAsync(Token)).Count);

        foreach (var song in songs)
        {
            await library.MoveToTrashAsync(song);
            await library.DeletePermanentlyAsync(song);
        }

        Assert.False(File.Exists(files[0]) || File.Exists(files[2]));
    }

    [Fact]
    public void One_song_never_has_two_files()
    {
        var store = new DemoMediaStore(new MulipDataPaths(_root));
        var id = Guid.NewGuid();
        foreach (var extension in ArchiveFormat.Extensions)
        {
            var work = store.CreateWorkFile(".audio");
            File.WriteAllText(work, extension);
            store.Commit(work, id, extension);
            Assert.Equal((id, extension), (Assert.Single(store.List()), File.ReadAllText(store.PathOf(id))));
        }

        Assert.True(store.Delete(id));
        Assert.Empty(store.List());
        Assert.True(store.Delete(id));
    }

    /// <summary>Perdesi sürekli değişen ses: yanlış yerden çalınan bölüm doğru yerdekiyle karışmaz.</summary>
    private string Create(string name, double seconds, int rate, int channels, params string[] encoding)
    {
        var path = Path.Combine(_root, name);
        var sound = FormattableString.Invariant($"aevalsrc='0.4*sin(2*PI*t*(200+20*t))':d={seconds}:s={rate}");
        MediaFixture.Run(["-f", "lavfi", "-i", sound, "-ac", $"{channels}", .. encoding, path]);
        return path;
    }

    private static async Task<string> SoundOfAsync(string path) => (await MediaFixture.Runner.RunAsync(
        "ffmpeg", ["-nostdin", "-v", "error", "-i", path, "-map", "0:a:0", "-c:a", "pcm_s32le", "-f", "md5", "pipe:1"], null, Token)).Output.Trim();

    private async Task<float[]> DecodeAsync(string path)
    {
        var raw = Path.Combine(_root, "cozulen.raw");
        MediaFixture.Run("-i", path, "-map", "0:a:0", "-c:a", "pcm_f32le", "-f", "f32le", raw);
        var bytes = await File.ReadAllBytesAsync(raw, Token);
        return System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(bytes).ToArray();
    }

    private static float[] ReadAll(IAudioDecoder decoder)
    {
        var all = new List<float>();
        var buffer = new float[4096 * decoder.Channels];
        while (decoder.Read(buffer) is > 0 and var frames)
        {
            all.AddRange(buffer.AsSpan(0, frames * decoder.Channels));
        }

        return [.. all];
    }

    private static int Fill(IAudioDecoder decoder, float[] target)
    {
        var filled = 0;
        while (filled < target.Length && decoder.Read(target.AsSpan(filled)) is > 0 and var frames)
        {
            filled += frames * decoder.Channels;
        }

        return filled / decoder.Channels;
    }

    private static double Difference(float[] expected, int start, float[] actual, int count)
    {
        var sum = 0.0;
        for (var index = 0; index < count; index++)
        {
            sum += Math.Abs(expected[start + index] - actual[index]);
        }

        return sum / count;
    }

    private static bool CanRecreate(string path)
    {
        try
        {
            File.WriteAllText(path, "");
            File.Delete(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private sealed class Recorder(List<double> values) : IProgress<double>
    {
        public void Report(double value) => values.Add(value);
    }

    /// <summary>Başlıkları okunabilen, ses verisi yarısından sonra okunamayan dosya.</summary>
    private sealed class FailingStream(byte[] content, long failsAfter) : MemoryStream(content)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            count > 4096 && Position + count > failsAfter ? throw new IOException("disk") : base.Read(buffer, offset, count);
    }
}
