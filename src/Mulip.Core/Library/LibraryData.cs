namespace Mulip.Core.Library;

/// <summary>Kütüphanenin tamamı. Değişmezdir: her işlem yeni bir kopya üretir, eski durum bozulmaz.</summary>
public sealed record LibraryData
{
    public static LibraryData Empty { get; } = new() { Artists = [Artist.Unknown] };

    public IReadOnlyList<Song> Songs { get; init; } = [];

    public IReadOnlyList<Artist> Artists { get; init; } = [];

    public IReadOnlyList<SongArtistRelation> SongArtists { get; init; } = [];

    public IReadOnlyList<MediaAsset> Media { get; init; } = [];

    public IReadOnlyList<Album> Albums { get; init; } = [];

    public IReadOnlyList<AlbumTrack> AlbumTracks { get; init; } = [];

    public IReadOnlyList<Genre> Genres { get; init; } = [];

    public IReadOnlyList<SongGenre> SongGenres { get; init; } = [];

    public IReadOnlyList<TrashedSong> Trash { get; init; } = [];

    public IReadOnlyList<Tombstone> Tombstones { get; init; } = [];

    /// <summary>Çöptekiler dahil bütün müzik kopyaları.</summary>
    public IEnumerable<MediaAsset> AllMedia() => Media.Concat(Trash.Select(item => item.Media).OfType<MediaAsset>());

    /// <summary>Çöptekiler dahil kullanılan bütün kapaklar.</summary>
    public IEnumerable<Guid> AllArtworkIds() =>
        Songs.Concat(Trash.Select(item => item.Song)).Select(song => song.ArtworkId).OfType<Guid>().Distinct();

    /// <summary>
    /// Tahmin yürütmeden düzeltilemeyecek durumları arar: yinelenen UUID, boş ad veya bir şarkıda
    /// birden çok birincil sanatçı, müzik dosyası veya albüm. Kopuk sanatçı bağı güvenle onarılabildiği için burada hata sayılmaz.
    /// </summary>
    public bool IsConsistent()
    {
        var songs = Songs.Concat(Trash.Select(item => item.Song)).ToList();
        var relations = SongArtists.Concat(Trash.SelectMany(item => item.Artists)).ToList();

        return AreUnique(songs.Select(song => song.Id))
            && AreUnique(Artists.Select(artist => artist.Id))
            && AreUnique(relations.Select(relation => relation.Id))
            && AreUnique(relations.Where(relation => relation.Role == ArtistRole.Primary).Select(relation => relation.SongId))
            && AreUnique(AllMedia().Select(media => media.Id))
            && AreUnique(AllMedia().Select(media => media.SongId))
            && AreUnique(Albums.Select(album => album.Id))
            && AreUnique(AlbumTracks.Select(track => track.Id))
            && AreUnique(AlbumTracks.Select(track => track.SongId))
            && AreUnique(Genres.Select(genre => genre.Id))
            && AreUnique(SongGenres.Select(relation => relation.Id))
            && Albums.All(album => !string.IsNullOrWhiteSpace(album.Title))
            && Genres.All(genre => !string.IsNullOrWhiteSpace(genre.Name))
            && songs.All(song => !string.IsNullOrWhiteSpace(song.Title) && song.Duration.TotalSeconds > 0)
            && Artists.All(artist => !string.IsNullOrWhiteSpace(artist.Name));
    }

    private static bool AreUnique(IEnumerable<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        return ids.All(id => id != Guid.Empty && seen.Add(id));
    }
}
