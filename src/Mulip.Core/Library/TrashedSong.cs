namespace Mulip.Core.Library;

/// <summary>Çöp Kutusu'ndaki şarkı; geri yüklemek için gereken sanatçı bağlarıyla birlikte saklanır.</summary>
public sealed record TrashedSong
{
    /// <summary>Belge 03 §12: varsayılan saklama süresi.</summary>
    public static readonly TimeSpan Retention = TimeSpan.FromDays(30);

    public required Song Song { get; init; }

    public required IReadOnlyList<SongArtistRelation> Artists { get; init; }

    public MediaAsset? Media { get; init; }

    public IReadOnlyList<SongGenre> Genres { get; init; } = [];

    public AlbumTrack? Album { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    public bool IsExpired(DateTimeOffset now) => now >= DeletedAt + Retention;

    public int DaysLeft(DateTimeOffset now) => Math.Max(0, (int)Math.Ceiling((DeletedAt + Retention - now).TotalDays));
}
