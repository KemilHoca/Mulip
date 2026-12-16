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

    public string Biography { get; init; } = "";

    /// <summary>Kişide doğum, grupta kuruluş tarihi.</summary>
    public PartialDate? BornOrFormedOn { get; init; }

    /// <summary>ISO 3166-1 alpha-2 kodu, ör. <c>TR</c>. Ad, seçili dilde gösterilir.</summary>
    public string? CountryCode { get; init; }

    public string Notes { get; init; } = "";

    /// <summary>Galerideki ana fotoğraf (<see cref="ArtistImage.Id"/>).</summary>
    public Guid? PhotoId { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Sanatçı galerisindeki görsel.</summary>
public sealed record ArtistImage
{
    public required Guid Id { get; init; }

    public required Guid ArtistId { get; init; }

    /// <summary>Görsel dosyasının kimliği.</summary>
    public required Guid ArtworkId { get; init; }

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

public sealed record ArtistGenre
{
    public required Guid Id { get; init; }

    public required Guid ArtistId { get; init; }

    public required Guid GenreId { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
