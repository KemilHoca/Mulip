namespace Mulip.Core.Library;

/// <summary>Çöp Kutusu'ndaki her öğenin ortak yönü. Saklama süresi kendi silinme anından başlar.</summary>
public interface ITrashItem
{
    /// <summary>Silinen kaydın kimliği; geri yüklenince değişmez.</summary>
    Guid Id { get; }

    DateTimeOffset DeletedAt { get; }
}

public static class TrashRules
{
    public const int DefaultRetentionDays = 30;

    /// <summary>Seçilebilir saklama süreleri; 0 sınırsız demektir.</summary>
    public static IReadOnlyList<int> RetentionChoices { get; } = [7, 14, 30, 60, 90, 180, 0];

    public static bool IsExpired(this ITrashItem item, int retentionDays, DateTimeOffset now) =>
        retentionDays > 0 && now >= item.DeletedAt.AddDays(retentionDays);

    /// <returns>Kalan gün; süre sınırsızsa <c>null</c>.</returns>
    public static int? DaysLeft(this ITrashItem item, int retentionDays, DateTimeOffset now) => retentionDays > 0
        ? Math.Max(0, (int)Math.Ceiling((item.DeletedAt.AddDays(retentionDays) - now).TotalDays))
        : null;
}

/// <summary>Silinen şarkı; geri yüklemek için gereken bağlarıyla birlikte saklanır.</summary>
public sealed record TrashedSong : ITrashItem
{
    public required Song Song { get; init; }

    public required IReadOnlyList<SongArtistRelation> Artists { get; init; }

    public MediaAsset? Media { get; init; }

    public IReadOnlyList<SongGenre> Genres { get; init; } = [];

    public AlbumTrack? Album { get; init; }

    public IReadOnlyList<PlaylistTrack> Playlists { get; init; } = [];

    public Favorite? Favorite { get; init; }

    public IReadOnlyList<LyricsVersion> Lyrics { get; init; } = [];

    public IReadOnlyList<SongVideo> Videos { get; init; } = [];

    public IReadOnlyList<SongCanvas> Canvases { get; init; } = [];

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Song.Id;
}

public sealed record TrashedArtist : ITrashItem
{
    public required Artist Artist { get; init; }

    /// <summary>Silinmeden önceki şarkı bağları; birincil olanlar o sırada Unknown Artist'e geçmiştir.</summary>
    public required IReadOnlyList<SongArtistRelation> Songs { get; init; }

    public required IReadOnlyList<ArtistGenre> Genres { get; init; }

    public required IReadOnlyList<ArtistImage> Images { get; init; }

    public Favorite? Favorite { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Artist.Id;
}

public sealed record TrashedAlbum : ITrashItem
{
    public required Album Album { get; init; }

    public required IReadOnlyList<AlbumTrack> Tracks { get; init; }

    public Favorite? Favorite { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Album.Id;
}

public sealed record TrashedPlaylist : ITrashItem
{
    public required Playlist Playlist { get; init; }

    public required IReadOnlyList<PlaylistTrack> Tracks { get; init; }

    public Favorite? Favorite { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Playlist.Id;
}

public sealed record TrashedVideo : ITrashItem
{
    public required Video Video { get; init; }

    public required IReadOnlyList<SongVideo> Songs { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Video.Id;
}

public sealed record TrashedCanvas : ITrashItem
{
    public required SongCanvas Canvas { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Canvas.Id;
}

public sealed record TrashedLyrics : ITrashItem
{
    public required LyricsVersion Lyrics { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }

    Guid ITrashItem.Id => Lyrics.Id;
}

/// <summary>Değiştirilen veya silinen kapak ya da sanatçı fotoğrafı.</summary>
public sealed record TrashedImage : ITrashItem
{
    public required Guid Id { get; init; }

    public required Guid ArtworkId { get; init; }

    /// <summary>Görselin ait olduğu kaydın türü ve kimliği.</summary>
    public required LibraryEntity Owner { get; init; }

    public required Guid OwnerId { get; init; }

    public required DateTimeOffset DeletedAt { get; init; }
}
