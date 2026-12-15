namespace Mulip.Core.Library;

public sealed record Song
{
    /// <summary>Şarkının değişmeyen kimliği. Aynı adlı şarkılar yalnız bununla ayırt edilir.</summary>
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public required SongDuration Duration { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
