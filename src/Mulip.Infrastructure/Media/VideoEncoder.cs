using Mulip.Application.Import;

namespace Mulip.Infrastructure.Media;

/// <summary>H.264 kodlayıcısı ve ona özel FFmpeg seçenekleri.</summary>
/// <param name="Device">Girdiden önce verilen aygıt seçenekleri.</param>
/// <param name="Upload">Süzgeçlerin sonuna eklenir; kareyi ekran kartının belleğine taşır.</param>
/// <param name="Options">Kodlayıcının kendi seçenekleri; adından sonra verilir.</param>
internal sealed record VideoEncoder(string Name, IReadOnlyList<string> Device, string Upload, params IReadOnlyList<string> Options)
{
    private const string RenderDevices = "/dev/dri";

    /// <summary>
    /// Windows ve macOS'ta işletim sisteminin kendi kodlayıcısı. Linux'ta böyle ortak bir kodlayıcı yoktur; ekran kartınınki
    /// kısa bir denemeyle aranır. GPL lisanslı libx264 ve patent lisansı kapsamayan OpenH264 kullanılmaz.
    /// </summary>
    /// <returns>Uygun kodlayıcı yoksa <c>null</c>.</returns>
    public static async Task<VideoEncoder?> FindAsync(FfmpegRunner ffmpeg)
    {
        if (OperatingSystem.IsWindows())
        {
            return new VideoEncoder("h264_mf", [], "");
        }

        if (OperatingSystem.IsMacOS())
        {
            // Video donanımı olmayan Mac'te (eski Mac, sanal makine) macOS'un işlemciyle çalışan kodlayıcısı kullanılır; varsa donanım önceliklidir.
            return new VideoEncoder("h264_videotoolbox", [], "", "-allow_sw", "1");
        }

        foreach (var candidate in Candidates())
        {
            if (await WorksAsync(ffmpeg, candidate).ConfigureAwait(false))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>NVIDIA kartlar, ardından AMD ve Intel'in ortak arayüzü (VA-API).</summary>
    private static IEnumerable<VideoEncoder> Candidates()
    {
        if (File.Exists("/dev/nvidiactl"))
        {
            yield return new VideoEncoder("h264_nvenc", [], "");
        }

        foreach (var device in (Directory.Exists(RenderDevices) ? Directory.GetFiles(RenderDevices, "renderD*") : []).Order(StringComparer.Ordinal))
        {
            yield return new VideoEncoder("h264_vaapi", ["-vaapi_device", device], ",hwupload");
        }
    }

    /// <summary>Kodlayıcının listede olması sürücünün çalıştığını göstermez; birkaç kare gerçekten kodlanır.</summary>
    private static async Task<bool> WorksAsync(FfmpegRunner ffmpeg, VideoEncoder encoder)
    {
        try
        {
            await ffmpeg.RunAsync(
                "ffmpeg",
                [
                    "-nostdin", "-hide_banner", "-v", "error", .. encoder.Device,
                    "-f", "lavfi", "-i", "color=c=gray:s=640x360:r=30:d=0.2",
                    "-vf", $"format=nv12{encoder.Upload}", "-c:v", encoder.Name, .. encoder.Options, "-b:v", "1000000", "-f", "null", "-",
                ],
                onProgress: null, CancellationToken.None).ConfigureAwait(false);
            return true;
        }
        catch (MediaException)
        {
            return false;
        }
    }
}
