using System.Globalization;
using System.Security.Cryptography;
using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Core.Library;
using Mulip.Infrastructure.Audio;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Müziğin Mulip'teki kopyasını oluşturur. MP3 ve AAC yeniden kodlanmaz: ses verisi olduğu gibi kopyalanır. Diğer biçimler ve
/// kopyası doğrulanamayan dosyalar FLAC olur.
/// </summary>
public sealed class AudioConverter(FfmpegRunner ffmpeg) : IAudioConverter, IDisposable
{
    private static readonly TimeSpan LossyDurationTolerance = TimeSpan.FromSeconds(1);

    /// <summary>Oynatıcının bulduğu uzunluk ile çözülen sesin uzunluğu arasında kabul edilen fark.</summary>
    private static readonly TimeSpan PlayerTolerance = TimeSpan.FromSeconds(0.1);

    private static readonly string[] Bare = ["-map_metadata", "-1", "-map_metadata:s:a", "-1", "-map_chapters", "-1", "-fflags", "+bitexact"];

    private static readonly KeepMethod[] Mp3Copies =
    [
        new(["-f", "mp3", "-id3v2_version", "0", "-write_id3v1", "0"]),

        // Uzunluk başlığı olmayan MP3'e başlık eklenirse baştaki sessizlik kırpılır ve ses kaynaktan farklı olur.
        new(["-f", "mp3", "-id3v2_version", "0", "-write_id3v1", "0", "-write_xing", "0"]),
    ];

    /// <summary>Boruya yazarken uzunluk başlığı sonradan eklenemez; önce sesin kendisi bayt bayt alınır.</summary>
    private static readonly KeepMethod[] Mp3StreamCopies = [new([], CopiesBytes: true), Mp3Copies[1]];

    /// <summary>Birer saniyelik parçalar (bkz. <see cref="AacIndex"/>). Başlık, baştaki dolgunun uzunluğunu da taşır.</summary>
    private static readonly KeepMethod AacCopy =
        new(["-bsf:a", "aac_adtstoasc", "-f", "mp4", "-movflags", "delay_moov+default_base_moof", "-frag_duration", "1000000"]);

    /// <summary>FLAC'ta tek bir bozuk kare bile hata sayılır.</summary>
    private static readonly string[] Strict = ["-xerror", "-err_detect", "crccheck+explode"];

    private readonly SoundFlowAudio _audio = new();

    private readonly AudioProbe _probe = new(ffmpeg);

    public async Task<ConvertedAudio> ConvertAsync(
        string source, IMediaWork target, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var probed = await _probe.ProbeAsync(source, cancellationToken).ConfigureAwait(false);
        if (probed.Duration.TotalSeconds > SongDuration.MaxSeconds)
        {
            throw new MediaException(ImportError.TooLong);
        }

        progress = progress is null ? null : new ForwardProgress(progress);
        if (CopiesOf(probed, isStream: target.Content.Path is null) is { } copies
            && await TryKeepAsync(source, target, probed, copies, progress, cancellationToken).ConfigureAwait(false) is { } kept)
        {
            return kept;
        }

        // FLAC en çok 24 bit saklar. Kayıplı kaynakta 16 bit yeterlidir: kodlama zaten bundan fazlasını atmıştır.
        var needs24Bits = probed is { IsLossless: true, Info.BitDepth: > 16 };
        string[] precision = needs24Bits
            ? ["-sample_fmt", "s32", "-bits_per_raw_sample", "24"]
            : ["-sample_fmt", "s16"];

        await WriteAsync(
            source,
            ["-map_metadata", "-1", "-map_metadata:s:a", "-1", "-map_chapters", "-1",
                "-fflags", "+bitexact", "-flags:a", "+bitexact",
                "-c:a", "flac", .. precision, "-f", "flac"],
            target,
            position =>
            {
                if (probed.Duration > TimeSpan.Zero)
                {
                    progress?.Report(Math.Clamp(position / probed.Duration, 0, 1));
                }
            },
            cancellationToken).ConfigureAwait(false);

        var archive = await VerifyAsync(source, target, probed, cancellationToken).ConfigureAwait(false);
        progress?.Report(1);
        return new ConvertedAudio(
            probed.Info,
            WithBitRate(archive.Info, target, archive.Duration),
            archive.Duration,
            await HashFileAsync(target.Content, cancellationToken).ConfigureAwait(false),
            probed is { IsLossless: true, Info.BitDepth: > 0 and <= 24 });
    }

    public void Dispose() => _audio.Dispose();

    /// <summary>
    /// Kaynağın denenecek kopyalama yolları; yeniden kodlanması gereken biçimde <c>null</c>. AAC'nin yalnız yaygın türü (LC) kopyalanır:
    /// HE-AAC'de paket uzunluğu ve hız farklıdır, onlar FLAC olur.
    /// </summary>
    private static KeepMethod[]? CopiesOf(ProbedAudio probed, bool isStream) => probed switch
    {
        { Info.Codec: "mp3" } => isStream ? Mp3StreamCopies : Mp3Copies,
        { Info.Codec: "aac", Profile: "LC", Padding: 0 } => [AacCopy],

        // MKV zamanı milisaniyeye yuvarlar; dolgunun uzunluğu birkaç örnek kayar ve kaynağın bildirdiği değerle düzeltilir.
        { Info.Codec: "aac", Profile: "LC" } => [AacCopy, AacCopy with { Priming = probed.Padding }],
        _ => null,
    };

    /// <returns>Kopyanın sesi kaynakla birebir aynı değilse veya oynatıcı onu açamıyorsa <c>null</c>.</returns>
    private async Task<ConvertedAudio?> TryKeepAsync(
        string source, IMediaWork target, ProbedAudio probed, KeepMethod[] copies, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        try
        {
            var expected = await MeasureAsync(MediaInput.File(source), Report(0), cancellationToken).ConfigureAwait(false);
            if (IsDurationReliable(source, probed) && expected.Duration < probed.Duration - LossyDurationTolerance)
            {
                // Yarım inmiş dosya, kendi yazdığı süreden kısadır; öteki yol bunu hata olarak bildirir.
                return null;
            }

            foreach (var copy in copies)
            {
                if (!copy.CopiesBytes)
                {
                    await WriteAsync(source, ["-c:a", "copy", .. Bare, .. copy.Arguments], target, _ => { }, cancellationToken).ConfigureAwait(false);
                }
                else if (!await Task.Run(() => TryCopyMp3(source, target), cancellationToken).ConfigureAwait(false))
                {
                    continue;
                }

                if (copy.Priming is { } priming)
                {
                    using var written = target.Content.Open();
                    var (offset, bytes) = AacIndex.PrimingPatch(written, priming);
                    written.Dispose();
                    target.Patch(offset, bytes);
                }

                var actual = await MeasureAsync(target.Content, Report(0.5), cancellationToken).ConfigureAwait(false);
                if (actual == expected && actual.Duration > TimeSpan.Zero
                    && await Task.Run(() => CanPlay(target.Content, probed.Info, actual.Duration), cancellationToken).ConfigureAwait(false))
                {
                    var archive = await _probe.ProbeAsync(target.Content, cancellationToken).ConfigureAwait(false);
                    progress?.Report(1);
                    return new ConvertedAudio(
                        probed.Info, WithBitRate(archive.Info, target, actual.Duration), actual.Duration, await HashFileAsync(target.Content, cancellationToken).ConfigureAwait(false), IsBitExact: true);
                }
            }
        }
        catch (Exception exception) when (exception is MediaException or InvalidDataException)
        {
            // Kopyalanamayan dosya FLAC'a dönüştürülür; dosyanın kendisi bozuksa hatayı o yol bildirir.
        }

        return null;

        Action<TimeSpan> Report(double start) => position =>
        {
            if (probed.Duration > TimeSpan.Zero)
            {
                progress?.Report(Math.Clamp(start + (position / probed.Duration / 2), start, start + 0.5));
            }
        };
    }

    /// <summary>Birden çok yol denenince ilerleme geriye gitmez.</summary>
    private sealed class ForwardProgress(IProgress<double> inner) : IProgress<double>
    {
        private double _highest = -1;

        public void Report(double value)
        {
            if (value > _highest)
            {
                _highest = value;
                inner.Report(value);
            }
        }
    }

    /// <param name="Arguments">FFmpeg'in çıktı seçenekleri.</param>
    /// <param name="Priming">Verilirse AAC'nin baştaki dolgusu bu değerle düzeltilir.</param>
    /// <param name="CopiesBytes">FFmpeg kullanılmaz; MP3'ün ses bölümü olduğu gibi alınır.</param>
    private sealed record KeepMethod(string[] Arguments, int? Priming = null, bool CopiesBytes = false);

    /// <summary>
    /// Kaynağın ilk ses akışını hedefe yazar. Düz dosyaya FFmpeg kendisi yazar; şifreli hedefe baytları Mulip alır ve yazmadan önce şifreler.
    /// </summary>
    private Task WriteAsync(
        string source, string[] encoding, IMediaWork target, Action<TimeSpan> onProgress, CancellationToken cancellationToken)
    {
        var path = target.Content.Path;
        return ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-y", "-progress", path is null ? "pipe:2" : "pipe:1", "-nostats",
                .. FfmpegRunner.Input(source, FfmpegRunner.SourceFormats),
                "-map", "0:a:0", .. encoding, path is null ? "pipe:1" : $"file:{path}"],
            feed: null,
            path is null ? target.Write : null,
            onProgress,
            cancellationToken);
    }

    /// <summary>Borudan okunan dosyanın boyu bilinmediği için FFmpeg bit hızını yazmaz veya tahmin eder.</summary>
    private static AudioInfo WithBitRate(AudioInfo info, IMediaWork target, TimeSpan duration) => target.Content.Path is null
        ? info with { BitRateKbps = (int)Math.Round(info.SizeBytes * 8 / duration.TotalSeconds / 1000) }
        : info;

    private static bool TryCopyMp3(string source, IMediaWork target)
    {
        using var file = MediaInput.File(source).Open();
        using var audio = Mp3Audio.TryOpen(file);
        if (audio is null)
        {
            return false;
        }

        target.Write(audio);
        return true;
    }

    private bool CanPlay(MediaInput content, AudioInfo source, TimeSpan duration)
    {
        try
        {
            using var stream = content.Open();
            using var decoder = new AudioDecoders(_audio, ffmpeg).Open(stream);
            var length = TimeSpan.FromSeconds((double)decoder.LengthFrames / decoder.SampleRate);
            return (decoder.SampleRate, decoder.Channels) == (source.SampleRate, source.Channels)
                && (length - duration).Duration() <= PlayerTolerance
                && decoder.Read(new float[1024 * decoder.Channels]) > 0;
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException)
        {
            return false;
        }
    }

    /// <summary>Çözülen sesin özeti ve gerçek uzunluğu. Dosya bozuksa kaynakta da kopyada da aynı yerde aynı sonuç çıkar.</summary>
    private async Task<(string Hash, TimeSpan Duration)> MeasureAsync(MediaInput input, Action<TimeSpan> onProgress, CancellationToken cancellationToken)
    {
        const string Label = "MD5=";
        var duration = TimeSpan.Zero;
        var (output, _) = await ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-progress", "pipe:1", "-nostats",
                .. FfmpegRunner.Input(input, FfmpegRunner.SourceFormats),
                "-map", "0:a:0", "-af", $"{Mp3Audio.TailFilter(input)}asetpts=N/SR/TB", "-c:a", "pcm_s32le", "-f", "md5", "pipe:1"],
            input,
            position =>
            {
                duration = position;
                onProgress(position);
            },
            cancellationToken).ConfigureAwait(false);
        var line = output.Split('\n').FirstOrDefault(line => line.Contains(Label, StringComparison.Ordinal))
            ?? throw new MediaException(ImportError.VerificationFailed);
        return (line[line.IndexOf(Label, StringComparison.Ordinal)..].Trim(), duration);
    }

    private static async Task<string> HashFileAsync(MediaInput input, CancellationToken cancellationToken)
    {
        await using var stream = input.Open();
        return Convert.ToHexStringLower(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// FLAC'ı hata toleranssız çözer. Kayıpsız kaynakta çözülmüş sesin kaynakla aynı olduğunu, kayıplıda
    /// sürenin eksilmediğini doğrular.
    /// </summary>
    private async Task<ProbedAudio> VerifyAsync(
        string source, IMediaWork target, ProbedAudio probed, CancellationToken cancellationToken)
    {
        ProbedAudio archive;
        string archiveHash;
        try
        {
            archiveHash = target.Content.Path is null
                ? await CompleteFlacAsync(target, cancellationToken).ConfigureAwait(false)
                : await HashSamplesAsync(target.Content, strict: true, cancellationToken).ConfigureAwait(false);
            archive = await _probe.ProbeAsync(target.Content, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is MediaException or InvalidDataException)
        {
            throw new MediaException(ImportError.VerificationFailed, exception.Message, exception);
        }

        var isSameShape = archive.Info.SampleRate == probed.Info.SampleRate && archive.Info.Channels == probed.Info.Channels;
        var isBitExactExpected = probed is { IsLossless: true, Info.BitDepth: > 0 and <= 24 };
        var isComplete = isBitExactExpected
            ? await HashSamplesAsync(MediaInput.File(source), strict: false, cancellationToken).ConfigureAwait(false) == archiveHash
            : archive.Duration >= await ExpectedDurationAsync(source, probed, cancellationToken).ConfigureAwait(false) - LossyDurationTolerance;

        return isSameShape && isComplete && archive.Duration > TimeSpan.Zero
            ? archive
            : throw new MediaException(ImportError.VerificationFailed);
    }

    /// <summary>
    /// Bazı videolar yalnız dosyanın toplam süresini yazar; ses görüntüden kısaysa sağlam kopya eksik sanılırdı. Bazı seslerde de süre
    /// yalnız tahmindir. Onlarda sesin gerçek uzunluğu baştan sona çözülerek ölçülür.
    /// </summary>
    private async Task<TimeSpan> ExpectedDurationAsync(string source, ProbedAudio probed, CancellationToken cancellationToken)
    {
        if (IsDurationReliable(source, probed))
        {
            return probed.Duration;
        }

        var measured = TimeSpan.Zero;
        await ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-progress", "pipe:1", "-nostats",
                .. FfmpegRunner.Input(source, FfmpegRunner.SourceFormats),
                "-map", "0:a:0", "-af", "asetpts=N/SR/TB", "-f", "null", "-"],
            position => measured = position,
            cancellationToken).ConfigureAwait(false);
        return measured;
    }

    private static bool IsDurationReliable(string source, ProbedAudio probed) =>
        !probed.IsDurationEstimated && (probed.IsDurationExact || !ImportScanner.IsVideo(source));

    private async Task<string> HashSamplesAsync(MediaInput input, bool strict, CancellationToken cancellationToken)
    {
        var (output, _) = await ffmpeg.RunAsync(
            "ffmpeg",
            [.. DecodeArguments(input, strict), "-f", "md5", "pipe:1"], input, onProgress: null, cancellationToken).ConfigureAwait(false);
        return output.Trim();
    }

    private static IEnumerable<string> DecodeArguments(MediaInput input, bool strict) =>
        ["-nostdin", "-hide_banner", "-v", "error", "-nostats", .. strict ? Strict : [],
            .. FfmpegRunner.Input(input, FfmpegRunner.SourceFormats),
            "-map", "0:a:0", "-c:a", "pcm_s32le"];

    /// <summary>Boruya yazılmış FLAC'ı baştan sona çözer; başlığa yazılamamış uzunluğu ve ses özetini tamamlar.</summary>
    /// <returns><see cref="HashSamplesAsync"/> ile aynı biçimde özet.</returns>
    private async Task<string> CompleteFlacAsync(IMediaWork target, CancellationToken cancellationToken)
    {
        var header = new byte[FlacHeader.Size];
        using (var stream = target.Content.Open())
        {
            stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false);
        }

        // FFmpeg her örneği 32 bitin üst baytlarında verir; FLAC'ın kendi özeti yalnız dolu baytlardan hesaplanır.
        var (channels, bitDepth) = FlacHeader.Read(header);
        var used = (bitDepth + 7) / 8;
        using var full = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        using var native = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        var samples = 0L;
        await ffmpeg.RunAsync(
            "ffmpeg",
            [.. DecodeArguments(target.Content, strict: true), "-f", "s32le", "pipe:1"], target.Content, onProgress: null, cancellationToken,
            output =>
            {
                var (buffer, packed) = (new byte[256 * 1024], new byte[256 * 1024]);
                while (output.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false) is > 0 and var read)
                {
                    full.AppendData(buffer, 0, read);
                    var count = read / sizeof(int);
                    for (var i = 0; i < count; i++)
                    {
                        buffer.AsSpan((i * sizeof(int)) + sizeof(int) - used, used).CopyTo(packed.AsSpan(i * used));
                    }

                    native.AppendData(packed, 0, count * used);
                    samples += count;
                }
            }).ConfigureAwait(false);
        var (offset, bytes) = FlacHeader.Complete(header, samples / channels, native.GetHashAndReset());
        target.Patch(offset, bytes);
        return $"MD5={Convert.ToHexStringLower(full.GetHashAndReset())}";
    }
}

/// <summary>EBU R128 ölçümüyle ReplayGain 2.0 (hedef -18 LUFS). Ses dosyasını değiştirmez.</summary>
public sealed class LoudnessAnalyzer(FfmpegRunner ffmpeg) : ILoudnessAnalyzer
{
    private const double TargetLufs = -18;
    private const double SilenceLufs = -69;
    private const string Meter = "ebur128=peak=sample:framelog=quiet";

    public async Task<Loudness?> AnalyzeAsync(IReadOnlyList<MediaInput> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return null;
        }

        try
        {
            return await AnalyzeCoreAsync(files, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            // Bozuk veya bu sırada silinen dosyanın düzeyi ölçülemez; bu, çağıranın işini durdurmaz.
            Errors.Report("loudness", exception);
            return null;
        }
    }

    private async Task<Loudness?> AnalyzeCoreAsync(IReadOnlyList<MediaInput> files, CancellationToken cancellationToken)
    {
        if (files.Count > 1 && files.Any(file => file.Path is null))
        {
            return await AnalyzeStreamsAsync(files, cancellationToken).ConfigureAwait(false);
        }

        // Albüm: parçalar tek bir ses gibi art arda ölçülür; ortalamaların ortalaması alınmaz.
        var normalized = string.Concat(files.Select((_, index) =>
            $"[{index}:a:0]aresample=48000,aformat=sample_fmts=dbl:channel_layouts=stereo[a{index}];"));
        var joined = string.Concat(files.Select((_, index) => $"[a{index}]"));
        var filter = files.Count == 1
            ? $"[0:a:0]{Mp3Audio.TailFilter(files[0])}{Meter}[out]"
            : $"{normalized}{joined}concat=n={files.Count}:v=0:a=1,{Meter}[out]";
        return await MeasureAsync(
            [.. files.SelectMany(file => FfmpegRunner.Input(file, FfmpegRunner.AudioFormats)), "-filter_complex", filter, "-map", "[out]"],
            FfmpegRunner.FeedOf(files[0]), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// FFmpeg'in tek standart girdisi olduğu için yolu olmayan parçalar sırayla çözülür ve tek bir ses gibi ölçen sürece verilir.
    /// </summary>
    private Task<Loudness?> AnalyzeStreamsAsync(IReadOnlyList<MediaInput> files, CancellationToken cancellationToken) => MeasureAsync(
        ["-protocol_whitelist", "pipe", "-format_whitelist", "f64le", "-f", "f64le", "-ar", "48000", "-ac", "2", "-i", "pipe:0", "-af", Meter],
        target =>
        {
            using (target)
            {
                try
                {
                    foreach (var file in files)
                    {
                        ffmpeg.RunAsync(
                            "ffmpeg",
                            ["-nostdin", "-hide_banner", "-v", "error", "-nostats", "-progress", "pipe:2", .. FfmpegRunner.Input(file, FfmpegRunner.AudioFormats),
                                "-map", "0:a:0", "-af", $"{Mp3Audio.TailFilter(file)}aresample=48000,aformat=sample_fmts=dbl:channel_layouts=stereo", "-f", "f64le", "pipe:1"],
                            file, _ => { }, cancellationToken, samples => samples.CopyTo(target)).GetAwaiter().GetResult();
                    }
                }
                catch (Exception exception) when (exception is MediaException or IOException or OperationCanceledException)
                {
                    return exception;
                }
            }

            return null;
        },
        cancellationToken);

    private async Task<Loudness?> MeasureAsync(
        IEnumerable<string> arguments, Func<Stream, Exception?>? feed, CancellationToken cancellationToken)
    {
        try
        {
            var (_, report) = await ffmpeg.RunAsync(
                "ffmpeg",
                ["-nostdin", "-hide_banner", "-nostats", "-progress", "pipe:1", .. arguments, "-f", "null", "-"],
                feed, receive: null, onProgress: _ => { }, cancellationToken).ConfigureAwait(false);

            return Read(report, "I:") is { } lufs && lufs > SilenceLufs && Read(report, "Peak:") is { } peak
                ? new Loudness(Math.Round(TargetLufs - lufs, 2), Math.Round(Math.Pow(10, peak / 20), 6))
                : null;
        }
        catch (MediaException)
        {
            return null;
        }
    }

    private static double? Read(string report, string label)
    {
        var line = report.Split('\n').LastOrDefault(line => line.TrimStart().StartsWith(label, StringComparison.Ordinal));
        var value = line?.Trim()[label.Length..].Trim().Split(' ')[0];
        return double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? number
            : null;
    }
}
