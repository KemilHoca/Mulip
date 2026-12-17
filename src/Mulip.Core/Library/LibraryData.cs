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

    public IReadOnlyList<LyricsVersion> Lyrics { get; init; } = [];

    public IReadOnlyList<Video> Videos { get; init; } = [];

    public IReadOnlyList<SongVideo> SongVideos { get; init; } = [];

    public IReadOnlyList<SongCanvas> Canvases { get; init; } = [];

    /// <summary>Silinen şarkılar.</summary>
    public IReadOnlyList<TrashedSong> Trash { get; init; } = [];

    public IReadOnlyList<TrashedArtist> TrashedArtists { get; init; } = [];

    public IReadOnlyList<TrashedAlbum> TrashedAlbums { get; init; } = [];

    public IReadOnlyList<TrashedPlaylist> TrashedPlaylists { get; init; } = [];

    public IReadOnlyList<TrashedImage> TrashedImages { get; init; } = [];

    public IReadOnlyList<TrashedVideo> TrashedVideos { get; init; } = [];

    public IReadOnlyList<TrashedCanvas> TrashedCanvases { get; init; } = [];

    public IReadOnlyList<TrashedLyrics> TrashedLyrics { get; init; } = [];

    public IReadOnlyList<Tombstone> Tombstones { get; init; } = [];

    /// <summary>Çöptekiler dahil bütün müzik kopyaları.</summary>
    public IEnumerable<MediaAsset> AllMedia() => Media.Concat(Trash.Select(item => item.Media).OfType<MediaAsset>());

    /// <summary>Çöptekiler dahil kullanılan bütün görseller.</summary>
    public IEnumerable<Guid> AllArtworkIds() => Songs.Concat(Trash.Select(item => item.Song)).Select(song => song.ArtworkId)
        .Concat(Albums.Concat(TrashedAlbums.Select(item => item.Album)).Select(album => album.ArtworkId))
        .Concat(Playlists.Concat(TrashedPlaylists.Select(item => item.Playlist)).Select(playlist => playlist.ArtworkId))
        .Concat(AllVideos().Select(video => video.PosterId))
        .OfType<Guid>()
        .Concat(ArtistImages.Concat(TrashedArtists.SelectMany(item => item.Images)).Select(image => image.ArtworkId))
        .Concat(TrashedImages.Select(image => image.ArtworkId))
        .Distinct();

    /// <summary>Çöptekiler dahil kullanılan görsel, söz, video ve Canvas dosyaları.</summary>
    public IEnumerable<ManagedFile> AllFiles() =>
    [
        .. AllArtworkIds().Select(id => new ManagedFile(ManagedFileKind.Artwork, id)),
        .. AllLyrics().Select(lyrics => new ManagedFile(ManagedFileKind.Lyrics, lyrics.TextId)),
        .. AllVideos().Select(video => new ManagedFile(ManagedFileKind.Video, video.Id)),
        .. AllCanvases().Select(canvas => new ManagedFile(ManagedFileKind.Canvas, canvas.Id)),
    ];

    public IEnumerable<LyricsVersion> AllLyrics() =>
        Lyrics.Concat(Trash.SelectMany(item => item.Lyrics)).Concat(TrashedLyrics.Select(item => item.Lyrics));

    public IEnumerable<Video> AllVideos() => Videos.Concat(TrashedVideos.Select(item => item.Video));

    public IEnumerable<SongCanvas> AllCanvases() =>
        Canvases.Concat(Trash.SelectMany(item => item.Canvases)).Concat(TrashedCanvases.Select(item => item.Canvas));

    public IEnumerable<ITrashItem> AllTrash() => Trash.Concat<ITrashItem>(TrashedArtists)
        .Concat(TrashedAlbums).Concat(TrashedPlaylists).Concat(TrashedImages)
        .Concat(TrashedVideos).Concat(TrashedCanvases).Concat(TrashedLyrics);

    /// <summary>Şarkı, sanatçı, albüm, liste veya videonun adı; çöptekiler dahil.</summary>
    public string? NameOf(Guid id) =>
        Songs.Concat(Trash.Select(item => item.Song)).FirstOrDefault(song => song.Id == id)?.Title
        ?? Artists.Concat(TrashedArtists.Select(item => item.Artist)).FirstOrDefault(artist => artist.Id == id)?.Name
        ?? Albums.Concat(TrashedAlbums.Select(item => item.Album)).FirstOrDefault(album => album.Id == id)?.Title
        ?? Playlists.Concat(TrashedPlaylists.Select(item => item.Playlist)).FirstOrDefault(playlist => playlist.Id == id)?.Name
        ?? AllVideos().FirstOrDefault(video => video.Id == id)?.Title;

    /// <summary>
    /// Tahmin yürütmeden düzeltilemeyecek durumları arar: yinelenen UUID, boş ad, bir şarkıda birden çok birincil
    /// sanatçı, müzik dosyası veya albüm, listede yinelenen şarkı, bir şarkıda üçten çok Canvas. Kopuk bağ güvenle onarılabildiği için burada hata sayılmaz.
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
            && AreUnique(AllLyrics().Select(lyrics => lyrics.Id))
            && AreUnique(AllLyrics().Select(lyrics => lyrics.TextId))
            && AreUnique(AllVideos().Select(video => video.Id))
            && AreUnique(SongVideos.Select(relation => relation.Id))
            && AreDistinct(SongVideos.Select(relation => (relation.SongId, relation.VideoId)))
            && AreUnique(AllCanvases().Select(canvas => canvas.Id))
            && Canvases.CountBy(canvas => canvas.SongId).All(pair => pair.Value <= SongCanvas.MaxPerSong)
            && AllVideos().All(video => !string.IsNullOrWhiteSpace(video.Title) && video.Info?.IsValid() == true)
            && AllCanvases().All(canvas => canvas.Info?.IsValid() == true)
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
