using Mulip.Core.Library;

namespace Mulip.Application.Library;

public sealed record SongSummary(Song Song, Artist Artist);

public sealed record ArtistSummary(Artist Artist, int SongCount);

/// <param name="Title">Şarkı adında aranan metin; boşsa bütün şarkılar.</param>
/// <param name="ArtistId">Yalnız bu sanatçının şarkıları; boşsa bütün sanatçılar.</param>
public sealed record SongQuery(string? Title = null, Guid? ArtistId = null);

/// <summary>Kütüphaneyi değiştirmeyen okuma işlemleri.</summary>
public static class LibraryQueries
{
    /// <summary>
    /// Aramada önce tam eşleşen, sonra baştan eşleşen, sonra içinde geçen adlar gelir.
    /// Bunların içinde ve arama yokken en yeni eklenen şarkı üsttedir.
    /// </summary>
    public static IReadOnlyList<SongSummary> FindSongs(LibraryData library, SongQuery query)
    {
        var artists = PrimaryArtists(library);
        var searched = SearchText.Fold(query.Title ?? "");

        return [.. library.Songs
            .Select(song => (Summary: new SongSummary(song, artists[song.Id]), Rank: Rank(song.Title, searched)))
            .Where(match => match.Rank is not null)
            .Where(match => query.ArtistId is null || match.Summary.Artist.Id == query.ArtistId)
            .OrderBy(match => match.Rank)
            .ThenByDescending(match => match.Summary.Song.AddedAt)
            .Select(match => match.Summary)];
    }

    public static SongSummary? FindSong(LibraryData library, Guid songId) =>
        library.Songs.FirstOrDefault(song => song.Id == songId) is { } song
            ? new SongSummary(song, PrimaryArtists(library)[songId])
            : null;

    public static IReadOnlyList<ArtistSummary> ArtistsWithSongs(LibraryData library) =>
        [.. PrimaryArtists(library).Values
            .GroupBy(artist => artist.Id)
            .Select(group => new ArtistSummary(group.First(), group.Count()))
            .OrderBy(summary => summary.Artist.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>Boş ad ve "Unknown Artist" her zaman korumalı profili bulur.</summary>
    public static IReadOnlyList<Artist> FindArtistsByName(LibraryData library, string? name)
    {
        var searched = (name ?? "").Trim();
        if (searched.Length == 0 || IsSameName(searched, Artist.Unknown.Name))
        {
            return [Artist.Unknown];
        }

        return [.. library.Artists.Where(artist => IsSameName(artist.Name, searched))];
    }

    /// <summary>Çöpteki şarkının sanatçısı; profil artık yoksa Unknown Artist.</summary>
    public static Artist ArtistOf(LibraryData library, TrashedSong trashed)
    {
        var artistId = trashed.Artists.FirstOrDefault(relation => relation.Role == ArtistRole.Primary)?.ArtistId;
        return library.Artists.FirstOrDefault(artist => artist.Id == artistId) ?? Artist.Unknown;
    }

    private static bool IsSameName(string left, string right) =>
        string.Equals(left.Trim(), right, StringComparison.OrdinalIgnoreCase);

    private static int? Rank(string title, string searched)
    {
        if (searched.Length == 0)
        {
            return 0;
        }

        var folded = SearchText.Fold(title);
        return folded == searched ? 0
            : folded.StartsWith(searched, StringComparison.Ordinal) ? 1
            : folded.Contains(searched, StringComparison.Ordinal) ? 2
            : null;
    }

    private static Dictionary<Guid, Artist> PrimaryArtists(LibraryData library)
    {
        var artists = library.Artists.ToDictionary(artist => artist.Id);
        return library.SongArtists
            .Where(relation => relation.Role == ArtistRole.Primary)
            .ToDictionary(relation => relation.SongId, relation => artists[relation.ArtistId]);
    }
}
