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
        || data.Trash.Any(item => HasNull(item.Artists) || HasNull(item.Genres) || HasNull(item.Playlists))
        || data.TrashedArtists.Any(item => HasNull(item.Songs) || HasNull(item.Genres) || HasNull(item.Images))
        || data.TrashedAlbums.Any(item => HasNull(item.Tracks))
        || data.TrashedPlaylists.Any(item => HasNull(item.Tracks));

    private static bool HasNull<T>(IReadOnlyList<T> items)
        where T : class =>
        items.Any(item => item is null);
}
