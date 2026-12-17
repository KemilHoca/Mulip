using System.Runtime.CompilerServices;
using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.Application.Search;

public enum SearchKind
{
    Song,
    Artist,
    Album,
    Playlist,
    Lyrics,
}

/// <param name="Line">Eşleşen söz satırı.</param>
public sealed record LyricsMatch(Guid SongId, string Line);

public sealed record SearchResults
{
    public static SearchResults Empty { get; } = new();

    public IReadOnlyList<Guid> Songs { get; init; } = [];

    public IReadOnlyList<Guid> Artists { get; init; } = [];

    public IReadOnlyList<Guid> Albums { get; init; } = [];

    public IReadOnlyList<Guid> Playlists { get; init; } = [];

    public IReadOnlyList<LyricsMatch> Lyrics { get; init; } = [];

    public int CountOf(SearchKind kind) => kind switch
    {
        SearchKind.Song => Songs.Count,
        SearchKind.Artist => Artists.Count,
        SearchKind.Album => Albums.Count,
        SearchKind.Playlist => Playlists.Count,
        _ => Lyrics.Count,
    };

    public int Total => Enum.GetValues<SearchKind>().Sum(CountOf);
}

/// <summary>Tek kutudan bütün kütüphanede arama (Belge 01 §13).</summary>
public static class GlobalSearch
{
    /// <summary>Katlanmış adlar; aynı kütüphane sürümünde her tuşta yeniden hesaplanmaz.</summary>
    private static readonly ConditionalWeakTable<LibraryData, Names> Cache = [];

    /// <summary>
    /// Sıra: tam eşleşme, baştan, kelime başından, içinde geçen; eşitlikte ada göre. Şarkılarda önce adı eşleşenler,
    /// sonra eşleşen sanatçının (birincil veya konuk), albümün ve türün şarkıları gelir. Albümlerde de eşleşen
    /// sanatçının albümleri eklenir. Söz araması en az iki kelime ister ve zaten bulunan şarkıyı yinelemez.
    /// </summary>
    public static SearchResults Find(
        LibraryData library, string? text, IReadOnlyDictionary<Guid, IReadOnlyList<(string Line, string Folded)>> lyrics,
        CancellationToken cancellationToken = default)
    {
        var searched = string.Join(' ', SearchText.Fold(text ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (searched.Length == 0)
        {
            return SearchResults.Empty;
        }

        var names = Cache.GetValue(library, static data => new Names(data));
        var index = LibraryIndex.Of(library);
        var artists = Match(names.Artists, searched, cancellationToken);
        var albums = Match(names.Albums, searched, cancellationToken);
        var genres = Match(names.Genres, searched, cancellationToken);

        // Adı eşleşen şarkılar başta; ardından ilişkili şarkılar, her grup kendi içinde ada göre.
        var songs = Match(names.Songs, searched, cancellationToken).ToList();
        var found = songs.ToHashSet();
        AddSongs(artists.SelectMany(artist => index.SongsOfArtist(artist)));
        AddSongs(albums.SelectMany(album => index.TracksOfAlbum(album).Select(track => index.Songs[track.SongId])));
        AddSongs(library.SongGenres.Where(relation => genres.Contains(relation.GenreId)).Select(relation => index.Songs[relation.SongId]));

        // Sanatçının albümleri, adı eşleşen albümlerin arkasından.
        var artistIds = artists.ToHashSet();
        var relatedAlbums = library.Albums
            .Where(album => !albums.Contains(album.Id) && index.ArtistsOfAlbum(album.Id).Any(artist => artistIds.Contains(artist.Id)))
            .OrderBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(album => album.Id);

        return new SearchResults
        {
            Songs = songs,
            Artists = artists,
            Albums = [.. albums, .. relatedAlbums],
            Playlists = Match(names.Playlists, searched, cancellationToken),
            Lyrics = searched.Contains(' ') ? MatchLyrics(library, searched, lyrics, found, cancellationToken) : [],
        };

        void AddSongs(IEnumerable<Song> related)
        {
            foreach (var song in related.OrderBy(song => song.Title, StringComparer.CurrentCultureIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (found.Add(song.Id))
                {
                    songs.Add(song.Id);
                }
            }
        }
    }

    private static IReadOnlyList<Guid> Match(
        IReadOnlyList<(Guid Id, string Name, string Folded)> items, string searched, CancellationToken cancellationToken)
    {
        var matches = new List<(Guid Id, string Name, int Rank)>();
        foreach (var (id, name, folded) in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var at = folded.IndexOf(searched, StringComparison.Ordinal);
            if (at >= 0)
            {
                matches.Add((id, name, folded.Length == searched.Length ? 0 : at == 0 ? 1 : char.IsLetterOrDigit(folded[at - 1]) ? 3 : 2));
            }
        }

        return [.. matches.OrderBy(match => match.Rank).ThenBy(match => match.Name, StringComparer.CurrentCultureIgnoreCase).Select(match => match.Id)];
    }

    private static List<LyricsMatch> MatchLyrics(
        LibraryData library, string searched, IReadOnlyDictionary<Guid, IReadOnlyList<(string Line, string Folded)>> lyrics,
        HashSet<Guid> found, CancellationToken cancellationToken)
    {
        var matches = new List<LyricsMatch>();
        foreach (var version in library.Lyrics.OrderByDescending(version => version.IsActive).ThenBy(version => version.Order))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!found.Contains(version.SongId) && lyrics.TryGetValue(version.TextId, out var lines)
                && lines.FirstOrDefault(line => line.Folded.Contains(searched, StringComparison.Ordinal)) is { Line: { } match })
            {
                found.Add(version.SongId);
                matches.Add(new LyricsMatch(version.SongId, match));
            }
        }

        return matches;
    }

    private sealed class Names(LibraryData library)
    {
        public IReadOnlyList<(Guid Id, string Name, string Folded)> Songs { get; } =
            [.. library.Songs.Select(song => (song.Id, song.Title, SearchText.Fold(song.Title)))];

        public IReadOnlyList<(Guid Id, string Name, string Folded)> Artists { get; } =
            [.. library.Artists.Where(artist => artist.Id != Artist.Unknown.Id).Select(artist => (artist.Id, artist.Name, SearchText.Fold(artist.Name)))];

        public IReadOnlyList<(Guid Id, string Name, string Folded)> Albums { get; } =
            [.. library.Albums.Select(album => (album.Id, album.Title, SearchText.Fold(album.Title)))];

        /// <summary>Tür iki dilde aranır; İngilizce adı varsa ayrı satır olur.</summary>
        public IReadOnlyList<(Guid Id, string Name, string Folded)> Genres { get; } =
        [
            .. library.Genres.SelectMany(genre => new[] { genre.Name, genre.EnglishName }
                .OfType<string>()
                .Where(name => name.Length > 0)
                .Select(name => (genre.Id, name, SearchText.Fold(name)))),
        ];

        public IReadOnlyList<(Guid Id, string Name, string Folded)> Playlists { get; } =
            [.. library.Playlists.Select(playlist => (playlist.Id, playlist.Name, SearchText.Fold(playlist.Name)))];
    }
}
