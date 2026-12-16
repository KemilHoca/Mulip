namespace Mulip.Core.Library;

/// <summary>Kütüphanenin tamamı. Değişmezdir: her işlem yeni bir kopya üretir, eski durum bozulmaz.</summary>
public sealed record LibraryData
{
    public static LibraryData Empty { get; } = new() { Artists = [Artist.Unknown], Genres = GenreCatalog.All };

    public IReadOnlyList<Song> Songs { get; init; } = [];

    public IReadOnlyList<Artist> Artists { get; init; } = [];

    public IReadOnlyList<SongArtistRelation> SongArtists { get; init; } = [];

    public IReadOnlyList<MediaAsset> Media { get; init; } = [];

    public IReadOnlyList<Album> Albums { get; init; } = [];

    public IReadOnlyList<AlbumTrack> AlbumTracks { get; init; } = [];

    public IReadOnlyList<Genre> Genres { get; init; } = [];

    public IReadOnlyList<SongGenre> SongGenres { get; init; } = [];

    public IReadOnlyList<ArtistGenre> ArtistGenres { get; init; } = [];

    public IReadOnlyList<ArtistImage> ArtistImages { get; init; } = [];

    public IReadOnlyList<Playlist> Playlists { get; init; } = [];

    public IReadOnlyList<PlaylistTrack> PlaylistTracks { get; init; } = [];

    public IReadOnlyList<Favorite> Favorites { get; init; } = [];

    public IReadOnlyList<CustomOrder> Orders { get; init; } = [];

    /// <summary>Silinen şarkılar.</summary>
    public IReadOnlyList<TrashedSong> Trash { get; init; } = [];

    public IReadOnlyList<TrashedArtist> TrashedArtists { get; init; } = [];

    public IReadOnlyList<TrashedAlbum> TrashedAlbums { get; init; } = [];

    public IReadOnlyList<TrashedPlaylist> TrashedPlaylists { get; init; } = [];

    public IReadOnlyList<TrashedImage> TrashedImages { get; init; } = [];

    public IReadOnlyList<Tombstone> Tombstones { get; init; } = [];

    /// <summary>Çöptekiler dahil bütün müzik kopyaları.</summary>
    public IEnumerable<MediaAsset> AllMedia() => Media.Concat(Trash.Select(item => item.Media).OfType<MediaAsset>());

    /// <summary>Çöptekiler dahil kullanılan bütün görseller.</summary>
    public IEnumerable<Guid> AllArtworkIds() => Songs.Concat(Trash.Select(item => item.Song)).Select(song => song.ArtworkId)
        .Concat(Albums.Concat(TrashedAlbums.Select(item => item.Album)).Select(album => album.ArtworkId))
        .Concat(Playlists.Concat(TrashedPlaylists.Select(item => item.Playlist)).Select(playlist => playlist.ArtworkId))
        .OfType<Guid>()
        .Concat(ArtistImages.Concat(TrashedArtists.SelectMany(item => item.Images)).Select(image => image.ArtworkId))
        .Concat(TrashedImages.Select(image => image.ArtworkId))
        .Distinct();

    public IEnumerable<ITrashItem> AllTrash() => Trash.Concat<ITrashItem>(TrashedArtists)
        .Concat(TrashedAlbums).Concat(TrashedPlaylists).Concat(TrashedImages);

    /// <summary>
    /// Tahmin yürütmeden düzeltilemeyecek durumları arar: yinelenen UUID, boş ad, bir şarkıda birden çok birincil
    /// sanatçı, müzik dosyası veya albüm, listede yinelenen şarkı. Kopuk bağ güvenle onarılabildiği için burada hata sayılmaz.
    /// </summary>
    public bool IsConsistent()
    {
        var songs = Songs.Concat(Trash.Select(item => item.Song)).ToList();
        var artists = Artists.Concat(TrashedArtists.Select(item => item.Artist)).ToList();
        var albums = Albums.Concat(TrashedAlbums.Select(item => item.Album)).ToList();
        var playlists = Playlists.Concat(TrashedPlaylists.Select(item => item.Playlist)).ToList();
        var relations = SongArtists.Concat(Trash.SelectMany(item => item.Artists)).ToList();

        return AreUnique(songs.Select(song => song.Id))
            && AreUnique(artists.Select(artist => artist.Id))
            && AreUnique(relations.Select(relation => relation.Id))
            && AreUnique(relations.Where(relation => relation.Role == ArtistRole.Primary).Select(relation => relation.SongId))
            && AreUnique(AllMedia().Select(media => media.Id))
            && AreUnique(AllMedia().Select(media => media.SongId))
            && AreUnique(albums.Select(album => album.Id))
            && AreUnique(AlbumTracks.Select(track => track.Id))
            && AreUnique(AlbumTracks.Select(track => track.SongId))
            && AreUnique(Genres.Select(genre => genre.Id))
            && AreUnique(SongGenres.Select(relation => relation.Id))
            && AreUnique(ArtistGenres.Select(relation => relation.Id))
            && AreUnique(ArtistImages.Select(image => image.Id))
            && AreUnique(playlists.Select(playlist => playlist.Id))
            && AreUnique(PlaylistTracks.Select(track => track.Id))
            && AreDistinct(PlaylistTracks.Select(track => (track.PlaylistId, track.SongId)))
            && AreUnique(Favorites.Select(favorite => favorite.Id))
            && AreDistinct(Favorites.Select(favorite => (favorite.Target, favorite.TargetId)))
            && AreDistinct(Orders.Select(order => (order.Target, order.TargetId)))
            && AreUnique(TrashedImages.Select(image => image.Id))
            && albums.TrueForAll(album => !string.IsNullOrWhiteSpace(album.Title))
            && playlists.TrueForAll(playlist => !string.IsNullOrWhiteSpace(playlist.Name))
            && Genres.All(genre => !string.IsNullOrWhiteSpace(genre.Name))
            && songs.TrueForAll(song => !string.IsNullOrWhiteSpace(song.Title) && song.Duration.TotalSeconds > 0)
            && artists.TrueForAll(artist => !string.IsNullOrWhiteSpace(artist.Name));
    }

    private static bool AreUnique(IEnumerable<Guid> ids) => AreDistinct(ids.Select(id => id == Guid.Empty ? (Guid?)null : id));

    /// <summary>Boş kimlik hiçbir zaman geçerli değildir.</summary>
    private static bool AreDistinct<T>(IEnumerable<T> keys)
    {
        var seen = new HashSet<T>();
        return keys.All(key => key is not null && seen.Add(key));
    }
}
