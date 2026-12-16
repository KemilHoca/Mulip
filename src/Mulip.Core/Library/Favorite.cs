namespace Mulip.Core.Library;

public enum LibraryEntity
{
    Song,
    Artist,
    Album,
    Playlist,
}

/// <summary>Favori işareti. Kayıttan bağımsızdır; favoriden çıkarmak kaydı silmez.</summary>
public sealed record Favorite
{
    public required Guid Id { get; init; }

    public required LibraryEntity Target { get; init; }

    public required Guid TargetId { get; init; }

    /// <summary>Favoriler sayfasındaki özel sıra.</summary>
    public required int Order { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Kütüphane veya sanatçılar sayfasındaki özel sıra. Kayıt yoksa varsayılan sıra geçerlidir.</summary>
public sealed record CustomOrder
{
    public required Guid Id { get; init; }

    public required LibraryEntity Target { get; init; }

    public required Guid TargetId { get; init; }

    public required int Order { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
