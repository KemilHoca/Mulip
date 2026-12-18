using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <content>Çöp Kutusu: silme, geri yükleme ve kalıcı silme. Silmek hiçbir zaman ilgisiz kaydı kaldırmaz.</content>
public sealed partial class LibraryService
{
    /// <summary>Tek şarkıyı Çöp Kutusu'na taşır; kısayol.</summary>
    public Task<LibraryResult> MoveToTrashAsync(Guid songId) => MoveToTrashAsync(LibraryEntity.Song, [songId]);

    /// <summary>
    /// Seçilen şarkıları, albümleri, sanatçıları veya listeleri Çöp Kutusu'na taşır; geri alınabilir.
    /// Unknown Artist silinemez. Albüm veya sanatçı silinince şarkılar silinmez, yalnız bağları kopar (ör. albümün şarkıları Single olur).
    /// </summary>
    public Task<LibraryResult> MoveToTrashAsync(LibraryEntity type, IReadOnlyList<Guid> ids) =>
        ChangeAsync(LibraryOperation.MoveToTrash, (library, now) =>
        {
            var selected = ids.ToHashSet();
            if (type == LibraryEntity.Artist && selected.Remove(Artist.Unknown.Id) && selected.Count == 0)
            {
                return Failed(LibraryError.Protected);
            }

            var (data, count) = type switch
            {
                LibraryEntity.Song => TrashSongs(library, selected, now),
                LibraryEntity.Artist => TrashArtists(library, selected, now),
                LibraryEntity.Album => TrashAlbums(library, selected, now),
                _ => TrashPlaylists(library, selected, now),
            };
            return count == 0 ? Failed(LibraryError.NotFound) : Done(data, ids[0], count);
        });

    /// <summary>Tek öğeyi Çöp Kutusu'ndan geri getirir; kısayol.</summary>
    public Task<LibraryResult> RestoreAsync(Guid id) => RestoreAsync([id]);

    /// <summary>
    /// Öğeleri eski yerlerine döndürür. Bu arada silinmiş veya başka yere bağlanmış yerlere zorla konmaz;
    /// böyle bağlar <see cref="LibraryResult.Skipped"/> ile bildirilir.
    /// </summary>
    public Task<LibraryResult> RestoreAsync(IReadOnlyList<Guid> ids) => ChangeAsync(LibraryOperation.Restore, (library, now) =>
    {
        var selected = ids.ToHashSet();
        var (count, skipped) = (0, 0);

        // Önce profiller gelir; aynı anda geri yüklenen şarkılar onlara bağlanabilsin.
        foreach (var item in library.TrashedArtists.Where(IsSelected).ToList())
        {
            library = RestoreArtist(library, item, now);
            count++;
        }

        foreach (var item in library.TrashedAlbums.Where(IsSelected).ToList())
        {
            (library, var missing) = RestoreAlbum(library, item, now);
            skipped += missing;
            count++;
        }

        foreach (var item in library.TrashedPlaylists.Where(IsSelected).ToList())
        {
            (library, var missing) = RestorePlaylist(library, item, now);
            skipped += missing;
            count++;
        }

        foreach (var item in library.Trash.Where(IsSelected).ToList())
        {
            (library, var missing) = RestoreSong(library, item, now);
            skipped += missing;
            count++;
        }

        foreach (var item in library.TrashedImages.Where(IsSelected).ToList())
        {
            (library, var isRestored) = RestoreImage(library, item, now);
            skipped += isRestored ? 0 : 1;
            count += isRestored ? 1 : 0;
        }

        foreach (var item in library.TrashedVideos.Where(IsSelected).ToList())
        {
            (library, var missing) = RestoreVideo(library, item, now);
            skipped += missing;
            count++;
        }

        foreach (var item in library.TrashedLyrics.Where(IsSelected).ToList())
        {
            (library, var isRestored) = RestoreLyrics(library, item, now);
            skipped += isRestored ? 0 : 1;
            count += isRestored ? 1 : 0;
        }

        foreach (var item in library.TrashedCanvases.Where(IsSelected).ToList())
        {
            (library, var isRestored) = RestoreCanvas(library, item, now);
            skipped += isRestored ? 0 : 1;
            count += isRestored ? 1 : 0;
        }

        if (count == 0)
        {
            return Failed(LibraryError.NotFound);
        }

        var (data, reassigned) = LibraryRepair.Apply(library, now);
        return (data, LibraryResult.Success with
        {
            Id = ids[0],
            Count = count,
            Skipped = skipped,
            ArtistWasMissing = reassigned > 0,
        });

        bool IsSelected(ITrashItem item) => selected.Contains(item.Id);
    });

    /// <summary>Tek öğeyi Çöp Kutusu'ndan kalıcı siler; kısayol. Geri alınamaz.</summary>
    public Task<LibraryResult> DeletePermanentlyAsync(Guid id) => DeletePermanentlyAsync([id]);

    /// <summary>Geri alınamaz; dosyalar silindiği için önceki işlemler de artık geri alınamaz.</summary>
    public Task<LibraryResult> DeletePermanentlyAsync(IReadOnlyList<Guid> ids)
    {
        var selected = ids.ToHashSet();
        return ChangeAsync(
            (library, _) => library.AllTrash().Count(item => selected.Contains(item.Id)) is var count and > 0
                ? Done(WithoutTrash(library, item => selected.Contains(item.Id)), count: count)
                : Failed(LibraryError.NotFound),
            saved: _history.Clear, OperationKinds.DeletePermanently);
    }

    /// <summary>Çöp Kutusu'ndaki her şeyi kalıcı siler. Geri alınamaz ve geri alma geçmişi temizlenir.</summary>
    public Task<LibraryResult> EmptyTrashAsync() => ChangeAsync(
        (library, _) => Done(WithoutTrash(library, _ => true), count: library.AllTrash().Count()),
        saved: _history.Clear, OperationKinds.EmptyTrash);

    private async Task<int> RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var (now, days) = (clock.GetUtcNow(), RetentionDays);
        var count = Current.AllTrash().Count(item => item.IsExpired(days, now));
        if (count == 0)
        {
            return 0;
        }

        var cleaned = LibraryDiff.WithTombstones(Current, WithoutTrash(Current, item => item.IsExpired(days, now)), now);
        if (await TrySaveAsync(() => repository.SaveAsync(cleaned, cancellationToken)) != LibraryError.None)
        {
            // Kaydedilemeyen temizlik yapılmamış sayılır; sonraki açılışta yeniden denenir.
            return 0;
        }

        var before = Current;
        Current = cleaned;
        DeleteUnusedFiles(before);
        return count;
    }

    private static LibraryData WithoutTrash(LibraryData library, Func<ITrashItem, bool> shouldRemove) => library with
    {
        Trash = [.. library.Trash.Where(item => !shouldRemove(item))],
        TrashedArtists = [.. library.TrashedArtists.Where(item => !shouldRemove(item))],
        TrashedAlbums = [.. library.TrashedAlbums.Where(item => !shouldRemove(item))],
        TrashedPlaylists = [.. library.TrashedPlaylists.Where(item => !shouldRemove(item))],
        TrashedImages = [.. library.TrashedImages.Where(item => !shouldRemove(item))],
        TrashedVideos = [.. library.TrashedVideos.Where(item => !shouldRemove(item))],
        TrashedCanvases = [.. library.TrashedCanvases.Where(item => !shouldRemove(item))],
        TrashedLyrics = [.. library.TrashedLyrics.Where(item => !shouldRemove(item))],
    };

    private static (LibraryData, int) TrashSongs(LibraryData library, HashSet<Guid> ids, DateTimeOffset now)
    {
        var artists = library.SongArtists.ToLookup(relation => relation.SongId);
        var genres = library.SongGenres.ToLookup(relation => relation.SongId);
        var playlists = library.PlaylistTracks.ToLookup(track => track.SongId);
        var index = LibraryIndex.Of(library);
        var trashed = library.Songs.Where(song => ids.Contains(song.Id)).Select(song => new TrashedSong
        {
            Song = song,
            Artists = [.. artists[song.Id]],
            Media = index.Media.GetValueOrDefault(song.Id),
            Genres = [.. genres[song.Id]],
            Album = index.Tracks.GetValueOrDefault(song.Id),
            Playlists = [.. playlists[song.Id]],
            Favorite = index.FavoriteOf(LibraryEntity.Song, song.Id),
            Lyrics = [.. index.LyricsOf(song.Id)],
            Videos = [.. index.VideosOfSong(song.Id)],
            Canvases = [.. index.CanvasesOf(song.Id)],
            DeletedAt = now,
        }).ToList();

        return (WithoutSongs(library, ids, now) with { Trash = [.. library.Trash, .. trashed] }, trashed.Count);
    }

    /// <summary>Şarkıyı ve bağlarını kaldırır; albümde kalan parçaların numaraları boşluksuz yenilenir.</summary>
    private static LibraryData WithoutSongs(LibraryData library, HashSet<Guid> ids, DateTimeOffset now) =>
        WithoutMarks(AlbumOrder.Remove(library, ids, now), LibraryEntity.Song, ids) with
        {
            Songs = [.. library.Songs.Where(song => !ids.Contains(song.Id))],
            SongArtists = [.. library.SongArtists.Where(relation => !ids.Contains(relation.SongId))],
            Media = [.. library.Media.Where(asset => !ids.Contains(asset.SongId))],
            SongGenres = [.. library.SongGenres.Where(relation => !ids.Contains(relation.SongId))],
            PlaylistTracks = [.. library.PlaylistTracks.Where(track => !ids.Contains(track.SongId))],
            Lyrics = [.. library.Lyrics.Where(lyrics => !ids.Contains(lyrics.SongId))],
            SongVideos = [.. library.SongVideos.Where(relation => !ids.Contains(relation.SongId))],
            Canvases = [.. library.Canvases.Where(canvas => !ids.Contains(canvas.SongId))],
        };

    private static (LibraryData, int) TrashArtists(LibraryData library, HashSet<Guid> ids, DateTimeOffset now)
    {
        var index = LibraryIndex.Of(library);
        var trashed = library.Artists.Where(artist => ids.Contains(artist.Id)).Select(artist => new TrashedArtist
        {
            Artist = artist,
            Songs = [.. library.SongArtists.Where(relation => relation.ArtistId == artist.Id)],
            Genres = [.. library.ArtistGenres.Where(relation => relation.ArtistId == artist.Id)],
            Images = [.. index.ImagesOfArtist(artist.Id)],
            Favorite = index.FavoriteOf(LibraryEntity.Artist, artist.Id),
            DeletedAt = now,
        }).ToList();

        return (WithoutMarks(library, LibraryEntity.Artist, ids) with
        {
            Artists = [.. library.Artists.Where(artist => !ids.Contains(artist.Id))],
            SongArtists =
            [
                .. library.SongArtists
                    .Where(relation => !ids.Contains(relation.ArtistId) || relation.Role == ArtistRole.Primary)
                    .Select(relation => ids.Contains(relation.ArtistId)
                        ? relation with { ArtistId = Artist.Unknown.Id, LastModifiedAt = now }
                        : relation),
            ],
            ArtistGenres = [.. library.ArtistGenres.Where(relation => !ids.Contains(relation.ArtistId))],
            ArtistImages = [.. library.ArtistImages.Where(image => !ids.Contains(image.ArtistId))],
            TrashedArtists = [.. library.TrashedArtists, .. trashed],
        }, trashed.Count);
    }

    private static (LibraryData, int) TrashAlbums(LibraryData library, HashSet<Guid> ids, DateTimeOffset now)
    {
        var index = LibraryIndex.Of(library);
        var trashed = library.Albums.Where(album => ids.Contains(album.Id)).Select(album => new TrashedAlbum
        {
            Album = album,
            Tracks = [.. index.TracksOfAlbum(album.Id)],
            Favorite = index.FavoriteOf(LibraryEntity.Album, album.Id),
            DeletedAt = now,
        }).ToList();

        return (WithoutMarks(library, LibraryEntity.Album, ids) with
        {
            Albums = [.. library.Albums.Where(album => !ids.Contains(album.Id))],
            AlbumTracks = [.. library.AlbumTracks.Where(track => !ids.Contains(track.AlbumId))],
            TrashedAlbums = [.. library.TrashedAlbums, .. trashed],
        }, trashed.Count);
    }

    private static (LibraryData, int) TrashPlaylists(LibraryData library, HashSet<Guid> ids, DateTimeOffset now)
    {
        var index = LibraryIndex.Of(library);
        var trashed = library.Playlists.Where(playlist => ids.Contains(playlist.Id)).Select(playlist => new TrashedPlaylist
        {
            Playlist = playlist,
            Tracks = [.. index.TracksOfPlaylist(playlist.Id)],
            Favorite = index.FavoriteOf(LibraryEntity.Playlist, playlist.Id),
            DeletedAt = now,
        }).ToList();

        return (WithoutMarks(library, LibraryEntity.Playlist, ids) with
        {
            Playlists = [.. library.Playlists.Where(playlist => !ids.Contains(playlist.Id))],
            PlaylistTracks = [.. library.PlaylistTracks.Where(track => !ids.Contains(track.PlaylistId))],
            TrashedPlaylists = [.. library.TrashedPlaylists, .. trashed],
        }, trashed.Count);
    }

    private static LibraryData WithoutMarks(LibraryData library, LibraryEntity target, HashSet<Guid> ids) => library with
    {
        Favorites = [.. library.Favorites.Where(favorite => favorite.Target != target || !ids.Contains(favorite.TargetId))],
        Orders = [.. library.Orders.Where(order => order.Target != target || !ids.Contains(order.TargetId))],
    };

    private static IReadOnlyList<Favorite> WithFavorite(LibraryData library, Favorite? favorite) =>
        favorite is null ? library.Favorites : [.. library.Favorites, favorite];

    private static (LibraryData, int Skipped) RestoreSong(LibraryData library, TrashedSong item, DateTimeOffset now)
    {
        var playlists = item.Playlists.Where(track => library.Playlists.Any(playlist => playlist.Id == track.PlaylistId)).ToList();
        var videos = item.Videos.Where(relation => library.Videos.Any(video => video.Id == relation.VideoId)).ToList();
        var album = library.Albums.Any(album => album.Id == item.Album?.AlbumId) ? item.Album : null;
        library = library with
        {
            Songs = [.. library.Songs, item.Song with { LastModifiedAt = now }],
            SongArtists = [.. library.SongArtists, .. item.Artists],
            Media = item.Media is null ? library.Media : [.. library.Media, item.Media],
            SongGenres = [.. library.SongGenres, .. item.Genres],
            PlaylistTracks = [.. library.PlaylistTracks, .. playlists],
            Lyrics = [.. library.Lyrics, .. item.Lyrics],
            SongVideos = [.. library.SongVideos, .. videos],
            Canvases = [.. library.Canvases, .. item.Canvases],
            Favorites = WithFavorite(library, item.Favorite),
            Trash = [.. library.Trash.Where(other => other.Song.Id != item.Song.Id)],
        };

        // Albümü bu arada silindiyse şarkı bağımsız Single olur.
        return (album is null ? library : AlbumOrder.Reinsert(library, [album], now),
            item.Playlists.Count - playlists.Count + item.Videos.Count - videos.Count + (item.Album is not null && album is null ? 1 : 0));
    }

    private static LibraryData RestoreArtist(LibraryData library, TrashedArtist item, DateTimeOffset now)
    {
        // Birincil bağ yalnız hâlâ Unknown Artist'teyse geri alınır; kullanıcının sonradan seçtiği sanatçı ezilmez.
        var primary = item.Songs.Where(relation => relation.Role == ArtistRole.Primary).Select(relation => relation.Id).ToHashSet();
        var restored = library.SongArtists.Select(relation => primary.Contains(relation.Id) && relation.ArtistId == Artist.Unknown.Id
            ? relation with { ArtistId = item.Artist.Id, LastModifiedAt = now }
            : relation).ToList();
        var songs = library.Songs.Select(song => song.Id).ToHashSet();
        var guests = item.Songs.Where(relation => relation.Role == ArtistRole.Guest && songs.Contains(relation.SongId));
        return library with
        {
            Artists = [.. library.Artists, item.Artist with { LastModifiedAt = now }],
            SongArtists = [.. restored, .. guests],
            ArtistGenres = [.. library.ArtistGenres, .. item.Genres],
            ArtistImages = [.. library.ArtistImages, .. item.Images],
            Favorites = WithFavorite(library, item.Favorite),
            TrashedArtists = [.. library.TrashedArtists.Where(other => other.Artist.Id != item.Artist.Id)],
        };
    }

    private static (LibraryData, int Skipped) RestoreAlbum(LibraryData library, TrashedAlbum item, DateTimeOffset now)
    {
        // Yalnız hâlâ bağımsız olan şarkılar geri bağlanır (Belge 01 §8.2).
        var singles = library.Songs.Select(song => song.Id).Except(library.AlbumTracks.Select(track => track.SongId)).ToHashSet();
        var tracks = item.Tracks.Where(track => singles.Contains(track.SongId)).ToList();
        library = library with
        {
            Albums = [.. library.Albums, item.Album with { LastModifiedAt = now }],
            Favorites = WithFavorite(library, item.Favorite),
            TrashedAlbums = [.. library.TrashedAlbums.Where(other => other.Album.Id != item.Album.Id)],
        };
        return (AlbumOrder.Reinsert(library, tracks, now), item.Tracks.Count - tracks.Count);
    }

    private static (LibraryData, int Skipped) RestorePlaylist(LibraryData library, TrashedPlaylist item, DateTimeOffset now)
    {
        var songs = library.Songs.Select(song => song.Id).ToHashSet();
        var tracks = item.Tracks.Where(track => songs.Contains(track.SongId)).ToList();
        return (library with
        {
            Playlists = [.. library.Playlists, item.Playlist with { LastModifiedAt = now }],
            PlaylistTracks = [.. library.PlaylistTracks, .. tracks],
            Favorites = WithFavorite(library, item.Favorite),
            TrashedPlaylists = [.. library.TrashedPlaylists.Where(other => other.Playlist.Id != item.Playlist.Id)],
        }, item.Tracks.Count - tracks.Count);
    }

    /// <summary>Sanatçı görseli galeriye, kapak kaydına döner. O sıradaki kapak onun yerine Çöp Kutusu'na gider.</summary>
    private static (LibraryData, bool IsRestored) RestoreImage(LibraryData library, TrashedImage item, DateTimeOffset now)
    {
        var index = LibraryIndex.Of(library);
        Guid? current;
        LibraryData changed;
        switch (item.Owner)
        {
            case LibraryEntity.Artist when index.Artists.ContainsKey(item.OwnerId):
                current = null;
                var image = new ArtistImage
                {
                    Id = item.Id,
                    ArtistId = item.OwnerId,
                    ArtworkId = item.ArtworkId,
                    Order = NextImageOrder(library, item.OwnerId),
                    LastModifiedAt = now,
                };
                changed = library with { ArtistImages = [.. library.ArtistImages, image] };
                break;

            case LibraryEntity.Song when index.Songs.TryGetValue(item.OwnerId, out var song):
                current = song.ArtworkId;
                changed = library with
                {
                    Songs = Replace(library.Songs, other => other.Id == song.Id, _ => song with { ArtworkId = item.ArtworkId, LastModifiedAt = now }),
                };
                break;

            case LibraryEntity.Album when index.Albums.TryGetValue(item.OwnerId, out var album):
                current = album.ArtworkId;
                changed = library with
                {
                    Albums = Replace(library.Albums, other => other.Id == album.Id, _ => album with { ArtworkId = item.ArtworkId, LastModifiedAt = now }),
                };
                break;

            case LibraryEntity.Playlist when index.Playlists.TryGetValue(item.OwnerId, out var playlist):
                current = playlist.ArtworkId;
                changed = library with
                {
                    Playlists = Replace(library.Playlists, other => other.Id == playlist.Id,
                        _ => playlist with { ArtworkId = item.ArtworkId, LastModifiedAt = now }),
                };
                break;

            default:
                return (library, false);
        }

        IReadOnlyList<TrashedImage> remaining = [.. library.TrashedImages.Where(image => image.Id != item.Id)];
        return (changed with
        {
            TrashedImages = current is { } replaced && replaced != item.ArtworkId
                ? [.. remaining, ImageTrash.Create(replaced, item.Owner, item.OwnerId, now)]
                : remaining,
        }, true);
    }
}
