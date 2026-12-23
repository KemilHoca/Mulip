using Mulip.Core.Playback;

namespace Mulip.Application.Playback;

/// <summary>Motorun çalacağı parça. Dosyanın nerede ve şifreli olup olmadığını motor bilmez.</summary>
/// <param name="Token">Aynı şarkı kuyrukta iki kez bulunabilir; parça bununla ayırt edilir.</param>
/// <param name="Open">Okunabilir ve ileri sarılabilir müzik akışı (FLAC, MP3 veya AAC).</param>
/// <param name="Gain">Ses dengeleme çarpanı; 1 değişiklik yok.</param>
public sealed record EngineTrack(Guid Token, Func<Stream> Open, double Gain);

public enum EngineEventKind
{
    /// <summary>Hazırlanan parça duyulmaya başladı (geçiş anı).</summary>
    TrackStarted,

    /// <summary>Parça bitti ve sırada hazırlanmış parça yok.</summary>
    Ended,

    /// <summary>Parça açılamadı veya çözülemedi.</summary>
    Failed,

    /// <summary>Kullanılan ses aygıtı çıkarıldı veya yanıt vermiyor.</summary>
    DeviceLost,
}

public sealed record EngineEvent(EngineEventKind Kind, Guid Token)
{
    /// <summary>Sıradakine geçilirken önceki parçanın kaldığı yer; yumuşak geçişte parçanın sonundan öncedir.</summary>
    public TimeSpan? PreviousEnd { get; init; }
}

/// <param name="Listened">Bu parçadan gerçekten duyulan süre; duraklatılan ve atlanan bölümler girmez.</param>
/// <param name="IsLoading">Parça açılıyor; süresi henüz bilinmiyor.</param>
public sealed record EngineSnapshot(Guid? Token, TimeSpan Position, TimeSpan Duration, TimeSpan Listened, bool IsLoading);

/// <summary>
/// Ses çıkışı. Olaylar <see cref="TryTakeEvent"/> ile sırayla alınır; böylece ses iş parçacığı uygulama
/// durumuna dokunmaz.
/// </summary>
public interface IPlaybackEngine : IDisposable
{
    EngineSnapshot Snapshot { get; }

    /// <summary>Parçaya geçer; crossfade açıksa çalan parça kısılırken yenisi açılır.</summary>
    void Play(EngineTrack track, TimeSpan start, bool startPaused);

    /// <summary>Sıradaki parçayı önceden hazırlar; geçiş tam zamanında ve boşluksuz yapılır. <c>null</c> vazgeçer.</summary>
    void Prepare(EngineTrack? next);

    /// <summary>Sesi duraklatır; konum korunur.</summary>
    void Pause();

    /// <summary>Duraklatılan sesi kaldığı yerden sürdürür.</summary>
    void Resume();

    /// <summary>Çalmayı tamamen durdurur ve açık dosyaları bırakır.</summary>
    void Stop();

    /// <summary>Çalan parçada verilen konuma atlar.</summary>
    void Seek(TimeSpan position);

    /// <param name="volume">0–100.</param>
    void SetVolume(int volume, bool isMuted);

    /// <summary>Uyku zamanlayıcısının geçici kısması; 1 normal, 0 sessiz.</summary>
    void SetFade(double level);

    /// <summary>Ekolayzer, crossfade ve ses dengeleme ayarlarını çalarken hemen uygular.</summary>
    void Apply(AudioSettings settings);

    /// <summary>
    /// Motorun bildirdiği sıradaki olayı (parça bitti, açılamadı vb.) alır; olay yoksa false döner.
    /// Olaylar ses iş parçacığında oluşur, uygulama bunları kendi zamanında bu yöntemle toplar.
    /// </summary>
    bool TryTakeEvent(out EngineEvent engineEvent);
}
