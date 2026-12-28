using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Application.Videos;

public enum VideoPlayerState
{
    /// <summary>İlk kare bekleniyor (açılış veya konuma atlama).</summary>
    Loading,
    Playing,
    Paused,
    Ended,
    Failed,
}

/// <param name="Source">MP4. Şifreli hesapta parçalı MP4'tür ve yolu yoktur.</param>
/// <param name="IsLoop">Canvas: sessiz ve sonsuz döngü.</param>
public sealed record VideoRequest(MediaInput Source, VideoInfo Info, bool IsLoop = false);

/// <summary>
/// Açık bir video. Görüntü, ekranın istediği anda <see cref="TryCopyFrame"/> ile alınır; pencere değişse de aynı
/// nesne sürdüğü için video baştan başlamaz.
/// </summary>
public interface IVideoPlayer : IDisposable
{
    /// <summary>Verilen karelerin boyutu; saklanan dosyadan küçük olabilir.</summary>
    int FrameWidth { get; }

    int FrameHeight { get; }

    VideoPlayerState State { get; }

    TimeSpan Position { get; }

    void Play();

    void Pause();

    void Seek(TimeSpan position);

    /// <param name="volume">0–100.</param>
    void SetVolume(int volume, bool isMuted);

    /// <summary>Ses aygıtını denetler; saniyede birkaç kez çağrılır.</summary>
    /// <returns>Kullanılan ses aygıtı kaybolduysa <c>false</c>; video duraklatılmıştır.</returns>
    bool Update();

    /// <summary>Zamanı gelmiş son kareyi (BGRA, satır arası boşluksuz) kopyalar.</summary>
    /// <param name="shown">Ekrandaki karenin sırası; yeni kare verilince değişir. İlk çağrıda 0.</param>
    /// <returns>Yeni kare yoksa <c>false</c>.</returns>
    bool TryCopyFrame(Span<byte> target, int stride, ref long shown);
}

public interface IVideoPlayerFactory
{
    /// <summary>Videoyu duraklatılmış olarak açar; karelerin boyutu verilen sınırı aşmaz.</summary>
    IVideoPlayer Open(VideoRequest request, int maxWidth, int maxHeight);
}
