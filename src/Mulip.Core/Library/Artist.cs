namespace Mulip.Core.Library;

public sealed record Artist
{
    /// <summary>Sanatçısı belirtilmeyen şarkıların bağlandığı, silinemeyen özel profil.</summary>
    public static Artist Unknown { get; } = new()
    {
        Id = new Guid("a7f0c1de-0000-4000-8000-000000000001"),
        Name = "Unknown Artist",
        LastModifiedAt = DateTimeOffset.UnixEpoch,
    };

    public required Guid Id { get; init; }

    /// <summary>Benzersiz değildir; aynı adlı iki ayrı sanatçı olabilir.</summary>
    public required string Name { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
