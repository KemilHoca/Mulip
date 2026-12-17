using Mulip.Core.Library;

namespace Mulip.Application.Backup;

/// <summary>Çöpte kalan kayıtların iki kopyasını tek öğede toplar.</summary>
internal sealed partial class LibraryMerge
{
    /// <summary>Kaydın bir kopyadaki hâli: çöpteyse öğesi, kütüphanedeyse çöpe taşınmış gibi bağlarıyla.</summary>
    private static TrashedSong? SongIn(LibraryData data, Guid id) => data.Trash.FirstOrDefault(item => item.Song.Id == id)
        ?? (data.Songs.FirstOrDefault(song => song.Id == id) is { } song
            ? new TrashedSong
            {
                Song = song,
                Artists = [.. data.SongArtists.Where(item => item.SongId == id)],
                Media = data.Media.FirstOrDefault(item => item.SongId == id),
                Genres = [.. data.SongGenres.Where(item => item.SongId == id)],
                Album = data.AlbumTracks.FirstOrDefault(item => item.SongId == id),
                Playlists = [.. data.PlaylistTracks.Where(item => item.SongId == id)],
                Favorite = FavoriteOf(data, LibraryEntity.Song, id),
                Lyrics = [.. data.Lyrics.Where(item => item.SongId == id)],
                Videos = [.. data.SongVideos.Where(item => item.SongId == id)],
                Canvases = [.. data.Canvases.Where(item => item.SongId == id)],
                DeletedAt = DateTimeOffset.MinValue,
            }
            : null);

    private static TrashedArtist? ArtistIn(LibraryData data, Guid id) => data.TrashedArtists.FirstOrDefault(item => item.Artist.Id == id)
        ?? (data.Artists.FirstOrDefault(artist => artist.Id == id) is { } artist
            ? new TrashedArtist
            {
                Artist = artist,
                Songs = [.. data.SongArtists.Where(item => item.ArtistId == id)],
                Genres = [.. data.ArtistGenres.Where(item => item.ArtistId == id)],
                Images = [.. data.ArtistImages.Where(item => item.ArtistId == id)],
                Favorite = FavoriteOf(data, LibraryEntity.Artist, id),
                DeletedAt = DateTimeOffset.MinValue,
            }
            : null);

    private static TrashedAlbum? AlbumIn(LibraryData data, Guid id) => data.TrashedAlbums.FirstOrDefault(item => item.Album.Id == id)
        ?? (data.Albums.FirstOrDefault(album => album.Id == id) is { } album
            ? new TrashedAlbum
            {
                Album = album,
                Tracks = [.. data.AlbumTracks.Where(item => item.AlbumId == id)],
                Favorite = FavoriteOf(data, LibraryEntity.Album, id),
                DeletedAt = DateTimeOffset.MinValue,
            }
            : null);

    private static TrashedPlaylist? PlaylistIn(LibraryData data, Guid id) => data.TrashedPlaylists.FirstOrDefault(item => item.Playlist.Id == id)
        ?? (data.Playlists.FirstOrDefault(playlist => playlist.Id == id) is { } playlist
            ? new TrashedPlaylist
            {
                Playlist = playlist,
                Tracks = [.. data.PlaylistTracks.Where(item => item.PlaylistId == id)],
                Favorite = FavoriteOf(data, LibraryEntity.Playlist, id),
                DeletedAt = DateTimeOffset.MinValue,
            }
            : null);

    private static TrashedVideo? VideoIn(LibraryData data, Guid id) => data.TrashedVideos.FirstOrDefault(item => item.Video.Id == id)
        ?? (data.Videos.FirstOrDefault(video => video.Id == id) is { } video
            ? new TrashedVideo
            {
                Video = video,
                Songs = [.. data.SongVideos.Where(item => item.VideoId == id)],
                DeletedAt = DateTimeOffset.MinValue,
            }
            : null);

    private static Favorite? FavoriteOf(LibraryData data, LibraryEntity target, Guid id) =>
        data.Favorites.FirstOrDefault(item => item.Target == target && item.TargetId == id);

    private TrashedSong Combine(TrashedSong? current, TrashedSong? backup, Placement lyrics, Placement canvases)
    {
        if (current is null || backup is null)
        {
            return (current ?? backup)!;
        }

        var (item, other) = InOrder(current, backup);
        var allCanvases = Union(item.Canvases, other.Canvases, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.Canvas)
            .Where(value => !canvases.Trashed.Contains(value.Id)).ToList();
        _extraCanvases.AddRange(allCanvases.Skip(SongCanvas.MaxPerSong)
            .Select(canvas => new TrashedCanvas { Canvas = canvas, DeletedAt = item.DeletedAt }));
        return item with
        {
            Song = Latest(item.Song, other.Song, song => song.LastModifiedAt),
            Media = item.Media ?? other.Media,
            Genres = [.. Union(item.Genres, other.Genres, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.SongGenre).DistinctBy(value => value.GenreId)],
            Album = item.Album ?? other.Album,
            Playlists = [.. Union(item.Playlists, other.Playlists, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.PlaylistTrack).DistinctBy(value => value.PlaylistId)],
            Favorite = item.Favorite ?? other.Favorite,
            Lyrics = WithOneActive([.. Union(item.Lyrics, other.Lyrics, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.Lyrics)
                .Where(value => !lyrics.Trashed.Contains(value.Id))]),
            Videos = [.. Union(item.Videos, other.Videos, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.SongVideo).DistinctBy(value => value.VideoId)],
            Canvases = WithOneActive([.. allCanvases.Take(SongCanvas.MaxPerSong)]),
        };
    }

    private TrashedArtist Combine(TrashedArtist? current, TrashedArtist? backup, Placement images)
    {
        if (current is null || backup is null)
        {
            return (current ?? backup)!;
        }

        var (item, other) = InOrder(current, backup);
        return item with
        {
            Artist = Latest(item.Artist, other.Artist, artist => artist.LastModifiedAt),
            Songs = Union(item.Songs, other.Songs, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.SongArtist),
            Genres = [.. Union(item.Genres, other.Genres, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.ArtistGenre).DistinctBy(value => value.GenreId)],
            Images = [.. Union(item.Images, other.Images, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.Image)
                .Where(value => !images.Trashed.Contains(value.Id))],
            Favorite = item.Favorite ?? other.Favorite,
        };
    }

    private TrashedAlbum Combine(TrashedAlbum? current, TrashedAlbum? backup)
    {
        if (current is null || backup is null)
        {
            return (current ?? backup)!;
        }

        var (item, other) = InOrder(current, backup);
        return item with
        {
            Album = Latest(item.Album, other.Album, album => album.LastModifiedAt),
            Tracks = [.. Union(item.Tracks, other.Tracks, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.AlbumTrack).DistinctBy(value => value.SongId)],
            Favorite = item.Favorite ?? other.Favorite,
        };
    }

    private TrashedPlaylist Combine(TrashedPlaylist? current, TrashedPlaylist? backup)
    {
        if (current is null || backup is null)
        {
            return (current ?? backup)!;
        }

        var (item, other) = InOrder(current, backup);
        return item with
        {
            Playlist = Latest(item.Playlist, other.Playlist, playlist => playlist.LastModifiedAt),
            Tracks = [.. Union(item.Tracks, other.Tracks, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.PlaylistTrack).DistinctBy(value => value.SongId)],
            Favorite = item.Favorite ?? other.Favorite,
        };
    }

    private TrashedVideo Combine(TrashedVideo? current, TrashedVideo? backup)
    {
        if (current is null || backup is null)
        {
            return (current ?? backup)!;
        }

        var (item, other) = InOrder(current, backup);
        return item with
        {
            Video = Latest(item.Video, other.Video, video => video.LastModifiedAt),
            Songs = [.. Union(item.Songs, other.Songs, value => value.Id, value => value.LastModifiedAt, TombstoneEntity.SongVideo).DistinctBy(value => value.SongId)],
        };
    }

    /// <summary>Son silinen öğe esastır; eşitse buradaki.</summary>
    private static (T Item, T Other) InOrder<T>(T current, T backup)
        where T : ITrashItem =>
        current.DeletedAt >= backup.DeletedAt ? (current, backup) : (backup, current);

    private static T Latest<T>(T item, T other, Func<T, DateTimeOffset> time) => time(other) > time(item) ? other : item;

    private List<T> Union<T>(
        IReadOnlyList<T> items, IReadOnlyList<T> others, Func<T, Guid> id, Func<T, DateTimeOffset> time, TombstoneEntity type)
    {
        var rest = others.ToDictionary(id);
        var result = items.Select(item => rest.Remove(id(item), out var other) ? Latest(item, other, time) : item).ToList();
        result.AddRange(others.Where(item => rest.ContainsKey(id(item)) && !IsDeleted(type, id(item), time(item))));
        return result;
    }
}
