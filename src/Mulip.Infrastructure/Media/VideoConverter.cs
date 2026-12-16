using System.Globalization;
using System.Text.Json;
using Mulip.Application.Import;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Videoyu işletim sisteminin H.264 kodlayıcısıyla MP4 yapar. GPL lisanslı libx264 kullanılmaz. Sistem
/// kodlayıcısı yoksa başka birine sessizce geçilmez, hata bildirilir.
/// </summary>
public sealed class VideoConverter(FfmpegRunner ffmpeg) : IVideoConverter
{
    /// <summary>1080p30 için yaklaşık 12 Mbit/sn.</summary>
    private const double BitsPerPixel = 0.2;

    public async Task ConvertAsync(
        string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var encoder = OperatingSystem.IsWindows() ? "h264_mf"
            : OperatingSystem.IsMacOS() ? "h264_videotoolbox"
            : throw new MediaException(ImportError.ConversionFailed, "Bu sistemde H.264 kodlayıcısı seçilmedi.");

        var video = await ProbeAsync(source, cancellationToken).ConfigureAwait(false);
        var bitRate = (long)Math.Clamp(video.Width * video.Height * video.FrameRate * BitsPerPixel, 1_000_000, 80_000_000);

        await ffmpeg.RunAsync(
            "ffmpeg",
            ["-nostdin", "-hide_banner", "-v", "error", "-y", "-progress", "pipe:1", "-nostats",
                .. FfmpegRunner.Input(source, FfmpegRunner.VideoFormats),
                "-map", "0:v:0", "-map", "0:a:0?", "-map_metadata", "-1", "-map_chapters", "-1",
                "-c:v", encoder, "-b:v", bitRate.ToString(CultureInfo.InvariantCulture),
                // H.264 4:2:0 çift sayılı kenar ister; tek sayıda en çok bir piksel eklenir, görüntü küçültülmez.
                "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2,format=nv12",
                "-c:a", "aac", "-b:a", "256k", "-movflags", "+faststart", "-f", "mp4", $"file:{target}"],
            position => progress?.Report(video.Duration > TimeSpan.Zero ? Math.Clamp(position / video.Duration, 0, 1) : 0),
            cancellationToken).ConfigureAwait(false);

        var result = await ProbeAsync(target, cancellationToken).ConfigureAwait(false);
        if (result.Codec != "h264" || result.Width < video.Width || result.Height < video.Height
            || (video.Duration - result.Duration).TotalSeconds > 1)
        {
            throw new MediaException(ImportError.VerificationFailed);
        }

        progress?.Report(1);
    }

    private async Task<(string Codec, int Width, int Height, double FrameRate, TimeSpan Duration)> ProbeAsync(
        string path, CancellationToken cancellationToken)
    {
        var (json, _) = await ffmpeg.RunAsync(
            "ffprobe",
            ["-v", "error", "-select_streams", "v:0", "-show_entries",
                "stream=codec_name,width,height,avg_frame_rate:format=duration", "-of", "json",
                .. FfmpegRunner.Input(path, FfmpegRunner.VideoFormats)],
            onProgress: null,
            cancellationToken).ConfigureAwait(false);

        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("streams", out var streams) || streams.GetArrayLength() == 0)
        {
            throw new MediaException(ImportError.UnsupportedContent);
        }

        var stream = streams[0];
        var rate = stream.GetProperty("avg_frame_rate").GetString()!.Split('/');
        var frameRate = rate.Length == 2
            && double.TryParse(rate[0], CultureInfo.InvariantCulture, out var frames)
            && double.TryParse(rate[1], CultureInfo.InvariantCulture, out var seconds)
            && seconds > 0 && frames > 0
                ? Math.Min(frames / seconds, 120)
                : 30;
        var duration = document.RootElement.GetProperty("format").TryGetProperty("duration", out var text)
            && double.TryParse(text.GetString(), CultureInfo.InvariantCulture, out var total)
                ? total
                : 0;
        return (stream.GetProperty("codec_name").GetString()!, stream.GetProperty("width").GetInt32(),
            stream.GetProperty("height").GetInt32(), frameRate, TimeSpan.FromSeconds(duration));
    }
}
