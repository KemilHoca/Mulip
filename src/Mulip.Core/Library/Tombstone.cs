namespace Mulip.Core.Library;

public enum TombstoneEntity
{
    Song,
}

/// <summary>Kalıcı silme izi: eski bir yedek ileride birleştirilirse silinen kaydın geri gelmesini engeller.</summary>
public sealed record Tombstone
{
    public required Guid Id { get; init; }

    public required Guid EntityId { get; init; }

    public required TombstoneEntity EntityType { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }
}
