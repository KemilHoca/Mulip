namespace Mulip.Core.Library;

/// <summary>Çalma listesi. Adı benzersiz olmak zorunda değildir.</summary>
public sealed record Playlist
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    public string Description { get; init; } = "";

    public Guid? ArtworkId { get; init; }

    public required DateTimeOffset CreatedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Şarkının listedeki yeri. Bir şarkı aynı listede bir kez bulunur.</summary>
public sealed record PlaylistTrack
{
    public required Guid Id { get; init; }

    public required Guid PlaylistId { get; init; }

    public required Guid SongId { get; init; }

    /// <summary>Kullanıcının özel sırası.</summary>
    public required int Order { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
