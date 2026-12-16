using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>
/// Belge 03 §11'in güvenli onarımı: sanatçısı bulunamayan şarkı Unknown Artist'e bağlanır, var olmayan kayda ait bağ
/// kaldırılır, aynı adlı özel tür yerleşik türe bağlanır. Şarkı kayıtlarına dokunmaz.
/// </summary>
public static class LibraryRepair
{
    public static (LibraryData Data, int ReassignedSongs) Apply(LibraryData library, DateTimeOffset now)
    {
        library = MergeGenres(library, now);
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
        var videoIds = library.Videos.Select(video => video.Id).ToHashSet();
        var playlistIds = library.Playlists.Select(playlist => playlist.Id).ToHashSet();

        return (library with
        {
            Artists = artists,
            SongArtists = [.. validRelations, .. reassigned],
            Media = [.. library.Media.Where(media => songIds.Contains(media.SongId))],
            AlbumTracks = [.. library.AlbumTracks.Where(track =>
                songIds.Contains(track.SongId) && albumIds.Contains(track.AlbumId))],
            SongGenres = [.. library.SongGenres.Where(relation =>
                songIds.Contains(relation.SongId) && genreIds.Contains(relation.GenreId))],
            ArtistGenres = [.. library.ArtistGenres.Where(relation =>
                artistIds.Contains(relation.ArtistId) && genreIds.Contains(relation.GenreId))],
            ArtistImages = [.. library.ArtistImages.Where(image => artistIds.Contains(image.ArtistId))],
            PlaylistTracks = [.. library.PlaylistTracks.Where(track =>
                songIds.Contains(track.SongId) && playlistIds.Contains(track.PlaylistId))],
            Lyrics = [.. library.Lyrics.Where(lyrics => songIds.Contains(lyrics.SongId))],
            SongVideos = [.. library.SongVideos.Where(relation =>
                songIds.Contains(relation.SongId) && videoIds.Contains(relation.VideoId))],
            Canvases = [.. library.Canvases.Where(canvas => songIds.Contains(canvas.SongId))],
            Favorites = [.. library.Favorites.Where(favorite => Exists(favorite.Target, favorite.TargetId))],
            Orders = [.. library.Orders.Where(order => Exists(order.Target, order.TargetId))],
        }, reassigned.Count);

        bool Exists(LibraryEntity target, Guid id) => (target switch
        {
            LibraryEntity.Song => songIds,
            LibraryEntity.Artist => artistIds,
            LibraryEntity.Album => albumIds,
            _ => playlistIds,
        }).Contains(id);
    }

    /// <summary>Yerleşik türleri ekler; aynı adlı özel türün bağlarını yerleşik olana taşır.</summary>
    private static LibraryData MergeGenres(LibraryData library, DateTimeOffset now)
    {
        var custom = library.Genres.Where(genre => !GenreCatalog.Contains(genre.Id)).ToList();
        var replacements = custom
            .Select(genre => (genre.Id, BuiltIn: LibraryQueries.FindGenre(GenreCatalog.All, genre.Name)))
            .Where(pair => pair.BuiltIn is not null)
            .ToDictionary(pair => pair.Id, pair => pair.BuiltIn!.Id);
        if (replacements.Count == 0)
        {
            return library.Genres.Count == custom.Count + GenreCatalog.All.Count
                ? library
                : library with { Genres = [.. GenreCatalog.All, .. custom] };
        }

        return library with
        {
            Genres = [.. GenreCatalog.All, .. custom.Where(genre => !replacements.ContainsKey(genre.Id))],
            SongGenres = Merge(library.SongGenres),
            Trash = [.. library.Trash.Select(item => item with { Genres = Merge(item.Genres) })],
        };

        IReadOnlyList<SongGenre> Merge(IReadOnlyList<SongGenre> relations) =>
        [
            .. relations.Select(relation => replacements.TryGetValue(relation.GenreId, out var id)
                    ? relation with { GenreId = id, LastModifiedAt = now }
                    : relation)
                .DistinctBy(relation => (relation.SongId, relation.GenreId)),
        ];
    }
}
