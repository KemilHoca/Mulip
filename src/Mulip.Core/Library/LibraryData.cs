namespace Mulip.Core.Library;

/// <summary>Kütüphanenin tamamı. Değişmezdir: her işlem yeni bir kopya üretir, eski durum bozulmaz.</summary>
public sealed record LibraryData
{
    public static LibraryData Empty { get; } = new() { Artists = [Artist.Unknown] };

    public IReadOnlyList<Song> Songs { get; init; } = [];

    public IReadOnlyList<Artist> Artists { get; init; } = [];

    public IReadOnlyList<SongArtistRelation> SongArtists { get; init; } = [];

    public IReadOnlyList<TrashedSong> Trash { get; init; } = [];

    public IReadOnlyList<Tombstone> Tombstones { get; init; } = [];

    /// <summary>
    /// Tahmin yürütmeden düzeltilemeyecek durumları arar: yinelenen UUID, boş ad veya bir şarkıda
    /// birden çok birincil sanatçı. Kopuk sanatçı bağı güvenle onarılabildiği için burada hata sayılmaz.
    /// </summary>
    public bool IsConsistent()
    {
        var songs = Songs.Concat(Trash.Select(item => item.Song)).ToList();
        var relations = SongArtists.Concat(Trash.SelectMany(item => item.Artists)).ToList();

        return AreUnique(songs.Select(song => song.Id))
            && AreUnique(Artists.Select(artist => artist.Id))
            && AreUnique(relations.Select(relation => relation.Id))
            && AreUnique(relations.Where(relation => relation.Role == ArtistRole.Primary).Select(relation => relation.SongId))
            && songs.All(song => !string.IsNullOrWhiteSpace(song.Title) && song.Duration.TotalSeconds > 0)
            && Artists.All(artist => !string.IsNullOrWhiteSpace(artist.Name));
    }

    private static bool AreUnique(IEnumerable<Guid> ids)
    {
        var seen = new HashSet<Guid>();
        return ids.All(id => id != Guid.Empty && seen.Add(id));
    }
}
