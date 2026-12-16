using System.Runtime.CompilerServices;
using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>
/// Kütüphanenin bağlarını bir kez dizinler ve türetilen bilgileri hesaplar. Kütüphane değişmez olduğu için aynı
/// sürümün dizini yeniden kurulmaz. Buradaki hiçbir değer dosyaya yazılmaz (Belge 02 §7.3).
/// </summary>
public sealed class LibraryIndex
{
    private static readonly ConditionalWeakTable<LibraryData, LibraryIndex> Cache = [];

    private readonly Dictionary<Guid, Artist> _primaryArtists;
    private readonly ILookup<Guid, Artist> _guests;
    private readonly ILookup<Guid, SongArtistRelation> _songsOfArtist;
    private readonly ILookup<Guid, AlbumTrack> _tracksOfAlbum;
    private readonly ILookup<Guid, Genre> _genresOfSong;
    private readonly ILookup<Guid, Genre> _genresOfArtist;
    private readonly ILookup<Guid, PlaylistTrack> _tracksOfPlaylist;
    private readonly ILookup<Guid, ArtistImage> _imagesOfArtist;
    private readonly ILookup<Guid, LyricsVersion> _lyrics;
    private readonly ILookup<Guid, SongVideo> _videosOfSong;
    private readonly ILookup<Guid, SongVideo> _songsOfVideo;
    private readonly ILookup<Guid, SongCanvas> _canvases;
    private readonly Dictionary<(LibraryEntity, Guid), Favorite> _favorites;
    private readonly Dictionary<(LibraryEntity, Guid), int> _orders;

    private LibraryIndex(LibraryData library)
    {
        Songs = library.Songs.ToDictionary(song => song.Id);
        Artists = library.Artists.ToDictionary(artist => artist.Id);
        Albums = library.Albums.ToDictionary(album => album.Id);
        Playlists = library.Playlists.ToDictionary(playlist => playlist.Id);
        Genres = library.Genres.ToDictionary(genre => genre.Id);
        Media = library.Media.ToDictionary(media => media.SongId);
        Tracks = library.AlbumTracks.ToDictionary(track => track.SongId);
        _primaryArtists = library.SongArtists.Where(relation => relation.Role == ArtistRole.Primary)
            .ToDictionary(relation => relation.SongId, relation => Artists[relation.ArtistId]);
        _guests = library.SongArtists.Where(relation => relation.Role == ArtistRole.Guest).OrderBy(relation => relation.Order)
            .ToLookup(relation => relation.SongId, relation => Artists[relation.ArtistId]);
        _songsOfArtist = library.SongArtists.ToLookup(relation => relation.ArtistId);
        _tracksOfAlbum = library.AlbumTracks.OrderBy(track => track.DiscNumber).ThenBy(track => track.TrackNumber)
            .ToLookup(track => track.AlbumId);
        _genresOfSong = library.SongGenres.ToLookup(relation => relation.SongId, relation => Genres[relation.GenreId]);
        _genresOfArtist = library.ArtistGenres.ToLookup(relation => relation.ArtistId, relation => Genres[relation.GenreId]);
        _tracksOfPlaylist = library.PlaylistTracks.OrderBy(track => track.Order).ToLookup(track => track.PlaylistId);
        _imagesOfArtist = library.ArtistImages.OrderBy(image => image.Order).ToLookup(image => image.ArtistId);
        Videos = library.Videos.ToDictionary(video => video.Id);
        _lyrics = library.Lyrics.OrderBy(lyrics => lyrics.Order).ToLookup(lyrics => lyrics.SongId);
        _videosOfSong = library.SongVideos.OrderBy(relation => relation.Order).ToLookup(relation => relation.SongId);
        _songsOfVideo = library.SongVideos.ToLookup(relation => relation.VideoId);
        _canvases = library.Canvases.OrderBy(canvas => canvas.Order).ToLookup(canvas => canvas.SongId);
        _favorites = library.Favorites.ToDictionary(favorite => (favorite.Target, favorite.TargetId));
        _orders = library.Orders.ToDictionary(order => (order.Target, order.TargetId), order => order.Order);
    }

    public IReadOnlyDictionary<Guid, Song> Songs { get; }

    public IReadOnlyDictionary<Guid, Artist> Artists { get; }

    public IReadOnlyDictionary<Guid, Album> Albums { get; }

    public IReadOnlyDictionary<Guid, Playlist> Playlists { get; }

    public IReadOnlyDictionary<Guid, Genre> Genres { get; }

    public IReadOnlyDictionary<Guid, Video> Videos { get; }

    /// <summary>Şarkı kimliğine göre müzik dosyaları.</summary>
    public IReadOnlyDictionary<Guid, MediaAsset> Media { get; }

    /// <summary>Şarkı kimliğine göre albümdeki yeri. Bulunmayan şarkı bağımsız Single'dır.</summary>
    public IReadOnlyDictionary<Guid, AlbumTrack> Tracks { get; }

    public static LibraryIndex Of(LibraryData library) => Cache.GetValue(library, static data => new LibraryIndex(data));

    public Artist PrimaryArtistOf(Guid songId) => _primaryArtists.GetValueOrDefault(songId, Artist.Unknown);

    public IEnumerable<Artist> GuestsOf(Guid songId) => _guests[songId];

    public IEnumerable<Genre> GenresOfSong(Guid songId) => _genresOfSong[songId];

    public IEnumerable<Genre> GenresOfArtist(Guid artistId) => _genresOfArtist[artistId];

    public Album? AlbumOf(Guid songId) => Tracks.TryGetValue(songId, out var track) ? Albums[track.AlbumId] : null;

    /// <summary>Disk ve parça numarası sırasıyla.</summary>
    public IEnumerable<AlbumTrack> TracksOfAlbum(Guid albumId) => _tracksOfAlbum[albumId];

    /// <summary>Listenin özel sırasıyla.</summary>
    public IEnumerable<PlaylistTrack> TracksOfPlaylist(Guid playlistId) => _tracksOfPlaylist[playlistId];

    public IEnumerable<ArtistImage> ImagesOfArtist(Guid artistId) => _imagesOfArtist[artistId];

    public IEnumerable<LyricsVersion> LyricsOf(Guid songId) => _lyrics[songId];

    /// <summary>Gösterilen sürüm; kullanıcı seçmediyse ilki.</summary>
    public LyricsVersion? ActiveLyricsOf(Guid songId) =>
        _lyrics[songId].FirstOrDefault(lyrics => lyrics.IsActive) ?? _lyrics[songId].FirstOrDefault();

    public IEnumerable<SongVideo> VideosOfSong(Guid songId) => _videosOfSong[songId];

    public IEnumerable<SongVideo> SongsOfVideo(Guid videoId) => _songsOfVideo[videoId];

    public IEnumerable<SongCanvas> CanvasesOf(Guid songId) => _canvases[songId];

    public SongCanvas? ActiveCanvasOf(Guid songId) =>
        _canvases[songId].FirstOrDefault(canvas => canvas.IsActive) ?? _canvases[songId].FirstOrDefault();

    /// <param name="role">Boşsa birincil ve konuk olduğu bütün şarkılar.</param>
    public IEnumerable<Song> SongsOfArtist(Guid artistId, ArtistRole? role = null) => _songsOfArtist[artistId]
        .Where(relation => role is null || relation.Role == role)
        .Select(relation => relation.SongId)
        .Distinct()
        .Select(songId => Songs[songId]);

    public Guid? PhotoOf(Artist artist) =>
        _imagesOfArtist[artist.Id].FirstOrDefault(image => image.Id == artist.PhotoId)?.ArtworkId;

    public Favorite? FavoriteOf(LibraryEntity target, Guid id) => _favorites.GetValueOrDefault((target, id));

    /// <returns>Özel sıradaki yeri; hiç sıralanmamışsa <c>null</c>.</returns>
    public int? OrderOf(LibraryEntity target, Guid id) => _orders.TryGetValue((target, id), out var order) ? order : null;

    /// <summary>Albümdeki birincil ve konuk sanatçıların birleşimi, parça sırasıyla.</summary>
    public IReadOnlyList<Artist> ArtistsOfAlbum(Guid albumId) =>
    [
        .. _tracksOfAlbum[albumId].SelectMany(track => _guests[track.SongId].Prepend(PrimaryArtistOf(track.SongId)))
            .DistinctBy(artist => artist.Id)
            .OrderBy(artist => artist.Id == Artist.Unknown.Id),
    ];

    public IReadOnlyList<Genre> GenresOfAlbum(Guid albumId) =>
        [.. _tracksOfAlbum[albumId].SelectMany(track => _genresOfSong[track.SongId]).DistinctBy(genre => genre.Id)];

    /// <summary>Albümdeki tarihli şarkıların en yenisi (Belge 01 §8.2).</summary>
    public PartialDate? ReleaseDateOfAlbum(Guid albumId) =>
        _tracksOfAlbum[albumId].Select(track => Songs[track.SongId].ReleaseDate).OfType<PartialDate>().Cast<PartialDate?>().Max();

    /// <summary>Birincil veya konuk olduğu tarihli şarkıların en eskisi (Belge 01 §8.1).</summary>
    public PartialDate? FirstReleaseOfArtist(Guid artistId) =>
        SongsOfArtist(artistId).Select(song => song.ReleaseDate).OfType<PartialDate>().Cast<PartialDate?>().Min();
}
