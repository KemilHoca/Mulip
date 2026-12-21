using System.Globalization;
using System.Security.Cryptography;
using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Infrastructure.Media;

public sealed class AudioConverter(FfmpegRunner ffmpeg) : IAudioConverter
{
    private static readonly TimeSpan LossyDurationTolerance = TimeSpan.FromSeconds(1);

    private readonly AudioProbe _probe = new(ffmpeg);

    public async Task<ConvertedAudio> ConvertAsync(
        string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var probed = await _probe.ProbeAsync(source, cancellationToken).ConfigureAwait(false);
        if (probed.Duration.TotalSeconds > SongDuration.MaxSeconds)
        {
            throw new MediaException(ImportError.TooLong);
        }

        // FLAC en çok 24 bit saklar. Kayıplı kaynakta 16 bit yeterlidir: kodlama zaten bundan fazlasını atmıştır.
        var needs24Bits = probed is { IsLossless: true, Info.BitDepth: > 16 };
        string[] precision = needs24Bits
            ? ["-sample_fmt", "s32", "-bits_per_raw_sample", "24"]
            : ["-sample_fmt", "s16"];

        await ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-y", "-progress", "pipe:1", "-nostats",
                .. FfmpegRunner.Input(source, FfmpegRunner.SourceFormats),
                "-map", "0:a:0", "-map_metadata", "-1", "-map_metadata:s:a", "-1", "-map_chapters", "-1",
                "-fflags", "+bitexact", "-flags:a", "+bitexact",
                "-c:a", "flac", .. precision, "-f", "flac", $"file:{target}"],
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

        await using var stream = File.OpenRead(target);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return new ConvertedAudio(
            probed.Info,
            archive.Info,
            archive.Duration,
            Convert.ToHexStringLower(hash),
            probed is { IsLossless: true, Info.BitDepth: > 0 and <= 24 });
    }

    /// <summary>
    /// FLAC'ı hata toleranssız çözer. Kayıpsız kaynakta çözülmüş sesin kaynakla aynı olduğunu, kayıplıda
    /// sürenin eksilmediğini doğrular.
    /// </summary>
    private async Task<ProbedAudio> VerifyAsync(
        string source, string target, ProbedAudio probed, CancellationToken cancellationToken)
    {
        ProbedAudio archive;
        string archiveHash;
        try
        {
            archive = await _probe.ProbeAsync(target, cancellationToken).ConfigureAwait(false);
            archiveHash = await HashSamplesAsync(target, strict: true, cancellationToken).ConfigureAwait(false);
        }
        catch (MediaException exception)
        {
            throw new MediaException(ImportError.VerificationFailed, exception.Message, exception);
        }

        var isSameShape = archive.Info.SampleRate == probed.Info.SampleRate && archive.Info.Channels == probed.Info.Channels;
        var isBitExactExpected = probed is { IsLossless: true, Info.BitDepth: > 0 and <= 24 };
        var isComplete = isBitExactExpected
            ? await HashSamplesAsync(source, strict: false, cancellationToken).ConfigureAwait(false) == archiveHash
            : archive.Duration >= await ExpectedDurationAsync(source, probed, cancellationToken).ConfigureAwait(false) - LossyDurationTolerance;

        return isSameShape && isComplete && archive.Duration > TimeSpan.Zero
            ? archive
            : throw new MediaException(ImportError.VerificationFailed);
    }

    /// <summary>
    /// Bazı videolar yalnız dosyanın toplam süresini yazar; ses görüntüden kısaysa sağlam kopya eksik sanılırdı. Onlarda sesin
    /// gerçek uzunluğu baştan sona çözülerek ölçülür.
    /// </summary>
    private async Task<TimeSpan> ExpectedDurationAsync(string source, ProbedAudio probed, CancellationToken cancellationToken)
    {
        if (probed.IsDurationExact || !ImportScanner.IsVideo(source))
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

    private async Task<string> HashSamplesAsync(string path, bool strict, CancellationToken cancellationToken)
    {
        string[] strictness = strict ? ["-xerror", "-err_detect", "crccheck+explode"] : [];
        var (output, _) = await ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-nostats", .. strictness,
                .. FfmpegRunner.Input(path, FfmpegRunner.SourceFormats),
                "-map", "0:a:0", "-c:a", "pcm_s32le", "-f", "md5", "pipe:1"],
            onProgress: null,
            cancellationToken).ConfigureAwait(false);
        return output.Trim();
    }
}

/// <summary>EBU R128 ölçümüyle ReplayGain 2.0 (hedef -18 LUFS). Ses dosyasını değiştirmez.</summary>
public sealed class LoudnessAnalyzer(FfmpegRunner ffmpeg) : ILoudnessAnalyzer
{
    private const double TargetLufs = -18;
    private const double SilenceLufs = -69;

    public async Task<Loudness?> AnalyzeAsync(IReadOnlyList<string> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return null;
        }

        // Albüm: parçalar tek bir ses gibi art arda ölçülür; ortalamaların ortalaması alınmaz.
        var normalized = string.Concat(files.Select((_, index) =>
            $"[{index}:a:0]aresample=48000,aformat=sample_fmts=dbl:channel_layouts=stereo[a{index}];"));
        var joined = string.Concat(files.Select((_, index) => $"[a{index}]"));
        var filter = files.Count == 1
            ? "[0:a:0]ebur128=peak=sample:framelog=quiet[out]"
            : $"{normalized}{joined}concat=n={files.Count}:v=0:a=1,ebur128=peak=sample:framelog=quiet[out]";

        try
        {
            var (_, report) = await ffmpeg.RunAsync(
                "ffmpeg",
                ["-nostdin", "-hide_banner", "-nostats", "-progress", "pipe:1",
                    .. files.SelectMany(file => FfmpegRunner.Input(file, "flac")),
                    "-filter_complex", filter, "-map", "[out]", "-f", "null", "-"],
                onProgress: _ => { },
                cancellationToken).ConfigureAwait(false);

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
