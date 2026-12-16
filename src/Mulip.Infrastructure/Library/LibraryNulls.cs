using Mulip.Core.Library;

namespace Mulip.Infrastructure.Library;

/// <summary>JSON listelerinin içindeki <c>null</c> kayıtları C# engellemez; böyle dosya bozuk sayılır.</summary>
internal static class LibraryNulls
{
    public static bool Contains(LibraryData data) =>
        HasNull(data.Songs) || HasNull(data.Artists) || HasNull(data.SongArtists) || HasNull(data.Tombstones)
        || HasNull(data.Media) || HasNull(data.Albums) || HasNull(data.AlbumTracks) || HasNull(data.Genres)
        || HasNull(data.SongGenres) || HasNull(data.Trash)
        || data.Trash.Any(item => HasNull(item.Artists) || HasNull(item.Genres));

    private static bool HasNull<T>(IReadOnlyList<T> items)
        where T : class =>
        items.Any(item => item is null);
}
