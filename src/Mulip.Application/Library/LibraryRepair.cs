using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>
/// Belge 03 §11'in güvenli onarımı: sanatçısı bulunamayan şarkı Unknown Artist'e bağlanır,
/// var olmayan şarkı, albüm veya türe ait bağ kaldırılır. Şarkı kayıtlarına dokunmaz.
/// </summary>
public static class LibraryRepair
{
    public static (LibraryData Data, int ReassignedSongs) Apply(LibraryData library, DateTimeOffset now)
    {
        IReadOnlyList<Artist> artists = library.Artists.Any(artist => artist.Id == Artist.Unknown.Id)
            ? library.Artists
            : [Artist.Unknown, .. library.Artists];
        var artistIds = artists.Select(artist => artist.Id).ToHashSet();
        var songIds = library.Songs.Select(song => song.Id).ToHashSet();

        var validRelations = library.SongArtists
            .Where(relation => songIds.Contains(relation.SongId) && artistIds.Contains(relation.ArtistId))
            .ToList();
        var linkedSongs = validRelations
            .Where(relation => relation.Role == ArtistRole.Primary)
            .Select(relation => relation.SongId)
            .ToHashSet();
        var reassigned = library.Songs
            .Where(song => !linkedSongs.Contains(song.Id))
            .Select(song => SongArtistRelation.CreatePrimary(song.Id, Artist.Unknown.Id, now))
            .ToList();

        var albumIds = library.Albums.Select(album => album.Id).ToHashSet();
        var genreIds = library.Genres.Select(genre => genre.Id).ToHashSet();

        return (library with
        {
            Artists = artists,
            SongArtists = [.. validRelations, .. reassigned],
            Media = [.. library.Media.Where(media => songIds.Contains(media.SongId))],
            AlbumTracks = [.. library.AlbumTracks.Where(track =>
                songIds.Contains(track.SongId) && albumIds.Contains(track.AlbumId))],
            SongGenres = [.. library.SongGenres.Where(relation =>
                songIds.Contains(relation.SongId) && genreIds.Contains(relation.GenreId))],
        }, reassigned.Count);
    }
}
