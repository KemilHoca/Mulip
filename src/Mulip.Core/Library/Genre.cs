namespace Mulip.Core.Library;

public sealed record Genre
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Boşsa İngilizce arayüzde de <see cref="Name"/> gösterilir.</summary>
    public string? EnglishName { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

public sealed record SongGenre
{
    public required Guid Id { get; init; }

    public required Guid SongId { get; init; }

    public required Guid GenreId { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
