namespace Mulip.Core.Library;

public enum ArtistRole
{
    Primary,
    Guest,
}

/// <summary>Şarkı ile sanatçı arasındaki bağ. Ada göre değil, iki kaydın UUID'sine göre kurulur.</summary>
public sealed record SongArtistRelation
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required Guid ArtistId { get; init; }

    public required ArtistRole Role { get; init; }

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }

    public static SongArtistRelation CreatePrimary(Guid songId, Guid artistId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        SongId = songId,
        ArtistId = artistId,
        Role = ArtistRole.Primary,
        Order = 0,
        LastModifiedAt = now,
    };
}
