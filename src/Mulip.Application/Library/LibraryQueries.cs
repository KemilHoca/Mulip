using Mulip.Core.Library;

namespace Mulip.Application.Library;

public sealed record SongSummary(Song Song, Artist Artist);

public sealed record ArtistSummary(Artist Artist, int SongCount);

public enum AlbumMembership
{
    All,
    InAlbum,
    Single,
}

public enum DurationRange
{
    All,

    /// <summary>3 dakikadan kısa.</summary>
    Short,

    /// <summary>3–6 dakika.</summary>
    Medium,

    /// <summary>6 dakika ve üzeri.</summary>
    Long,
}

/// <summary>Birlikte uygulanan filtreler; boş bırakılan alan hiçbir şeyi elemez.</summary>
/// <param name="Title">Aranan metin: şarkı adında, sonra sanatçı, konuk sanatçı ve albüm adında aranır.</param>
/// <param name="ArtistId">Yalnız bu sanatçının birincil olduğu şarkılar.</param>
public sealed record SongQuery(string? Title = null, Guid? ArtistId = null)
{
    public Guid? AlbumId { get; init; }

    public Guid? GenreId { get; init; }

    public bool OnlyFavorites { get; init; }

    public DateTimeOffset? AddedAfter { get; init; }

    public DurationRange Duration { get; init; }

    public AlbumMembership Membership { get; init; }
}

/// <summary>Kütüphaneyi değiştirmeyen okuma işlemleri.</summary>
public static class LibraryQueries
{
    private const int ShortSeconds = 3 * 60;
    private const int LongSeconds = 6 * 60;

    private static readonly Dictionary<string, string> OtherGenreNames =
        GenreCatalog.Synonyms.ToDictionary(pair => GenreKey(pair.OtherName), pair => pair.Name);

    /// <summary>
    /// Aramada önce adı tam eşleşen, sonra baştan eşleşen, sonra adında geçen şarkılar gelir; en sonda adı değil
    /// sanatçısı, konuk sanatçısı veya albümü eşleşen şarkılar. Bunların içinde ve arama yokken seçilen sıra geçerlidir.
    /// Varsayılan, en yeni eklenen şarkının üstte olmasıdır.
    /// </summary>
    public static IReadOnlyList<SongSummary> FindSongs(
        LibraryData library, SongQuery query, SongSort sort = SongSort.Added, bool isReversed = false,
        Func<Guid, int>? playsOf = null)
    {
        var index = LibraryIndex.Of(library);
        var searched = SearchText.Fold(query.Title ?? "");
        var matches = library.Songs.Where(song => Matches(index, query, song))
            .Select(song => (Song: song, Rank: SearchRank(index, song, searched)))
            .Where(match => match.Rank is not null)
            .ToDictionary(match => match.Song.Id, match => match.Rank!.Value);

        return [.. Sort(index, library.Songs.Where(song => matches.ContainsKey(song.Id)), sort, isReversed, playsOf)
            .OrderBy(song => matches[song.Id])
            .Select(song => new SongSummary(song, index.PrimaryArtistOf(song.Id)))];
    }

    /// <summary>Eşit kalan şarkılarda en yeni eklenen üsttedir.</summary>
    /// <param name="playsOf">Dinlenme sayısı; yalnız ona göre sıralarken gerekir.</param>
    public static IEnumerable<Song> Sort(
        LibraryIndex index, IEnumerable<Song> songs, SongSort sort, bool isReversed, Func<Guid, int>? playsOf = null)
    {
        var newest = songs.OrderByDescending(song => song.AddedAt);
        var sorted = sort switch
        {
            SongSort.Title => newest.OrderBy(song => song.Title, StringComparer.CurrentCultureIgnoreCase),
            SongSort.Artist => newest.OrderBy(song => index.PrimaryArtistOf(song.Id).Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(song => index.AlbumOf(song.Id)?.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(song => TrackKey(index, song)),
            SongSort.Album => newest.OrderBy(song => index.AlbumOf(song.Id) is null)
                .ThenBy(song => index.AlbumOf(song.Id)?.Title, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(song => index.AlbumOf(song.Id)?.Id)
                .ThenBy(song => TrackKey(index, song)),
            SongSort.Duration => newest.OrderBy(song => song.Duration),
            SongSort.ReleaseDate => newest.OrderBy(song => song.ReleaseDate is null).ThenByDescending(song => song.ReleaseDate),
            SongSort.Plays => newest.OrderByDescending(song => playsOf?.Invoke(song.Id) ?? 0),

            // Özel sırası olmayan (sonradan eklenen) şarkılar en üsttedir.
            SongSort.Custom => newest.OrderBy(song => index.OrderOf(LibraryEntity.Song, song.Id) ?? int.MinValue),
            _ => newest,
        };
        return isReversed ? sorted.Reverse() : sorted;
    }

    public static SongSummary? FindSong(LibraryData library, Guid songId)
    {
        var index = LibraryIndex.Of(library);
        return index.Songs.TryGetValue(songId, out var song) ? new SongSummary(song, index.PrimaryArtistOf(songId)) : null;
    }

    /// <summary>Birincil sanatçısı olduğu şarkı sayısıyla, ada göre sıralı.</summary>
    public static IReadOnlyList<ArtistSummary> ArtistsWithSongs(LibraryData library)
    {
        var index = LibraryIndex.Of(library);
        return
        [
            .. library.Songs.GroupBy(song => index.PrimaryArtistOf(song.Id).Id)
                .Select(group => new ArtistSummary(index.Artists[group.Key], group.Count()))
                .OrderBy(summary => summary.Artist.Name, StringComparer.CurrentCultureIgnoreCase),
        ];
    }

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

    /// <summary>Türü Türkçe veya İngilizce adıyla bulur; <c>hip-hop</c> ile <c>Hip Hop</c> aynıdır.</summary>
    public static Genre? FindGenre(IEnumerable<Genre> genres, string name)
    {
        var searched = GenreKey(name);
        return searched.Length == 0
            ? null
            : genres.FirstOrDefault(genre => GenreKey(genre.Name) == searched || GenreKey(genre.EnglishName ?? "") == searched);
    }

    /// <summary>
    /// Müzik dosyasındaki tür adını kütüphanedeki türe bağlar. Aynı adlı tür yoksa yerleşik türlerin başka adlarına da bakılır:
    /// <c>Hip-Hop/Rap</c> Hip Hop, <c>Soundtracks</c> Film Müziği olur. Kullanıcının elle yazdığı ad böyle değiştirilmez.
    /// </summary>
    public static Genre? MatchGenre(IReadOnlyCollection<Genre> genres, string name) =>
        FindGenre(genres, name)
        ?? (OtherGenreNames.TryGetValue(GenreKey(name), out var builtIn) ? FindGenre(genres, builtIn) : null);

    /// <summary>Çöpteki şarkının sanatçısı; profil artık yoksa Unknown Artist.</summary>
    public static Artist ArtistOf(LibraryData library, TrashedSong trashed)
    {
        var artistId = trashed.Artists.FirstOrDefault(relation => relation.Role == ArtistRole.Primary)?.ArtistId;
        return library.Artists.FirstOrDefault(artist => artist.Id == artistId) ?? Artist.Unknown;
    }

    /// <summary>Adda aranan metin geçiyor mu? Boş arama her şeyle eşleşir.</summary>
    public static bool NameContains(string name, string? searched) =>
        SearchText.Fold(name).Contains(SearchText.Fold(searched ?? ""), StringComparison.Ordinal);

    private static bool Matches(LibraryIndex index, SongQuery query, Song song)
    {
        var seconds = song.Duration.TotalSeconds;
        return (query.ArtistId is null || index.PrimaryArtistOf(song.Id).Id == query.ArtistId)
            && (query.AlbumId is null || index.AlbumOf(song.Id)?.Id == query.AlbumId)
            && (query.GenreId is null || index.GenresOfSong(song.Id).Any(genre => genre.Id == query.GenreId))
            && (!query.OnlyFavorites || index.FavoriteOf(LibraryEntity.Song, song.Id) is not null)
            && (query.AddedAfter is null || song.AddedAt >= query.AddedAfter)
            && (query.Duration switch
            {
                DurationRange.Short => seconds < ShortSeconds,
                DurationRange.Medium => seconds is >= ShortSeconds and < LongSeconds,
                DurationRange.Long => seconds >= LongSeconds,
                _ => true,
            })
            && (query.Membership switch
            {
                AlbumMembership.InAlbum => index.Tracks.ContainsKey(song.Id),
                AlbumMembership.Single => !index.Tracks.ContainsKey(song.Id),
                _ => true,
            });
    }

    private static (int Disc, int Track) TrackKey(LibraryIndex index, Song song) =>
        index.Tracks.TryGetValue(song.Id, out var track) ? (track.DiscNumber, track.TrackNumber) : (0, 0);

    private static string GenreKey(string name) => string.Concat(SearchText.Fold(name).Where(char.IsLetterOrDigit));

    private static bool IsSameName(string left, string right) =>
        string.Equals(left.Trim(), right, StringComparison.OrdinalIgnoreCase);

    /// <summary>Şarkı adındaki eşleşme 0–2; ad değil de sanatçı veya albüm eşleşiyorsa 3; hiçbiri değilse boş.</summary>
    private static int? SearchRank(LibraryIndex index, Song song, string searched)
    {
        if (Rank(song.Title, searched) is { } rank)
        {
            return rank;
        }

        var related = index.GuestsOf(song.Id).Prepend(index.PrimaryArtistOf(song.Id))
            .Where(artist => artist.Id != Artist.Unknown.Id)
            .Select(artist => artist.Name)
            .Append(index.AlbumOf(song.Id)?.Title ?? "");
        return related.Any(name => name.Length > 0 && Rank(name, searched) is not null) ? 3 : null;
    }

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
}
