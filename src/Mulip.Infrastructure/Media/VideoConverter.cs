using System.Globalization;
using System.Text.Json;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Videos;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// Videoyu işletim sisteminin H.264 kodlayıcısıyla MP4 yapar. GPL lisanslı libx264 kullanılmaz. Sistem
/// kodlayıcısı yoksa başka birine sessizce geçilmez, hata bildirilir.
/// </summary>
public sealed class VideoConverter(FfmpegRunner ffmpeg) : IVideoConverter
{
    /// <summary>Üst sınır; 1080p30 için yaklaşık 12 Mbit/sn.</summary>
    private const double BitsPerPixel = 0.2;

    /// <summary>Alt sınır; 1080p30 için yaklaşık 3 Mbit/sn.</summary>
    private const double MinBitsPerPixel = 0.05;

    /// <summary>İşletim sistemi kodlayıcılarının H.264 sınırı; yalnız daha büyük kaynak küçültülür.</summary>
    private const int MaxWidth = 4096;
    private const int MaxHeight = 2304;

    /// <summary>Canvas en çok bu boyuttadır; ekranı dolduran bir görselde piksel görünmez.</summary>
    private const int MaxCanvasSide = 1920;

    /// <summary>Bir kez aranır; ekran kartı uygulama açıkken değişmez.</summary>
    private readonly Lazy<Task<VideoEncoder?>> _encoder = new(() => VideoEncoder.FindAsync(ffmpeg));

    public async Task<bool> CanEncodeAsync() => await _encoder.Value.ConfigureAwait(false) is not null;

    public async Task<VideoInfo> ProbeAsync(string source, CancellationToken cancellationToken = default) =>
        (await ReadAsync(source, cancellationToken).ConfigureAwait(false)).ToInfo(new FileInfo(source).Length);

    public async Task<long> EstimateBytesAsync(string source, CancellationToken cancellationToken = default)
    {
        var video = await ReadAsync(source, cancellationToken).ConfigureAwait(false);
        var (width, height) = video.FitInto(MaxWidth, MaxHeight);
        return video.CanBeCopied
            ? new FileInfo(source).Length
            : (long)((BitRateOf(video, width, height) + 256_000) * video.Duration.TotalSeconds / 8);
    }

    public async Task<VideoInfo> ConvertAsync(
        string source, IMediaWork target, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var video = await ReadAsync(source, cancellationToken).ConfigureAwait(false);
        if (video.CanBeCopied)
        {
            return await CopyAsync(source, target, video, progress, cancellationToken).ConfigureAwait(false);
        }

        var (width, height) = video.FitInto(MaxWidth, MaxHeight);
        return await EncodeAsync(source, target, video, width, height, clip: null, progress, cancellationToken).ConfigureAwait(false);
    }

    public async Task<byte[]?> ReadPosterAsync(MediaInput video, VideoInfo info, CancellationToken cancellationToken = default)
    {
        var (width, height) = info.FitInto(640, 640);
        try
        {
            // İlk kare çoğu videoda siyahtır.
            var input = await Task.Run(() => VideoInput.Open(video, info.Duration * 0.1, "mov,mp4,m4a"), cancellationToken).ConfigureAwait(false);
            using var feed = input.Feed;
            using var image = new MemoryStream();
            await ffmpeg.RunAsync(
                "ffmpeg",
                [
                    "-nostdin", "-hide_banner", "-v", "error", .. input.Arguments,
                    "-map", "0:v:0", "-frames:v", "1", "-vf", $"{input.VideoFilter}scale={width}:{height},format=yuvj420p", "-q:v", "3",
                    "-c:v", "mjpeg", "-f", "mjpeg", "pipe:1",
                ],
                feed is null ? null : target => PipeFeeder.Copy(feed, target, () => cancellationToken.IsCancellationRequested),
                output => output.CopyTo(image),
                onProgress: null, cancellationToken).ConfigureAwait(false);
            return image.Length > 0 ? image.ToArray() : null;
        }
        catch (Exception exception) when (exception is MediaException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public async Task<VideoInfo> ConvertCanvasAsync(
        string source, IMediaWork target, VideoClip clip, IProgress<double>? progress = null, CancellationToken cancellationToken = default)
    {
        var video = await ReadAsync(source, cancellationToken).ConfigureAwait(false);
        var (width, height) = video.FitInto(MaxCanvasSide, MaxCanvasSide);
        return await EncodeAsync(source, target, video, width, height, clip, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Kaynağın taşımadığı ayrıntı için yer harcanmaz; yeni kuşak biçimler H.264'te daha çok yer ister.</summary>
    private static double BitRateOf(SourceVideo video, int width, int height)
    {
        var pixels = width * height * video.FrameRate;
        var wanted = video.BitRate > 0
            ? video.BitRate * (video.Codec is "hevc" or "vp9" or "av1" ? 2 : 1.4)
            : double.MaxValue;
        return Math.Clamp(Math.Clamp(wanted, pixels * MinBitsPerPixel, pixels * BitsPerPixel), 1_000_000, 80_000_000);
    }

    /// <summary>Zaten uygun olan MP4'ün görüntüsü yeniden sıkıştırılmaz: kalite kaybı olmaz ve saniyeler sürer.</summary>
    private async Task<VideoInfo> CopyAsync(
        string source, IMediaWork target, SourceVideo video, IProgress<double>? progress, CancellationToken cancellationToken)
    {
        // H.264 renk numaraları: 1 bt709, 6 bt601.
        var colors = video.Height >= 720 ? 1 : 6;
        await WriteAsync(
            [
                .. FfmpegRunner.Input(source, FfmpegRunner.VideoFormats),
                "-map", "0:v:0", "-map", "0:a:0?", "-map_metadata", "-1", "-map_chapters", "-1", "-c", "copy",
                .. video.HasUnknownColors
                    ? ["-bsf:v", $"h264_metadata=colour_primaries={colors}:transfer_characteristics={colors}:matrix_coefficients={colors}"]
                    : Array.Empty<string>(),
                "-avoid_negative_ts", "make_zero",
            ],
            target,
            position => progress?.Report(video.Duration > TimeSpan.Zero ? Math.Clamp(position / video.Duration, 0, 1) : 0),
            cancellationToken).ConfigureAwait(false);
        return await VerifyAsync(target.Content, video, video.Width, video.Height, video.Duration, video.HasAudio, progress, cancellationToken).ConfigureAwait(false);
    }

    private async Task<VideoInfo> EncodeAsync(
        string source, IMediaWork target, SourceVideo video, int width, int height, VideoClip? clip,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var encoder = await _encoder.Value.ConfigureAwait(false)
            ?? throw new MediaException(ImportError.ConversionFailed, "Bu bilgisayarda H.264 kodlayıcısı bulunamadı.");

        var length = clip?.Length ?? video.Duration;
        await WriteAsync(
            [
                .. encoder.Device,
                .. clip is null ? Array.Empty<string>() : ["-ss", Number(clip.Start.TotalSeconds), "-t", Number(clip.Length.TotalSeconds)],
                .. FfmpegRunner.Input(source, FfmpegRunner.VideoFormats),
                "-map", "0:v:0", .. clip is null ? ["-map", "0:a:0?"] : Array.Empty<string>(),
                "-map_metadata", "-1", "-map_chapters", "-1",
                "-vf", FiltersOf(video, width, height) + encoder.Upload,
                "-c:v", encoder.Name, .. encoder.Options, "-b:v", Number(BitRateOf(video, width, height)),
                "-c:a", "aac", "-b:a", "256k", "-ac", "2",
            ],
            target,
            position => progress?.Report(length > TimeSpan.Zero ? Math.Clamp(position / length, 0, 1) : 0),
            cancellationToken).ConfigureAwait(false);

        return await VerifyAsync(target.Content, video, width, height, length, clip is null && video.HasAudio, progress, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Düz dosyaya FFmpeg kendisi yazar. Şifreli hedefte baytları Mulip alıp şifreler; boruda başa dönülemediği için MP4, her biri anahtar
    /// kareyle başlayan parçalardan oluşur (bkz. <see cref="FragmentedVideo"/>).
    /// </summary>
    private Task WriteAsync(string[] arguments, IMediaWork target, Action<TimeSpan> onProgress, CancellationToken cancellationToken)
    {
        string[] output = target.Content.Path is { } path
            ? ["-movflags", "+faststart", "-f", "mp4", $"file:{path}"]
            : ["-movflags", "frag_keyframe+delay_moov+default_base_moof", "-f", "mp4", "pipe:1"];
        return ffmpeg.RunAsync(
            "ffmpeg",
            [
                "-nostdin", "-hide_banner", "-v", "error", "-y", "-progress", target.Content.Path is null ? "pipe:2" : "pipe:1", "-nostats",
                .. arguments, .. output,
            ],
            feed: null, target.Content.Path is null ? target.Write : null, onProgress, cancellationToken);
    }

    private async Task<VideoInfo> VerifyAsync(
        MediaInput target, SourceVideo source, int width, int height, TimeSpan length, bool hasAudio,
        IProgress<double>? progress, CancellationToken cancellationToken)
    {
        var result = await ReadAsync(target, cancellationToken).ConfigureAwait(false);
        if (target.Path is null)
        {
            // Parçalı MP4 başında süreyi ve kare hızını yazmaz.
            result = result with { Duration = await Task.Run(() => MeasureLength(target), cancellationToken).ConfigureAwait(false), FrameRate = source.FrameRate };
        }

        if (result.Codec != "h264" || (result.Width, result.Height) != (width, height)
            || (length - result.Duration).TotalSeconds > 1 || result.HasAudio != hasAudio)
        {
            throw new MediaException(ImportError.VerificationFailed);
        }

        progress?.Report(1);
        return result.ToInfo(target.Length);
    }

    private static TimeSpan MeasureLength(MediaInput content)
    {
        try
        {
            using var stream = content.Open();
            var video = FragmentedVideo.Read(stream);
            return TimeSpan.FromSeconds((double)video.ReadLength(stream) / video.TimeScale);
        }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentException or EndOfStreamException)
        {
            throw new MediaException(ImportError.VerificationFailed, "Yazılan video beklenen biçimde değil.", exception);
        }
    }

    /// <summary>
    /// Telefon videosunun dönüklüğünü FFmpeg kendisi uygular. Burada satır aralığı, piksel oranı, HDR ve renk
    /// düzeni tek biçime getirilir; böylece oynatıcı dosyaya göre karar vermez.
    /// </summary>
    private static string FiltersOf(SourceVideo video, int width, int height)
    {
        var filters = new List<string>();
        if (video.IsInterlaced)
        {
            filters.Add("yadif=deint=interlaced");
        }

        if (video.IsHdr)
        {
            filters.Add("zscale=t=linear:npl=100,format=gbrpf32le,zscale=p=bt709,tonemap=hable:desat=0,zscale=t=bt709:m=bt709:r=tv,format=yuv420p");
        }

        // Renk bilgisi yazmayan dosyalarda yaygın kural: HD bt709, daha küçüğü bt601.
        var matrix = video.IsHdr || (video.HasUnknownColors && video.Height >= 720) ? "bt709" : "auto";
        filters.Add($"scale={width}:{height}:in_color_matrix={matrix}:out_color_matrix=bt709:out_range=tv");

        // Etiket karelerde olmalıdır; kodlayıcıya verilen ayrı seçenekleri h264_mf dosyaya yazmıyor.
        filters.Add($"setsar=1,fps={Number(video.FrameRate)},format=nv12,"
            + "setparams=range=tv:colorspace=bt709:color_primaries=bt709:color_trc=bt709");
        return string.Join(',', filters);
    }

    private static string Number(double value) => value.ToString("0.######", CultureInfo.InvariantCulture);

    private Task<SourceVideo> ReadAsync(string path, CancellationToken cancellationToken) => ReadAsync(MediaInput.File(path), cancellationToken);

    private async Task<SourceVideo> ReadAsync(MediaInput input, CancellationToken cancellationToken)
    {
        var (json, _) = await ffmpeg.RunAsync(
            "ffprobe",
            ["-v", "error", "-show_entries",
                "stream=codec_type,codec_name,width,height,pix_fmt,bit_rate,avg_frame_rate,r_frame_rate,duration,sample_aspect_ratio,field_order,color_transfer,color_space"
                + ":stream_disposition=attached_pic:stream_side_data=rotation:format=duration,bit_rate", "-of", "json",
                .. FfmpegRunner.Input(input, FfmpegRunner.VideoFormats)],
            input,
            onProgress: null,
            cancellationToken).ConfigureAwait(false);

        using var document = JsonDocument.Parse(json);
        var streams = document.RootElement.TryGetProperty("streams", out var list) ? list.EnumerateArray().ToList() : [];
        var stream = streams.FirstOrDefault(item => Text(item, "codec_type") == "video"
            && !(item.TryGetProperty("disposition", out var flags) && flags.TryGetProperty("attached_pic", out var cover) && cover.GetInt32() == 1));
        if (stream.ValueKind != JsonValueKind.Object || !stream.TryGetProperty("width", out var width) || width.GetInt32() <= 0)
        {
            throw new MediaException(ImportError.UnsupportedContent);
        }

        var rate = Ratio(Text(stream, "avg_frame_rate"), '/') ?? Ratio(Text(stream, "r_frame_rate"), '/') ?? 30;
        var rotation = stream.TryGetProperty("side_data_list", out var sideData)
            ? sideData.EnumerateArray().Select(item => item.TryGetProperty("rotation", out var value) ? value.GetDouble() : 0).FirstOrDefault(value => value != 0)
            : 0;
        var seconds = Seconds(document.RootElement.TryGetProperty("format", out var format) ? format : default) ?? Seconds(stream) ?? 0;

        // Piksel oranı kare olmayan videoda kısa kenar büyütülür; ayrıntı kaybolmaz.
        var aspect = Ratio(Text(stream, "sample_aspect_ratio"), ':') ?? 1;
        var (storedWidth, storedHeight) = (width.GetInt32() * Math.Max(1, aspect), stream.GetProperty("height").GetInt32() / Math.Min(1, aspect));
        var isSideways = Math.Abs(Math.Abs(rotation) % 180 - 90) < 1;
        var transfer = Text(stream, "color_transfer");
        return new SourceVideo(
            Text(stream, "codec_name"),
            (int)Math.Round(isSideways ? storedHeight : storedWidth),
            (int)Math.Round(isSideways ? storedWidth : storedHeight),
            Math.Clamp(rate, 1, 120),
            TimeSpan.FromSeconds(seconds),
            streams.Any(item => Text(item, "codec_type") == "audio"),
            Text(stream, "field_order") is "tt" or "bb" or "tb" or "bt",
            transfer is "smpte2084" or "arib-std-b67",
            Text(stream, "color_space") is "" or "unknown",
            BitRate(stream) ?? BitRate(document.RootElement.TryGetProperty("format", out var container) ? container : default) ?? 0,
            isSideways || rotation != 0 || aspect != 1 || Text(stream, "pix_fmt") != "yuv420p",
            streams.Where(item => Text(item, "codec_type") == "audio").Select(item => Text(item, "codec_name")).FirstOrDefault("aac") == "aac");
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetString() ?? "" : "";

    private static double? Seconds(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && double.TryParse(Text(element, "duration"), CultureInfo.InvariantCulture, out var seconds) && seconds > 0
            ? seconds
            : null;

    private static double? BitRate(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
        && double.TryParse(Text(element, "bit_rate"), CultureInfo.InvariantCulture, out var rate) && rate > 0
            ? rate
            : null;

    private static double? Ratio(string text, char separator)
    {
        var parts = text.Split(separator);
        return parts.Length == 2
            && double.TryParse(parts[0], CultureInfo.InvariantCulture, out var first)
            && double.TryParse(parts[1], CultureInfo.InvariantCulture, out var second)
            && first > 0 && second > 0
                ? first / second
                : null;
    }

    /// <summary>Dönüklük ve piksel oranı uygulanmış ölçüler.</summary>
    private sealed record SourceVideo(
        string Codec, int Width, int Height, double FrameRate, TimeSpan Duration, bool HasAudio, bool IsInterlaced, bool IsHdr, bool HasUnknownColors,
        double BitRate, bool NeedsChange, bool HasAacAudio)
    {
        public bool CanBeCopied => Codec == "h264" && HasAacAudio && !NeedsChange && !IsInterlaced && !IsHdr
            && Width % 2 == 0 && Height % 2 == 0 && Math.Max(Width, Height) <= MaxWidth && Duration > TimeSpan.Zero;

        public VideoInfo ToInfo(long sizeBytes) => new(Width, Height, FrameRate, HasAudio, Duration, sizeBytes);

        /// <summary>H.264 çift sayılı kenar ister. Sınırı aşmayan video küçültülmez; tek sayılı kenar bir piksel büyür.</summary>
        public (int Width, int Height) FitInto(int maxWidth, int maxHeight)
        {
            var isPortrait = Height > Width;
            var (widest, tallest) = isPortrait ? (maxHeight, maxWidth) : (maxWidth, maxHeight);
            var scale = Math.Min(1, Math.Min((double)widest / Width, (double)tallest / Height));
            return scale == 1
                ? (Width + (Width % 2), Height + (Height % 2))
                : (Math.Max(2, (int)(Width * scale / 2) * 2), Math.Max(2, (int)(Height * scale / 2) * 2));
        }
    }
}
