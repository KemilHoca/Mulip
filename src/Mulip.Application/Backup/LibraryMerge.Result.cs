using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;

namespace Mulip.Application.Backup;

/// <summary>Birlikte duramayan kayıtlar, sıra numaraları ve rapor.</summary>
internal sealed partial class LibraryMerge
{
    private LibraryData RemoveDuplicates(LibraryData data)
    {
        // Önce birden çok birincil sanatçı, sonra aynı sanatçının ikinci kez (konuk olarak) bağlanması ayıklanır.
        var artists = Unique(data.SongArtists, TombstoneEntity.SongArtist,
            item => (item.SongId, item.Role == ArtistRole.Primary ? Guid.Empty : item.Id), item => item.Id, item => item.LastModifiedAt);
        return data with
        {
            SongArtists = Unique(artists, TombstoneEntity.SongArtist, item => (item.SongId, item.ArtistId), item => item.Id,
                item => item.Role == ArtistRole.Primary ? DateTimeOffset.MaxValue : item.LastModifiedAt, isConflict: false),
            Media = Unique(data.Media, null, item => item.SongId, item => item.Id, item => item.LastModifiedAt, MergeCategory.Music),
            SongGenres = Unique(data.SongGenres, TombstoneEntity.SongGenre, item => (item.SongId, item.GenreId), item => item.Id, item => item.LastModifiedAt, isConflict: false),
            ArtistGenres = Unique(data.ArtistGenres, TombstoneEntity.ArtistGenre, item => (item.ArtistId, item.GenreId), item => item.Id, item => item.LastModifiedAt, isConflict: false),
            AlbumTracks = Unique(data.AlbumTracks, TombstoneEntity.AlbumTrack, item => item.SongId, item => item.Id, item => item.LastModifiedAt),
            PlaylistTracks = Unique(data.PlaylistTracks, TombstoneEntity.PlaylistTrack, item => (item.PlaylistId, item.SongId), item => item.Id, item => item.LastModifiedAt),
            Favorites = Unique(data.Favorites, TombstoneEntity.Favorite, item => (item.Target, item.TargetId), item => item.Id, item => item.LastModifiedAt, MergeCategory.Favorites, isConflict: false),
            Orders = Unique(data.Orders, TombstoneEntity.CustomOrder, item => (item.Target, item.TargetId), item => item.Id, item => item.LastModifiedAt, isConflict: false),
            SongVideos = Unique(data.SongVideos, TombstoneEntity.SongVideo, item => (item.SongId, item.VideoId), item => item.Id, item => item.LastModifiedAt),
        };
    }

    /// <summary>Aynı anlamdaki bağlardan yenisini bırakır. Kaldırılanın izi yazılır; aynı yedek yeniden birleştirilirse dönmez.</summary>
    /// <param name="isConflict">İkisi de aynı şeyi söylüyorsa (ör. iki favori işareti) bildirilecek bir kayıp yoktur.</param>
    private IReadOnlyList<T> Unique<T, TKey>(
        IReadOnlyList<T> items, TombstoneEntity? type, Func<T, TKey> key, Func<T, Guid> id, Func<T, DateTimeOffset> time,
        MergeCategory category = MergeCategory.Links, bool isConflict = true)
        where TKey : notnull
    {
        var winners = new Dictionary<TKey, T>();
        foreach (var item in items)
        {
            // Liste buradaki kayıtlarla başlar; zaman eşitse buradaki kalır.
            if (!winners.TryGetValue(key(item), out var winner) || time(item) > time(winner))
            {
                winners[key(item)] = item;
            }
        }

        if (winners.Count == items.Count)
        {
            return items;
        }

        var kept = winners.Values.Select(id).ToHashSet();
        foreach (var item in items.Where(item => !kept.Contains(id(item))))
        {
            if (type is { } entity)
            {
                _tombstones[(entity, id(item))] = new Tombstone { Id = Guid.NewGuid(), EntityId = id(item), EntityType = entity, DeletedAt = _now };
            }

            if (isConflict)
            {
                _notes.AddConflict(category, MergeConflictReason.Duplicate);
            }
        }

        return [.. items.Where(item => kept.Contains(id(item)))];
    }

    /// <summary>Üçten fazla Canvas olursa en yeniler kalır, diğerleri Çöp Kutusu'na gider. Her şarkıda tek söz ve tek Canvas etkindir.</summary>
    private LibraryData LimitVersions(LibraryData data)
    {
        var extra = data.Canvases.GroupBy(canvas => canvas.SongId)
            .SelectMany(group => group.OrderByDescending(canvas => canvas.LastModifiedAt).Skip(SongCanvas.MaxPerSong)).ToList();
        extra.ForEach(_ => _notes.AddConflict(MergeCategory.Canvases, MergeConflictReason.Duplicate));
        return data with
        {
            Canvases = [.. data.Canvases.Except(extra).GroupBy(canvas => canvas.SongId).SelectMany(group => WithOneActive([.. group]))],
            TrashedCanvases = [.. data.TrashedCanvases, .. extra.Select(canvas => new TrashedCanvas { Canvas = canvas, DeletedAt = _now })],
            Lyrics = [.. data.Lyrics.GroupBy(lyrics => lyrics.SongId).SelectMany(group => WithOneActive([.. group]))],
        };
    }

    private IReadOnlyList<SongCanvas> WithOneActive(IReadOnlyList<SongCanvas> items)
    {
        var active = items.Where(item => item.IsActive).MaxBy(item => item.LastModifiedAt);
        return items.Count(item => item.IsActive) <= 1 ? items
            : [.. items.Select(item => item.IsActive && item.Id != active!.Id ? item with { IsActive = false, LastModifiedAt = _now } : item)];
    }

    private IReadOnlyList<LyricsVersion> WithOneActive(IReadOnlyList<LyricsVersion> items)
    {
        var active = items.Where(item => item.IsActive).MaxBy(item => item.LastModifiedAt);
        return items.Count(item => item.IsActive) <= 1 ? items
            : [.. items.Select(item => item.IsActive && item.Id != active!.Id ? item with { IsActive = false, LastModifiedAt = _now } : item)];
    }

    /// <summary>Yedekteki kayıt kazanınca buradaki kapak kaybolmaz, Çöp Kutusu'na gider.</summary>
    private LibraryData KeepReplacedCovers(LibraryData data)
    {
        var used = data.AllArtworkIds().ToHashSet();
        var alive = data.Songs.Select(item => item.Id).Concat(data.Albums.Select(item => item.Id)).Concat(data.Playlists.Select(item => item.Id)).ToHashSet();
        var lost = _original.Songs.Select(item => (Owner: LibraryEntity.Song, item.Id, item.ArtworkId))
            .Concat(_original.Albums.Select(item => (Owner: LibraryEntity.Album, item.Id, item.ArtworkId)))
            .Concat(_original.Playlists.Select(item => (Owner: LibraryEntity.Playlist, item.Id, item.ArtworkId)))
            .Where(cover => cover.ArtworkId is { } artwork && !used.Contains(artwork) && alive.Contains(cover.Id))
            .DistinctBy(cover => cover.ArtworkId).ToList();
        return lost.Count == 0 ? data : data with
        {
            TrashedImages = [.. data.TrashedImages, .. lost.Select(cover => ImageTrash.Create(cover.ArtworkId!.Value, cover.Owner, cover.Id, _now))],
        };
    }

    /// <summary>İki kopyada ayrı ayrı eklenenler aynı sıraya düşerse yan yana dizilir.</summary>
    private LibraryData FixPositions(LibraryData data) => data with
    {
        PlaylistTracks = Renumber(data.PlaylistTracks, item => item.PlaylistId, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        Favorites = Renumber(data.Favorites, item => item.Target, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        Orders = Renumber(data.Orders, item => item.Target, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        ArtistImages = Renumber(data.ArtistImages, item => item.ArtistId, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        Lyrics = Renumber(data.Lyrics, item => item.SongId, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        Canvases = Renumber(data.Canvases, item => item.SongId, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        SongVideos = Renumber(data.SongVideos, item => item.SongId, item => item.Order, item => item.LastModifiedAt,
            (item, order) => item with { Order = order, LastModifiedAt = _now }),
        AlbumTracks = Renumber(data.AlbumTracks, item => (item.AlbumId, item.DiscNumber), item => item.TrackNumber, item => item.LastModifiedAt,
            (item, number) => item with { TrackNumber = number, LastModifiedAt = _now }),
    };

    private static IReadOnlyList<T> Renumber<T, TKey>(
        IReadOnlyList<T> items, Func<T, TKey> group, Func<T, int> position, Func<T, DateTimeOffset> time, Func<T, int, T> move)
        where T : class
        where TKey : notnull
    {
        var moved = new Dictionary<T, T>(ReferenceEqualityComparer.Instance);
        foreach (var list in items.GroupBy(group).Where(list => list.DistinctBy(position).Count() != list.Count()))
        {
            var last = int.MinValue;
            foreach (var item in list.OrderBy(position).ThenBy(time))
            {
                var wanted = position(item);
                if (wanted <= last)
                {
                    wanted = last + 1;
                    moved[item] = move(item, wanted);
                }

                last = wanted;
            }
        }

        return moved.Count == 0 ? items : [.. items.Select(item => moved.GetValueOrDefault(item) ?? item)];
    }

    /// <summary>Değişen iz yoksa liste sırası korunur; aynı yedeği yeniden birleştirmek dosyayı değiştirmez.</summary>
    private IReadOnlyList<Tombstone> OrderedTombstones()
    {
        var ids = _tombstones.Values.Select(item => item.Id).ToHashSet();
        var known = _original.Tombstones.Where(item => ids.Contains(item.Id)).ToList();
        ids.ExceptWith(known.Select(item => item.Id));
        return [.. known, .. _tombstones.Values.Where(item => ids.Contains(item.Id))];
    }

    private LibraryMergeResult Describe(LibraryData data)
    {
        var (counts, deleted, moved) = (new List<MergeCount>(), new List<MergeName>(), new List<MergeName>());
        foreach (var category in Enum.GetValues<MergeCategory>().Where(category => category <= MergeCategory.Links))
        {
            var before = StatesOf(_original, category).ToDictionary(state => state.Id);
            var after = StatesOf(data, category).ToList();
            var total = before.Count;
            var (added, updated, trashed) = (0, 0, 0);
            foreach (var state in after)
            {
                if (!before.Remove(state.Id, out var old))
                {
                    added++;
                }
                else if (state.IsTrashed && !old.IsTrashed)
                {
                    trashed++;
                    AddName(moved, state.Name);
                }
                else if (state.IsTrashed != old.IsTrashed || !ContentComparer.AreSame(state.Record, old.Record))
                {
                    updated++;
                }
            }

            foreach (var old in before.Values)
            {
                AddName(deleted, old.Name);
            }

            counts.Add(new MergeCount(category, total, after.Count, added, updated, after.Count - added - updated - trashed,
                before.Count, trashed, _notes.DeletionKept.GetValueOrDefault(category), _notes.ConflictsIn(category)));

            void AddName(List<MergeName> names, string? name)
            {
                if (name is not null)
                {
                    names.Add(new MergeName(category, name));
                }
            }
        }

        return new LibraryMergeResult(data, counts, deleted, moved);
    }

    private static IEnumerable<State> StatesOf(LibraryData data, MergeCategory category) => category switch
    {
        MergeCategory.Songs => data.Songs.Select(item => new State(item.Id, item, false, item.Title))
            .Concat(data.Trash.Select(item => new State(item.Song.Id, item, true, item.Song.Title))),
        MergeCategory.Music => data.AllMedia().Select(item => new State(item.Id, item)),
        MergeCategory.Artists => data.Artists.Select(item => new State(item.Id, item, false, item.Name))
            .Concat(data.TrashedArtists.Select(item => new State(item.Artist.Id, item, true, item.Artist.Name))),
        MergeCategory.Albums => data.Albums.Select(item => new State(item.Id, item, false, item.Title))
            .Concat(data.TrashedAlbums.Select(item => new State(item.Album.Id, item, true, item.Album.Title))),
        MergeCategory.Playlists => data.Playlists.Select(item => new State(item.Id, item, false, item.Name))
            .Concat(data.TrashedPlaylists.Select(item => new State(item.Playlist.Id, item, true, item.Playlist.Name))),
        MergeCategory.Genres => data.Genres.Where(item => !GenreCatalog.Contains(item.Id)).Select(item => new State(item.Id, item, false, item.Name)),
        MergeCategory.Images => data.ArtistImages.Concat(data.TrashedArtists.SelectMany(item => item.Images)).Select(item => new State(item.Id, item))
            .Concat(data.TrashedImages.Select(item => new State(item.Id, item, true))).DistinctBy(item => item.Id),
        MergeCategory.Lyrics => data.Lyrics.Concat(data.Trash.SelectMany(item => item.Lyrics)).Select(item => new State(item.Id, item))
            .Concat(data.TrashedLyrics.Select(item => new State(item.Lyrics.Id, item, true))),
        MergeCategory.Videos => data.Videos.Select(item => new State(item.Id, item, false, item.Title))
            .Concat(data.TrashedVideos.Select(item => new State(item.Video.Id, item, true, item.Video.Title))),
        MergeCategory.Canvases => data.Canvases.Concat(data.Trash.SelectMany(item => item.Canvases)).Select(item => new State(item.Id, item))
            .Concat(data.TrashedCanvases.Select(item => new State(item.Canvas.Id, item, true))),
        MergeCategory.Favorites => data.Favorites.Select(item => new State(item.Id, item)),
        MergeCategory.Links => data.SongArtists.Select(item => new State(item.Id, item))
            .Concat(data.SongGenres.Select(item => new State(item.Id, item)))
            .Concat(data.ArtistGenres.Select(item => new State(item.Id, item)))
            .Concat(data.AlbumTracks.Select(item => new State(item.Id, item)))
            .Concat(data.PlaylistTracks.Select(item => new State(item.Id, item)))
            .Concat(data.SongVideos.Select(item => new State(item.Id, item)))
            .Concat(data.Orders.Select(item => new State(item.Id, item))),
        _ => [],
    };

    private sealed record State(Guid Id, object Record, bool IsTrashed = false, string? Name = null);
}
