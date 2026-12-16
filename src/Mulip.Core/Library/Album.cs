namespace Mulip.Core.Library;

/// <summary>Albüm profili. Sanatçılar, türler ve çıkış tarihi şarkılarından hesaplanır, burada saklanmaz.</summary>
public sealed record Album
{
    public required Guid Id { get; init; }

    public required string Title { get; init; }

    public string Description { get; init; } = "";

    /// <summary>Albümün özel kapağı; şarkı kapaklarından bağımsızdır.</summary>
    public Guid? ArtworkId { get; init; }

    public double? AlbumGain { get; init; }

    public double? AlbumPeak { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}

/// <summary>Şarkının albümdeki yeri. Bir şarkı en fazla bir albümdedir.</summary>
public sealed record AlbumTrack
{
    public required Guid Id { get; init; }

    public required Guid AlbumId { get; init; }

    public required Guid SongId { get; init; }

    public required int DiscNumber { get; init; }

    public required int TrackNumber { get; init; }

    public required DateTimeOffset LastModifiedAt { get; init; }
}
