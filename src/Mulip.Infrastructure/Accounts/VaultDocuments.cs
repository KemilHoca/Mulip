using System.Text.RegularExpressions;
using Mulip.Application.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesap klasöründeki belgelerin adları ve yerleri (Belge 03 §9).</summary>
internal static partial class VaultDocuments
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
    public const string Lyrics = "lyrics";
    public const string Videos = "videos";
    public const string SongVideos = "song-videos";
    public const string Canvases = "canvases";
    public const string TrashedVideos = "trash-videos";
    public const string TrashedCanvases = "trash-canvases";
    public const string TrashedLyrics = "trash-lyrics";
    public const string Playback = "playback";
    public const string Integrity = "integrity";

    /// <summary>Yenilenmiş ana anahtarların tanıma özetleri; bkz. <see cref="KeyLineage"/>.</summary>
    public const string FormerKeys = "former-keys";

    /// <summary>Birlikte tutarlı olması gereken belgeler; önceki sürüme hep birlikte dönülür.</summary>
    public static IReadOnlyList<string> Library { get; } =
        [Songs, Artists, SongArtists, Trash, Tombstones, Media, Albums, AlbumTracks, Genres, SongGenres,
            ArtistGenres, ArtistImages, Playlists, PlaylistTracks, Favorites, Orders,
            TrashedArtists, TrashedAlbums, TrashedPlaylists, TrashedImages,
            Lyrics, Videos, SongVideos, Canvases, TrashedVideos, TrashedCanvases, TrashedLyrics];

    /// <summary>Belgenin geldiği kütüphane sürümü; daha eski hesapta bulunmaması hata değildir.</summary>
    public static int IntroducedIn(string name) => name switch
    {
        Songs or Artists or SongArtists or Trash or Tombstones => 1,
        Media or Albums or AlbumTracks or Genres or SongGenres => 2,
        Lyrics or Videos or SongVideos or Canvases or TrashedVideos or TrashedCanvases or TrashedLyrics => 4,
        _ => 3,
    };

    /// <summary>
    /// Belge adı dosya adının parçası olur. Yedekten gelen ad güvenilir değildir; yalnız Mulip'in kullandığı biçim kabul edilir.
    /// </summary>
    public static bool IsNameValid(string? name) => name is { Length: <= 64 }
        && (name.StartsWith(DocumentNames.HistoryPrefix, StringComparison.Ordinal) ? HistoryName() : DocumentName()).IsMatch(name);

    /// <exception cref="InvalidDataException">Ad, hesap klasörünün dışını gösterebilir.</exception>
    public static string FileNameOf(string name, Guid id) =>
        IsNameValid(name) ? $"{name}.{id:N}.json.enc" : throw new InvalidDataException("Belge adı geçersiz.");

    public static string DirectoryOf(string name) => name switch
    {
        Profile => "",

        // Ör. history-2026-12 → History/2026/12
        _ when name.StartsWith(DocumentNames.HistoryPrefix, StringComparison.Ordinal) =>
            Path.Combine("History", name.Substring(DocumentNames.HistoryPrefix.Length, 4), name[^2..]),
        DocumentNames.SearchIndex => "Index",
        Trash or TrashedArtists or TrashedAlbums or TrashedPlaylists or TrashedImages
            or TrashedVideos or TrashedCanvases or TrashedLyrics => "Trash",
        Tombstones => "Tombstones",
        Integrity or DocumentNames.Operations or DocumentNames.Notifications => "Operations",
        _ => "Data",
    };

    [GeneratedRegex(@"^[a-z][a-z0-9-]*\z")]
    private static partial Regex DocumentName();

    [GeneratedRegex(@"^history-[0-9]{4}-[0-9]{2}\z")]
    private static partial Regex HistoryName();
}
