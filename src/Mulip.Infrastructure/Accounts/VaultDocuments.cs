namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesap klasöründeki belgelerin adları ve yerleri (Belge 03 §9).</summary>
internal static class VaultDocuments
{
    public const string Profile = "account";
    public const string Settings = "settings";
    public const string Devices = "devices";
    public const string Songs = "songs";
    public const string Artists = "artists";
    public const string SongArtists = "song-artists";
    public const string Trash = "trash";
    public const string Tombstones = "tombstones";
    public const string Media = "media";
    public const string Albums = "albums";
    public const string AlbumTracks = "album-tracks";
    public const string Genres = "genres";
    public const string SongGenres = "song-genres";
    public const string ArtistGenres = "artist-genres";
    public const string ArtistImages = "artist-images";
    public const string Playlists = "playlists";
    public const string PlaylistTracks = "playlist-tracks";
    public const string Favorites = "favorites";
    public const string Orders = "custom-orders";
    public const string TrashedArtists = "trash-artists";
    public const string TrashedAlbums = "trash-albums";
    public const string TrashedPlaylists = "trash-playlists";
    public const string TrashedImages = "trash-images";
    public const string Playback = "playback";
    public const string Integrity = "integrity";

    /// <summary>Birlikte tutarlı olması gereken belgeler; önceki sürüme hep birlikte dönülür.</summary>
    public static IReadOnlyList<string> Library { get; } =
        [Songs, Artists, SongArtists, Trash, Tombstones, Media, Albums, AlbumTracks, Genres, SongGenres,
            ArtistGenres, ArtistImages, Playlists, PlaylistTracks, Favorites, Orders,
            TrashedArtists, TrashedAlbums, TrashedPlaylists, TrashedImages];

    /// <summary>Belgenin geldiği kütüphane sürümü; daha eski hesapta bulunmaması hata değildir.</summary>
    public static int IntroducedIn(string name) => name switch
    {
        Songs or Artists or SongArtists or Trash or Tombstones => 1,
        Media or Albums or AlbumTracks or Genres or SongGenres => 2,
        _ => 3,
    };

    public static string DirectoryOf(string name) => name switch
    {
        Profile => "",
        Trash or TrashedArtists or TrashedAlbums or TrashedPlaylists or TrashedImages => "Trash",
        Tombstones => "Tombstones",
        Integrity => "Operations",
        _ => "Data",
    };
}
