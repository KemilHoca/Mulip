using Mulip.Core.Library;

namespace Mulip.Infrastructure.Library;

/// <summary>JSON listelerinin içindeki <c>null</c> kayıtları C# engellemez; böyle dosya bozuk sayılır.</summary>
internal static class LibraryNulls
{
    public static bool Contains(LibraryData data) =>
        HasNull(data.Songs) || HasNull(data.Artists) || HasNull(data.SongArtists) || HasNull(data.Tombstones)
        || HasNull(data.Media) || HasNull(data.Albums) || HasNull(data.AlbumTracks) || HasNull(data.Genres)
        || HasNull(data.SongGenres) || HasNull(data.Trash)
        || HasNull(data.ArtistGenres)
        || HasNull(data.ArtistImages)
        || HasNull(data.Playlists)
        || HasNull(data.PlaylistTracks)
        || HasNull(data.Favorites)
        || HasNull(data.Orders)
        || HasNull(data.TrashedArtists)
        || HasNull(data.TrashedAlbums)
        || HasNull(data.TrashedPlaylists)
        || HasNull(data.TrashedImages)
        || HasNull(data.Lyrics)
        || HasNull(data.Videos)
        || HasNull(data.SongVideos)
        || HasNull(data.Canvases)
        || HasNull(data.TrashedVideos)
        || HasNull(data.TrashedCanvases)
        || HasNull(data.TrashedLyrics)
        || data.Trash.Any(item => HasNull(item.Artists) || HasNull(item.Genres) || HasNull(item.Playlists)
            || HasNull(item.Lyrics) || HasNull(item.Videos) || HasNull(item.Canvases))
        || data.TrashedArtists.Any(item => HasNull(item.Songs) || HasNull(item.Genres) || HasNull(item.Images))
        || data.TrashedAlbums.Any(item => HasNull(item.Tracks))
        || data.TrashedPlaylists.Any(item => HasNull(item.Tracks))
        || data.TrashedVideos.Any(item => item.Video is null || HasNull(item.Songs))
        || data.TrashedCanvases.Any(item => item.Canvas is null)
        || data.TrashedLyrics.Any(item => item.Lyrics is null);

    private static bool HasNull<T>(IReadOnlyList<T> items)
        where T : class =>
        items.Any(item => item is null);
}
