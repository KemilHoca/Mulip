using System.Globalization;
using Mulip.Application.Import;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Videos;

/// <summary>
/// Videonun belirli bir andan okunması için FFmpeg seçenekleri. Düz dosyayı FFmpeg açar ve kendisi atlar. Şifreli dosyayı Mulip
/// çözer: en yakın parçadan başlatır, istenen andan öncesini süzgeç atar.
/// </summary>
/// <param name="Arguments"><c>-i</c> dahil girdi seçenekleri.</param>
/// <param name="Feed">Standart girdiye yazılacak akış; düz dosyada <c>null</c>.</param>
/// <param name="VideoFilter">Görüntü süzgeçlerinin başına eklenir (boş veya virgülle biter).</param>
/// <param name="AudioFilter">Ses süzgeçlerinin başına eklenir (boş veya virgülle biter).</param>
internal sealed record VideoInput(IEnumerable<string> Arguments, Stream? Feed, string VideoFilter, string AudioFilter)
{
    /// <exception cref="MediaException">Şifreli dosya beklenen biçimde değil.</exception>
    /// <exception cref="IOException">Dosya okunamadı.</exception>
    public static VideoInput Open(MediaInput source, TimeSpan start, string formats, bool isLoop = false)
    {
        var time = start.TotalSeconds.ToString("0.######", CultureInfo.InvariantCulture);
        if (source.Path is { } path)
        {
            return new(
                [
                    .. isLoop ? ["-stream_loop", "-1"] : Array.Empty<string>(),
                    .. start > TimeSpan.Zero ? ["-ss", time] : Array.Empty<string>(),
                    .. FfmpegRunner.Input(path, formats),
                ],
                null, "", "");
        }

        var stream = source.Open();
        try
        {
            string[] input = ["-protocol_whitelist", "pipe", "-format_whitelist", "mov,mp4,m4a", "-f", "mp4", "-i", "pipe:0"];
            if (isLoop)
            {
                return new(input, new LoopingVideoStream(stream), "", "");
            }

            if (start <= TimeSpan.Zero)
            {
                return new(input, stream, "", "");
            }

            // Zamanlar korunur; aksi hâlde FFmpeg ortadan başlayan akışı sıfırdan sayardı.
            var video = FragmentedVideo.Read(stream);
            var offset = video.OffsetFor(start);
            return new(
                ["-copyts", .. input],
                new SplicedStream(stream, [(0, video.HeaderSize), (offset, video.End - offset)], ownsSource: true),
                $"trim=start={time},setpts=PTS-{time}/TB,",
                $"atrim=start={time},asetpts=PTS-{time}/TB,");
        }
        catch (Exception exception)
        {
            stream.Dispose();
            throw exception is InvalidDataException or ArgumentException or EndOfStreamException
                ? new MediaException(ImportError.SourceUnreadable, "Video beklenen biçimde değil.", exception)
                : exception;
        }
    }
}
