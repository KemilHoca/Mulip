using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;

namespace Mulip.Application.Backup;

internal sealed record LibraryMergeResult(
    LibraryData Data, IReadOnlyList<MergeCount> Counts, IReadOnlyList<MergeName> Deleted, IReadOnlyList<MergeName> MovedToTrash);

/// <summary>
/// Aynı hesabın iki kopyasını birleştirir (Belge 03 §14). Dosyaya dokunmaz; sonuç yalnız bu iki kütüphaneye ve verilen
/// ana bağlıdır.
/// </summary>
/// <remarks>
/// Sıra: 1) her kaydın kütüphanede mi, çöpte mi, silinmiş mi olduğu kararlaştırılır; 2) kayıtlar ve bağlar tek tek
/// birleştirilir; 3) birlikte duramayan bağlar ayıklanır; 4) kopuk bağlar onarılır ve silme izleri yazılır.
/// </remarks>
internal sealed partial class LibraryMerge
{
    private readonly DateTimeOffset _now;
    private readonly MergeNotes _notes;
    private readonly LibraryData _original;
    private readonly Dictionary<(TombstoneEntity, Guid), Tombstone> _tombstones = [];

    /// <summary>Çöpteki bir şarkıya sığmayan (dördüncü ve sonraki) Canvas'lar; ayrı çöp öğesi olur.</summary>
    private readonly List<TrashedCanvas> _extraCanvases = [];
    private LibraryData _current;
    private LibraryData _backup;

    private LibraryMerge(LibraryData current, LibraryData backup, MergeNotes notes, DateTimeOffset now)
    {
        (_original, _current, _backup, _notes, _now) = (current, current, backup, notes, now);
        foreach (var tombstone in current.Tombstones.Concat(backup.Tombstones))
        {
            var key = (tombstone.EntityType, tombstone.EntityId);
            if (!_tombstones.TryGetValue(key, out var known) || known.DeletedAt < tombstone.DeletedAt)
            {
                _tombstones[key] = tombstone;
            }
        }
    }

    /// <exception cref="InvalidDataException">Sonuç tutarlı değil; uygulanmamalıdır.</exception>
    public static LibraryMergeResult Merge(LibraryData current, LibraryData backup, MergeNotes notes, DateTimeOffset now)
    {
        var merge = new LibraryMerge(current, backup, notes, now);
        var data = merge.Run();
        return data.IsConsistent()
            ? merge.Describe(data)
            : throw new InvalidDataException("Birleştirme tutarlı bir kütüphane üretmedi.");
    }

    private LibraryData Run()
    {
        var songs = Decide(TombstoneEntity.Song, MergeCategory.Songs, data => data.Songs, data => data.Trash, item => item.Id, item => item.LastModifiedAt);
        var artists = Decide(TombstoneEntity.Artist, MergeCategory.Artists, data => data.Artists, data => data.TrashedArtists, item => item.Id, item => item.LastModifiedAt);
        var albums = Decide(TombstoneEntity.Album, MergeCategory.Albums, data => data.Albums, data => data.TrashedAlbums, item => item.Id, item => item.LastModifiedAt);
        var playlists = Decide(TombstoneEntity.Playlist, MergeCategory.Playlists, data => data.Playlists, data => data.TrashedPlaylists, item => item.Id, item => item.LastModifiedAt);
        var videos = Decide(TombstoneEntity.Video, MergeCategory.Videos, data => data.Videos, data => data.TrashedVideos, item => item.Id, item => item.LastModifiedAt);

        // Kütüphanede kalan ama bir kopyada çöpte olan kayıt, orada bağlarıyla birlikte çöpten çıkarılmış sayılır.
        // Sözler, Canvas'lar ve fotoğraflar çöpteki kaydın içinde durduğu için onlara bundan sonra bakılır.
        _current = TakeOut(_current, songs, artists, albums, playlists, videos);
        _backup = TakeOut(_backup, songs, artists, albums, playlists, videos);

        var canvases = Decide(TombstoneEntity.Canvas, MergeCategory.Canvases, data => data.Canvases, data => data.TrashedCanvases, item => item.Id, item => item.LastModifiedAt);
        var lyrics = Decide(TombstoneEntity.Lyrics, MergeCategory.Lyrics, data => data.Lyrics, data => data.TrashedLyrics, item => item.Id, item => item.LastModifiedAt);
        var images = Decide(TombstoneEntity.Image, MergeCategory.Images, data => data.ArtistImages, data => data.TrashedImages, item => item.Id, item => item.LastModifiedAt);

        // Çöpte kalan kaydın diğer kopyadaki sözleri, görselleri ve bağları da çöpteki kayda eklenir; kaybolmaz.
        var trash = songs.Trashed.Select(id => Combine(SongIn(_current, id), SongIn(_backup, id), lyrics, canvases)).ToList();
        var trashedArtists = artists.Trashed.Select(id => Combine(ArtistIn(_current, id), ArtistIn(_backup, id), images)).ToList();
        var embeddedLyrics = trash.SelectMany(item => item.Lyrics).Select(item => item.Id).ToHashSet();
        var embeddedCanvases = trash.SelectMany(item => item.Canvases).Select(item => item.Id).ToHashSet();
        var embeddedImages = trashedArtists.SelectMany(item => item.Images).Select(item => item.Id).ToHashSet();

        var data = new LibraryData
        {
            Songs = Records(data => data.Songs, item => item.Id, item => item.LastModifiedAt, MergeCategory.Songs, songs.Alive, item => item.Title),
            Artists = Records(data => data.Artists, item => item.Id, item => item.LastModifiedAt, MergeCategory.Artists, artists.Alive, item => item.Name),
            Albums = Records(data => data.Albums, item => item.Id, item => item.LastModifiedAt, MergeCategory.Albums, albums.Alive, item => item.Title),
            Playlists = Records(data => data.Playlists, item => item.Id, item => item.LastModifiedAt, MergeCategory.Playlists, playlists.Alive, item => item.Name),
            Videos = Records(data => data.Videos, item => item.Id, item => item.LastModifiedAt, MergeCategory.Videos, videos.Alive, item => item.Title),
            Canvases = Records(data => data.Canvases, item => item.Id, item => item.LastModifiedAt, MergeCategory.Canvases, canvases.Alive),
            Lyrics = Records(data => data.Lyrics, item => item.Id, item => item.LastModifiedAt, MergeCategory.Lyrics, lyrics.Alive, item => item.Name),
            ArtistImages = Records(data => data.ArtistImages, item => item.Id, item => item.LastModifiedAt, MergeCategory.Images, images.Alive),
            Genres = Relations(TombstoneEntity.Genre, data => data.Genres, item => item.Id, item => item.LastModifiedAt, MergeCategory.Genres, item => item.Name),
            Media = Records(data => data.Media, item => item.Id, item => item.LastModifiedAt, MergeCategory.Music),
            SongArtists = Relations(TombstoneEntity.SongArtist, data => data.SongArtists, item => item.Id, item => item.LastModifiedAt),
            SongGenres = Relations(TombstoneEntity.SongGenre, data => data.SongGenres, item => item.Id, item => item.LastModifiedAt),
            ArtistGenres = Relations(TombstoneEntity.ArtistGenre, data => data.ArtistGenres, item => item.Id, item => item.LastModifiedAt),
            AlbumTracks = Relations(TombstoneEntity.AlbumTrack, data => data.AlbumTracks, item => item.Id, item => item.LastModifiedAt),
            PlaylistTracks = Relations(TombstoneEntity.PlaylistTrack, data => data.PlaylistTracks, item => item.Id, item => item.LastModifiedAt),
            SongVideos = Relations(TombstoneEntity.SongVideo, data => data.SongVideos, item => item.Id, item => item.LastModifiedAt),
            Orders = Relations(TombstoneEntity.CustomOrder, data => data.Orders, item => item.Id, item => item.LastModifiedAt),
            Favorites = Relations(TombstoneEntity.Favorite, data => data.Favorites, item => item.Id, item => item.LastModifiedAt, MergeCategory.Favorites),
            Trash = trash,
            TrashedArtists = trashedArtists,
            TrashedAlbums = [.. albums.Trashed.Select(id => Combine(AlbumIn(_current, id), AlbumIn(_backup, id)))],
            TrashedPlaylists = [.. playlists.Trashed.Select(id => Combine(PlaylistIn(_current, id), PlaylistIn(_backup, id)))],
            TrashedVideos = [.. videos.Trashed.Select(id => Combine(VideoIn(_current, id), VideoIn(_backup, id)))],
            TrashedCanvases = [.. Trashed(data => data.TrashedCanvases, canvases).Where(item => !embeddedCanvases.Contains(item.Canvas.Id)), .. _extraCanvases],
            TrashedLyrics = [.. Trashed(data => data.TrashedLyrics, lyrics).Where(item => !embeddedLyrics.Contains(item.Lyrics.Id))],
            TrashedImages = [.. Trashed(data => data.TrashedImages, images).Where(item => !embeddedImages.Contains(item.Id))],
        };

        data = LibraryRepair.Apply(data, _now).Data;
        data = RemoveDuplicates(data);
        data = LimitVersions(data);
        data = KeepReplacedCovers(data);
        data = FixPositions(data);
        return LibraryDiff.WithTombstones(_original, data with { Tombstones = OrderedTombstones() }, _now);
    }

    /// <summary>Kaydın kütüphanede mi, çöpte mi kalacağı. İkisinde de yoksa kalıcı silinmiştir.</summary>
    private Placement Decide<TRecord, TTrash>(
        TombstoneEntity type, MergeCategory category, Func<LibraryData, IReadOnlyList<TRecord>> alive, Func<LibraryData, IReadOnlyList<TTrash>> trash,
        Func<TRecord, Guid> id, Func<TRecord, DateTimeOffset> time)
        where TTrash : ITrashItem
    {
        var states = new Dictionary<Guid, (DateTimeOffset At, bool IsTrashed)>();
        AddAll(_current);
        var known = states.Keys.ToHashSet();
        AddAll(_backup);

        var placement = new Placement([], []);
        foreach (var (key, state) in states)
        {
            if (_tombstones.TryGetValue((type, key), out var tombstone))
            {
                if (tombstone.DeletedAt >= state.At)
                {
                    if (!known.Contains(key))
                    {
                        _notes.KeepDeletion(category);
                    }

                    continue;
                }

                _notes.AddConflict(category, MergeConflictReason.ChangedAfterDeletion, _current.NameOf(key) ?? _backup.NameOf(key));
            }

            (state.IsTrashed ? placement.Trashed : placement.Alive).Add(key);
        }

        return placement;

        void AddAll(LibraryData side)
        {
            foreach (var record in alive(side))
            {
                Add(id(record), time(record), isTrashed: false);
            }

            foreach (var item in trash(side))
            {
                Add(item.Id, item.DeletedAt, isTrashed: true);
            }
        }

        void Add(Guid key, DateTimeOffset at, bool isTrashed)
        {
            // Aynı anda silinen ve değiştirilen kayıt çöpte kalır; oradan geri alınabilir.
            if (!states.TryGetValue(key, out var state) || state.At < at || (state.At == at && isTrashed))
            {
                states[key] = (at, isTrashed);
            }
        }
    }

    private List<T> Records<T>(
        Func<LibraryData, IReadOnlyList<T>> list, Func<T, Guid> id, Func<T, DateTimeOffset> time, MergeCategory category,
        HashSet<Guid>? included = null, Func<T, string?>? name = null)
        where T : class
    {
        var others = list(_backup).Where(item => included?.Contains(id(item)) != false).ToDictionary(id);
        var result = list(_current).Where(item => included?.Contains(id(item)) != false)
            .Select(item => others.Remove(id(item), out var other) ? _notes.Newer(item, other, time, category, name) : item)
            .ToList();
        result.AddRange(list(_backup).Where(item => others.ContainsKey(id(item))));
        return result;
    }

    /// <summary>Çöp Kutusu'na girmeyen kayıtlar: yalnız silme izi ve değişme zamanı belirler.</summary>
    private List<T> Relations<T>(
        TombstoneEntity type, Func<LibraryData, IReadOnlyList<T>> list, Func<T, Guid> id, Func<T, DateTimeOffset> time,
        MergeCategory category = MergeCategory.Links, Func<T, string?>? name = null)
        where T : class
    {
        var known = list(_current).Select(id).ToHashSet();
        return
        [
            .. Records(list, id, time, category, included: null, name).Where(item =>
            {
                if (!IsDeleted(type, id(item), time(item)))
                {
                    return true;
                }

                if (!known.Contains(id(item)))
                {
                    _notes.KeepDeletion(category);
                }

                return false;
            }),
        ];
    }

    private IEnumerable<T> Trashed<T>(Func<LibraryData, IReadOnlyList<T>> list, Placement placement)
        where T : class, ITrashItem =>
        list(_current).Concat(list(_backup)).Where(item => placement.Trashed.Contains(item.Id))
            .GroupBy(item => item.Id).Select(group => group.MaxBy(item => item.DeletedAt)!);

    private bool IsDeleted(TombstoneEntity type, Guid id, DateTimeOffset at) =>
        _tombstones.TryGetValue((type, id), out var tombstone) && tombstone.DeletedAt >= at;

    private static LibraryData TakeOut(
        LibraryData data, Placement songs, Placement artists, Placement albums, Placement playlists, Placement videos)
    {
        foreach (var item in data.Trash.Where(item => songs.Alive.Contains(item.Song.Id)).ToList())
        {
            data = data with
            {
                Songs = [.. data.Songs, item.Song],
                SongArtists = Add(data.SongArtists, item.Artists, value => value.Id),
                Media = item.Media is null ? data.Media : Add(data.Media, [item.Media], value => value.Id),
                SongGenres = Add(data.SongGenres, item.Genres, value => value.Id),
                AlbumTracks = item.Album is null ? data.AlbumTracks : Add(data.AlbumTracks, [item.Album], value => value.Id),
                PlaylistTracks = Add(data.PlaylistTracks, item.Playlists, value => value.Id),
                Favorites = WithFavorite(data, item.Favorite),
                Lyrics = Add(data.Lyrics, item.Lyrics, value => value.Id),
                SongVideos = Add(data.SongVideos, item.Videos, value => value.Id),
                Canvases = Add(data.Canvases, item.Canvases, value => value.Id),
            };
        }

        foreach (var item in data.TrashedArtists.Where(item => artists.Alive.Contains(item.Artist.Id)).ToList())
        {
            // Sanatçı silinince birincil bağları Unknown Artist'e geçmişti; o andan beri değişmeyen bağ eski hâline döner.
            var primary = item.Songs.Where(relation => relation.Role == ArtistRole.Primary).ToDictionary(relation => relation.Id);
            data = data with
            {
                Artists = [.. data.Artists, item.Artist],
                SongArtists = Add(
                    [.. data.SongArtists.Select(relation => relation.ArtistId == Artist.Unknown.Id && relation.LastModifiedAt == item.DeletedAt
                        && primary.TryGetValue(relation.Id, out var before) ? before : relation)],
                    [.. item.Songs.Where(relation => relation.Role == ArtistRole.Guest)], value => value.Id),
                ArtistGenres = Add(data.ArtistGenres, item.Genres, value => value.Id),
                ArtistImages = Add(data.ArtistImages, item.Images, value => value.Id),
                Favorites = WithFavorite(data, item.Favorite),
            };
        }

        foreach (var item in data.TrashedAlbums.Where(item => albums.Alive.Contains(item.Album.Id)).ToList())
        {
            data = data with
            {
                Albums = [.. data.Albums, item.Album],
                AlbumTracks = Add(data.AlbumTracks, item.Tracks, value => value.Id),
                Favorites = WithFavorite(data, item.Favorite),
            };
        }

        foreach (var item in data.TrashedPlaylists.Where(item => playlists.Alive.Contains(item.Playlist.Id)).ToList())
        {
            data = data with
            {
                Playlists = [.. data.Playlists, item.Playlist],
                PlaylistTracks = Add(data.PlaylistTracks, item.Tracks, value => value.Id),
                Favorites = WithFavorite(data, item.Favorite),
            };
        }

        foreach (var item in data.TrashedVideos.Where(item => videos.Alive.Contains(item.Video.Id)).ToList())
        {
            data = data with { Videos = [.. data.Videos, item.Video], SongVideos = Add(data.SongVideos, item.Songs, value => value.Id) };
        }

        return data;
    }

    private static IReadOnlyList<T> Add<T>(IReadOnlyList<T> items, IReadOnlyList<T> added, Func<T, Guid> id)
    {
        var known = items.Select(id).ToHashSet();
        return [.. items, .. added.Where(item => !known.Contains(id(item)))];
    }

    private static IReadOnlyList<Favorite> WithFavorite(LibraryData data, Favorite? favorite) =>
        favorite is null ? data.Favorites : Add(data.Favorites, [favorite], value => value.Id);

    private sealed record Placement(HashSet<Guid> Alive, HashSet<Guid> Trashed);
}
