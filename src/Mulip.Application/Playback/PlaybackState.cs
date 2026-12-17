using Mulip.Core.Playback;

namespace Mulip.Application.Playback;

/// <summary>Uygulama kapanınca hatırlanan oynatma durumu. Açılışta yalnız geri yüklenir, kendiliğinden çalmaz.</summary>
public sealed record PlaybackState
{
    public static PlaybackState Default { get; } = new();

    public int SchemaVersion { get; init; } = 1;

    public PlaybackQueue Queue { get; init; } = PlaybackQueue.Empty;

    public double PositionSeconds { get; init; }

    /// <summary>0–100; bilgisayarın ses düzeyinden bağımsızdır.</summary>
    public int Volume { get; init; } = 80;

    public bool IsMuted { get; init; }

    /// <summary>Süren dinleme; uygulama düzgün kapanınca boştur.</summary>
    public ListeningAttempt? Listening { get; init; }

    public bool IsValid() => SchemaVersion == 1 && Queue is not null && Queue.IsConsistent() && Listening?.IsValid() != false;
}

public interface IPlaybackStateStore
{
    /// <returns>Kayıt yoksa veya okunamıyorsa varsayılan durum.</returns>
    Task<PlaybackState> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="IOException">Durum yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(PlaybackState state, CancellationToken cancellationToken = default);
}

/// <summary>Uyku zamanlayıcısı: belirli bir anda veya çalan şarkının sonunda durdurur.</summary>
/// <param name="EndsAt">Boşsa çalan şarkının sonunda.</param>
public sealed record SleepTimer(DateTimeOffset? EndsAt)
{
    /// <summary>Durmadan önce sesin yavaşça kısıldığı süre.</summary>
    public static readonly TimeSpan FadeLength = TimeSpan.FromSeconds(10);

    public static SleepTimer AtEndOfTrack { get; } = new((DateTimeOffset?)null);
}
