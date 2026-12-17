using Mulip.Core.Listening;

namespace Mulip.Application.Playback;

/// <summary>
/// Süren dinleme. Kuyruk durumuyla birlikte saklanır; uygulama çökerse bir sonraki açılışta geçmişe yazılır.
/// </summary>
public sealed record ListeningAttempt
{
    /// <summary>Geçmişe yazılınca olayın kimliği olur; aynı dinleme iki kez eklenemez.</summary>
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    public required TimeSpan StartPosition { get; init; }

    public required ListeningSnapshot Song { get; init; }

    public TimeSpan Listened { get; init; }

    public TimeSpan Position { get; init; }

    /// <summary>Süre ve konumun son okunduğu an.</summary>
    public required DateTimeOffset SeenAt { get; init; }

    public bool IsValid() => Id != Guid.Empty && Song is { Artist: not null, Guests: not null, Genres: not null }
        && Listened >= TimeSpan.Zero && SeenAt >= StartedAt;

    public ListeningEvent ToEvent(ListeningEnd end, DateTimeOffset endedAt) => new()
    {
        Id = Id,
        SongId = SongId,
        StartedAt = StartedAt,
        EndedAt = endedAt > StartedAt ? endedAt : StartedAt,
        Listened = Listened,
        StartPosition = StartPosition,
        EndPosition = Position,
        End = end,
        Song = Song,
    };
}
