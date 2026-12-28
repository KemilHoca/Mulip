using System.Globalization;
using System.Text.Json;
using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Infrastructure.Media;

/// <param name="Profile">Kodlamanın alt türü; AAC'de "LC", "HE-AAC" gibi.</param>
/// <param name="Padding">Kodlayıcının başa eklediği, çalınmayan örnek sayısı; bildirilmiyorsa 0.</param>
/// <param name="IsDurationEstimated">Dosyada süre yazmıyor ve bit hızından tahmin edildi; dakikalarca yanlış olabilir.</param>
/// <param name="IsDurationExact">Süre ses akışından mı geldi? Değilse (WMV'de her zaman) bütün dosyanın süresidir; videoda görüntü sesten uzun olabilir.</param>
internal sealed record ProbedAudio(
    AudioInfo Info, string? Profile, int Padding, TimeSpan Duration, bool IsDurationEstimated, bool IsDurationExact, bool IsLossless, IReadOnlyDictionary<string, string> Tags);

/// <summary>Dosyanın uzantısına değil içeriğine bakarak ilk ses akışını tanır.</summary>
internal sealed class AudioProbe(FfmpegRunner ffmpeg)
{
    private static readonly HashSet<string> LosslessCodecs = ["flac", "alac", "wmalossless", "ape", "wavpack", "tak", "tta"];

    /// <exception cref="MediaException">Dosya okunamadı veya ses içermiyor.</exception>
    public Task<ProbedAudio> ProbeAsync(string path, CancellationToken cancellationToken) => ProbeAsync(MediaInput.File(path), cancellationToken);

    /// <exception cref="MediaException">Dosya okunamadı veya ses içermiyor.</exception>
    public async Task<ProbedAudio> ProbeAsync(MediaInput input, CancellationToken cancellationToken)
    {
        string json;
        string warnings;
        try
        {
            (json, warnings) = await ffmpeg.RunAsync(
                "ffprobe",
                ["-v", "warning", "-select_streams", "a:0", "-show_streams", "-show_format", "-of", "json",
                    .. FfmpegRunner.Input(input, FfmpegRunner.SourceFormats)],
                input,
                onProgress: null,
                cancellationToken).ConfigureAwait(false);
        }
        catch (MediaException exception)
        {
            throw new MediaException(ImportError.SourceUnreadable, exception.Message, exception);
        }

        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
        {
            throw new MediaException(ImportError.UnsupportedContent);
        }

        var stream = streams[0];
        var format = document.RootElement.GetProperty("format");
        var codec = Text(stream, "codec_name") ?? "";
        var sampleRate = (int)(Number(stream, "sample_rate") ?? 0);
        var channels = (int)(Number(stream, "channels") ?? 0);
        if (codec.Length == 0 || sampleRate <= 0 || channels is < 1 or > 8)
        {
            throw new MediaException(ImportError.UnsupportedContent);
        }

        var isLossless = codec.StartsWith("pcm_", StringComparison.Ordinal) || LosslessCodecs.Contains(codec);
        var bitDepth = isLossless
            ? (int?)(Positive(Number(stream, "bits_per_raw_sample")) ?? Positive(Number(stream, "bits_per_sample")))
            : null;

        // Videonun toplam bit hızı görüntüyü de içerir; sesinki diye gösterilmez.
        var bitRate = Positive(Number(stream, "bit_rate")) ?? (input.Path is { } path && ImportScanner.IsVideo(path) ? null : Positive(Number(format, "bit_rate")));
        var streamSeconds = Positive(Number(stream, "duration"));
        var seconds = streamSeconds ?? Positive(Number(format, "duration")) ?? 0;

        return new ProbedAudio(
            new AudioInfo
            {
                Codec = codec,
                SampleRate = sampleRate,
                Channels = channels,
                BitDepth = bitDepth,
                BitRateKbps = bitRate is { } rate ? (int)Math.Round(rate / 1000) : null,
                SizeBytes = input.Length,
            },
            Text(stream, "profile"),
            (int)(Positive(Number(stream, "initial_padding")) ?? 0),
            TimeSpan.FromSeconds(Math.Min(seconds, TimeSpan.FromDays(30).TotalSeconds)),
            warnings.Contains("Estimating duration from bitrate", StringComparison.Ordinal),
            streamSeconds is not null && Text(format, "format_name") != "asf",
            isLossless,
            ReadTags(format, stream));
    }

    /// <summary>OGG etiketleri akışta, diğerleri dosya düzeyinde bulunur.</summary>
    private static Dictionary<string, string> ReadTags(params JsonElement[] elements)
    {
        var tags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in elements)
        {
            if (element.TryGetProperty("tags", out var found))
            {
                foreach (var tag in found.EnumerateObject())
                {
                    tags.TryAdd(tag.Name, tag.Value.ToString());
                }
            }
        }

        return tags;
    }

    private static double? Positive(double? value) => value > 0 ? value : null;

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : null;

    private static double? Number(JsonElement element, string name) =>
        double.TryParse(Text(element, name), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}
