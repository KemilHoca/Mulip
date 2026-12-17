using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Application.Videos;

/// <summary>Kaynak videodan alınacak bölüm.</summary>
public sealed record VideoClip(TimeSpan Start, TimeSpan Length);

/// <summary>Kaynağa yazmaz; hata olursa hedef dosya kullanılmamalıdır.</summary>
public interface IVideoConverter
{
    /// <summary>Bu bilgisayarda H.264 kodlayıcısı var mı? Yalnız Linux'ta bulunmayabilir.</summary>
    Task<bool> CanEncodeAsync();

    /// <exception cref="MediaException">Dosya okunamadı veya içinde video yok.</exception>
    Task<VideoInfo> ProbeAsync(string source, CancellationToken cancellationToken = default);

    /// <summary>Dönüşen dosyanın yaklaşık boyutu.</summary>
    /// <exception cref="MediaException">Dosya okunamadı veya içinde video yok.</exception>
    Task<long> EstimateBytesAsync(string source, CancellationToken cancellationToken = default);

    /// <summary>Videoyu MP4 (H.264 + AAC) yapar; çözünürlüğü gereksiz yere düşürmez, uygun görüntüyü yeniden sıkıştırmaz.</summary>
    /// <exception cref="MediaException">Dönüştürülemedi veya bu sistemde H.264 kodlayıcısı yok.</exception>
    Task<VideoInfo> ConvertAsync(string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default);

    /// <summary>Mulip'in MP4'ünden liste için küçük bir kare alır.</summary>
    /// <param name="workFile">Geçici dosya yolu; çağıran siler.</param>
    /// <returns>JPG; alınamadıysa <c>null</c>.</returns>
    Task<byte[]?> ReadPosterAsync(string video, VideoInfo info, string workFile, CancellationToken cancellationToken = default);

    /// <summary>Seçilen bölümü sessiz Canvas yapar.</summary>
    /// <exception cref="MediaException">Dönüştürülemedi.</exception>
    Task<VideoInfo> ConvertCanvasAsync(
        string source, string target, VideoClip clip, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}
