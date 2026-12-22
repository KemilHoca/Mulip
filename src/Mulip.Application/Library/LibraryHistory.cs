using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>Geri alınabilen işlem türleri; düğmede ve mesajda adı görünür.</summary>
public enum LibraryOperation
{
    AddSong,
    EditSongs,
    MoveToTrash,
    Restore,
    AddArtist,
    EditArtist,
    ResetArtist,
    AddAlbum,
    EditAlbum,
    AlbumTracks,
    AddPlaylist,
    EditPlaylist,
    PlaylistTracks,
    Favorite,
    Reorder,
    EditGenres,
    EditImages,
    EditLyrics,
    AddVideo,
    EditVideo,
    VideoLinks,
    EditCanvas,

    /// <summary>Kütüphane dosyasının dışındaki işlemler: dinleme geçmişi ve Smart Mix ayarı.</summary>
    DeleteHistory,
    HideSuggestion,
    ResetMix,
}

/// <summary>Bir işlemin öncesi ve sonrası. Kütüphane değişmez olduğu için kopya yalnız değişen kayıtlar kadar yer tutar.</summary>
internal sealed record LibraryStep(LibraryOperation Operation, LibraryData Before, LibraryData After)
{
    /// <summary>Kütüphane dosyasının dışındaki işlem (dinleme geçmişi, Smart Mix); kütüphane verisi yerine bunlar çalıştırılır.</summary>
    public OutsideStep? Outside { get; init; }
}

/// <param name="Count">İşlemden etkilenen kayıt sayısı.</param>
/// <param name="Undo">Kaydedilemezse <c>false</c> döner; adım yığında yerinde kalır.</param>
internal sealed record OutsideStep(int Count, Func<Task<bool>> Undo, Func<Task<bool>> Redo);

/// <summary>Son 20 işlemin geri alma ve yineleme yığını (Belge 01 §15). Yalnız bellektedir.</summary>
internal sealed class LibraryHistory
{
    public const int Limit = 20;

    private readonly List<LibraryStep> _undo = [];
    private readonly List<LibraryStep> _redo = [];

    public LibraryStep? NextUndo => _undo.LastOrDefault();

    public LibraryStep? NextRedo => _redo.LastOrDefault();

    /// <summary>Geri alma için saklanması gereken dosyalar.</summary>
    public IEnumerable<ManagedFile> Files() =>
        _undo.Concat(_redo).SelectMany(step => step.Before.AllFiles().Concat(step.After.AllFiles()));

    public void Add(LibraryStep step)
    {
        _redo.Clear();
        Push(_undo, step);
    }

    public void MoveToRedo() => Move(_undo, _redo);

    public void MoveToUndo() => Move(_redo, _undo);

    public void Clear()
    {
        _undo.Clear();
        _redo.Clear();
    }

    private static void Move(List<LibraryStep> from, List<LibraryStep> to)
    {
        var step = from[^1];
        from.RemoveAt(from.Count - 1);
        Push(to, step);
    }

    private static void Push(List<LibraryStep> steps, LibraryStep step)
    {
        steps.Add(step);
        if (steps.Count > Limit)
        {
            steps.RemoveAt(0);
        }
    }
}

/// <summary>İki kütüphane sürümü arasındaki farkı başka bir sürüme uygular ve kalıcı silme izlerini çıkarır.</summary>
internal static class LibraryDiff
{
    /// <summary>
    /// <paramref name="from"/> → <paramref name="to"/> farkını <paramref name="current"/> üzerine uygular. Aradaki
    /// ilgisiz değişiklikler (ör. içe aktarılan şarkılar) korunur.
    /// </summary>
    public static LibraryData Apply(LibraryData current, LibraryData from, LibraryData to, DateTimeOffset now) => current with
    {
        Songs = Merge(current.Songs, from.Songs, to.Songs, item => item.Id, item => item with { LastModifiedAt = now }),
        Artists = Merge(current.Artists, from.Artists, to.Artists, item => item.Id, item => item with { LastModifiedAt = now }),
        SongArtists = Merge(current.SongArtists, from.SongArtists, to.SongArtists, item => item.Id, item => item with { LastModifiedAt = now }),
        Media = Merge(current.Media, from.Media, to.Media, item => item.Id, item => item with { LastModifiedAt = now }),
        Albums = Merge(current.Albums, from.Albums, to.Albums, item => item.Id, item => item with { LastModifiedAt = now }),
        AlbumTracks = Merge(current.AlbumTracks, from.AlbumTracks, to.AlbumTracks, item => item.Id, item => item with { LastModifiedAt = now }),
        Genres = Merge(current.Genres, from.Genres, to.Genres, item => item.Id, item => item with { LastModifiedAt = now }),
        SongGenres = Merge(current.SongGenres, from.SongGenres, to.SongGenres, item => item.Id, item => item with { LastModifiedAt = now }),
        ArtistGenres = Merge(current.ArtistGenres, from.ArtistGenres, to.ArtistGenres, item => item.Id, item => item with { LastModifiedAt = now }),
        ArtistImages = Merge(current.ArtistImages, from.ArtistImages, to.ArtistImages, item => item.Id, item => item with { LastModifiedAt = now }),
        Playlists = Merge(current.Playlists, from.Playlists, to.Playlists, item => item.Id, item => item with { LastModifiedAt = now }),
        PlaylistTracks = Merge(current.PlaylistTracks, from.PlaylistTracks, to.PlaylistTracks, item => item.Id, item => item with { LastModifiedAt = now }),
        Favorites = Merge(current.Favorites, from.Favorites, to.Favorites, item => item.Id, item => item with { LastModifiedAt = now }),
        Orders = Merge(current.Orders, from.Orders, to.Orders, item => item.Id, item => item with { LastModifiedAt = now }),
        Lyrics = Merge(current.Lyrics, from.Lyrics, to.Lyrics, item => item.Id, item => item with { LastModifiedAt = now }),
        Videos = Merge(current.Videos, from.Videos, to.Videos, item => item.Id, item => item with { LastModifiedAt = now }),
        SongVideos = Merge(current.SongVideos, from.SongVideos, to.SongVideos, item => item.Id, item => item with { LastModifiedAt = now }),
        Canvases = Merge(current.Canvases, from.Canvases, to.Canvases, item => item.Id, item => item with { LastModifiedAt = now }),
        Trash = MergeTrash(current.Trash, from.Trash, to.Trash),
        TrashedArtists = MergeTrash(current.TrashedArtists, from.TrashedArtists, to.TrashedArtists),
        TrashedAlbums = MergeTrash(current.TrashedAlbums, from.TrashedAlbums, to.TrashedAlbums),
        TrashedPlaylists = MergeTrash(current.TrashedPlaylists, from.TrashedPlaylists, to.TrashedPlaylists),
        TrashedImages = MergeTrash(current.TrashedImages, from.TrashedImages, to.TrashedImages),
        TrashedVideos = MergeTrash(current.TrashedVideos, from.TrashedVideos, to.TrashedVideos),
        TrashedCanvases = MergeTrash(current.TrashedCanvases, from.TrashedCanvases, to.TrashedCanvases),
        TrashedLyrics = MergeTrash(current.TrashedLyrics, from.TrashedLyrics, to.TrashedLyrics),
    };

    /// <summary>
    /// Artık ne kütüphanede ne de çöpte bulunan her kayıt ve bağ için iz bırakır; geri gelen kaydın izini kaldırır.
    /// </summary>
    public static LibraryData WithTombstones(LibraryData before, LibraryData after, DateTimeOffset now)
    {
        var existing = Entities(after).ToHashSet();
        var kept = after.Tombstones.Where(tombstone => !existing.Contains((tombstone.EntityType, tombstone.EntityId))).ToList();

        // Birleştirmede silme izi yedekten de gelmiş olabilir; aynı kayda ikinci iz yazılmaz.
        var marked = kept.Select(tombstone => (tombstone.EntityType, tombstone.EntityId)).ToHashSet();
        var removed = Entities(before).Distinct().Where(entity => !existing.Contains(entity) && !marked.Contains(entity)).ToList();
        if (removed.Count == 0 && kept.Count == after.Tombstones.Count)
        {
            return after;
        }

        return after with
        {
            Tombstones =
            [
                .. kept,
                .. removed.Select(entity => new Tombstone
                {
                    Id = Guid.NewGuid(),
                    EntityId = entity.Id,
                    EntityType = entity.Type,
                    DeletedAt = now,
                }),
            ],
        };
    }

    private static IEnumerable<(TombstoneEntity Type, Guid Id)> Entities(LibraryData data) =>
    [
        .. data.Songs.Concat(data.Trash.Select(item => item.Song)).Select(item => (TombstoneEntity.Song, item.Id)),
        .. data.Artists.Concat(data.TrashedArtists.Select(item => item.Artist)).Select(item => (TombstoneEntity.Artist, item.Id)),
        .. data.Albums.Concat(data.TrashedAlbums.Select(item => item.Album)).Select(item => (TombstoneEntity.Album, item.Id)),
        .. data.Playlists.Concat(data.TrashedPlaylists.Select(item => item.Playlist)).Select(item => (TombstoneEntity.Playlist, item.Id)),
        .. data.Genres.Select(item => (TombstoneEntity.Genre, item.Id)),
        .. data.ArtistImages.Concat(data.TrashedArtists.SelectMany(item => item.Images)).Select(item => (TombstoneEntity.Image, item.Id)),
        .. data.TrashedImages.Select(item => (TombstoneEntity.Image, item.Id)),
        .. data.SongArtists.Concat(data.Trash.SelectMany(item => item.Artists)).Concat(data.TrashedArtists.SelectMany(item => item.Songs))
            .Select(item => (TombstoneEntity.SongArtist, item.Id)),
        .. data.SongGenres.Concat(data.Trash.SelectMany(item => item.Genres)).Select(item => (TombstoneEntity.SongGenre, item.Id)),
        .. data.AlbumTracks.Concat(data.Trash.Select(item => item.Album).OfType<AlbumTrack>())
            .Concat(data.TrashedAlbums.SelectMany(item => item.Tracks)).Select(item => (TombstoneEntity.AlbumTrack, item.Id)),
        .. data.PlaylistTracks.Concat(data.Trash.SelectMany(item => item.Playlists))
            .Concat(data.TrashedPlaylists.SelectMany(item => item.Tracks)).Select(item => (TombstoneEntity.PlaylistTrack, item.Id)),
        .. data.Favorites.Concat(new[]
            {
                data.Trash.Select(item => item.Favorite), data.TrashedArtists.Select(item => item.Favorite),
                data.TrashedAlbums.Select(item => item.Favorite), data.TrashedPlaylists.Select(item => item.Favorite),
            }.SelectMany(items => items).OfType<Favorite>()).Select(item => (TombstoneEntity.Favorite, item.Id)),
        .. data.ArtistGenres.Concat(data.TrashedArtists.SelectMany(item => item.Genres)).Select(item => (TombstoneEntity.ArtistGenre, item.Id)),
        .. data.Orders.Select(item => (TombstoneEntity.CustomOrder, item.Id)),
        .. data.AllLyrics().Select(item => (TombstoneEntity.Lyrics, item.Id)),
        .. data.AllVideos().Select(item => (TombstoneEntity.Video, item.Id)),
        .. data.SongVideos.Concat(data.Trash.SelectMany(item => item.Videos)).Concat(data.TrashedVideos.SelectMany(item => item.Songs))
            .Select(item => (TombstoneEntity.SongVideo, item.Id)),
        .. data.AllCanvases().Select(item => (TombstoneEntity.Canvas, item.Id)),
    ];

    private static IReadOnlyList<T> MergeTrash<T>(IReadOnlyList<T> current, IReadOnlyList<T> from, IReadOnlyList<T> to)
        where T : class, ITrashItem =>
        Merge(current, from, to, item => item.Id, item => item);

    private static IReadOnlyList<T> Merge<T>(
        IReadOnlyList<T> current, IReadOnlyList<T> from, IReadOnlyList<T> to, Func<T, Guid> id, Func<T, T> touch)
        where T : class
    {
        if (ReferenceEquals(from, to))
        {
            return current;
        }

        var old = from.ToDictionary(id);
        var target = to.ToDictionary(id);
        var changed = target.Where(pair => !old.TryGetValue(pair.Key, out var before) || !before.Equals(pair.Value))
            .ToDictionary(pair => pair.Key, pair => touch(pair.Value));
        var result = current
            .Where(item => target.ContainsKey(id(item)) || !old.ContainsKey(id(item)))
            .Select(item => changed.Remove(id(item), out var replacement) ? replacement : item)
            .ToList();
        return [.. result, .. changed.Values];
    }
}
