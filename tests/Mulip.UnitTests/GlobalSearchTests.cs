using System.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Search;
using Mulip.Core.Library;

namespace Mulip.UnitTests;

[Collection(TimedTests.Name)]
public sealed class GlobalSearchTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;
    private static readonly Dictionary<Guid, IReadOnlyList<(string, string)>> NoLyrics = [];

    [Theory]
    [InlineData("sarki", "Şarkı|Şarkı Gibi|Gece Şarkısı|Başşarkı")]
    [InlineData("ŞARKI", "Şarkı|Şarkı Gibi|Gece Şarkısı|Başşarkı")]
    [InlineData("gece  sarki", "Gece Şarkısı")]
    [InlineData("cagri", "Çağrı")]
    [InlineData("yok", "")]
    [InlineData("  ", "")]
    public void Songs_are_ranked_exact_prefix_word_then_contains(string text, string expected)
    {
        var library = Songs("Gece Şarkısı", "Başşarkı", "Şarkı Gibi", "Çağrı", "Şarkı");
        var titles = LibraryIndex.Of(library).Songs;
        Assert.Equal(expected, string.Join('|', Find(library, text, NoLyrics).Songs.Select(id => titles[id].Title)));
    }

    [Fact]
    public void Every_kind_is_found_and_lyrics_need_two_words()
    {
        var library = Songs("Deniz", "Gemi") with
        {
            Artists = [Artist.Unknown, new Artist { Id = Guid.NewGuid(), Name = "Deniz Feneri", LastModifiedAt = Now }],
            Albums = [new Album { Id = Guid.NewGuid(), Title = "Mavi Deniz", LastModifiedAt = Now }],
            Playlists = [new Playlist { Id = Guid.NewGuid(), Name = "Deniz Kenarı", CreatedAt = Now, LastModifiedAt = Now }],
        };
        var (sea, ship) = (library.Songs[0].Id, library.Songs[1].Id);
        library = library with { Lyrics = [Lyrics(sea, 0), Lyrics(ship, 0), Lyrics(ship, 1)] };
        var lines = library.Lyrics.ToDictionary(version => version.TextId,
            IReadOnlyList<(string, string)> (_) => [("Bir gün", "bir gun"), ("Deniz çağırır beni", "deniz cagirir beni")]);

        var results = Find(library, "deniz", lines);
        Assert.Equal((1, 1, 1, 1, 0), (results.Songs.Count, results.Artists.Count, results.Albums.Count, results.Playlists.Count, results.Lyrics.Count));

        // Aynı şarkının iki sürümü tek sonuçtur.
        var match = Find(library, "DENİZ ÇAĞIRIR", lines).Lyrics;
        Assert.Equal([new LyricsMatch(sea, "Deniz çağırır beni"), new LyricsMatch(ship, "Deniz çağırır beni")], match);
        Assert.Equal(0, Find(library, "unknown", lines).Total);
    }

    [Fact]
    public void Artist_album_and_genre_bring_their_songs_after_title_matches()
    {
        var library = Songs("Rüzgâr", "Yağmur", "Kar", "Toprak", "Ateş");
        var (wind, rain, snow, soil, fire) = (library.Songs[0].Id, library.Songs[1].Id, library.Songs[2].Id, library.Songs[3].Id, library.Songs[4].Id);
        var (artist, guest) = (Guid.NewGuid(), Guid.NewGuid());
        var (album, other) = (Guid.NewGuid(), Guid.NewGuid());
        var genre = Guid.NewGuid();
        library = library with
        {
            Artists =
            [
                Artist.Unknown,
                new Artist { Id = artist, Name = "Rüzgâr Ekibi", LastModifiedAt = Now },
                new Artist { Id = guest, Name = "Konuk", LastModifiedAt = Now },
            ],
            SongArtists =
            [
                SongArtistRelation.CreatePrimary(rain, artist, Now),
                SongArtistRelation.CreatePrimary(snow, guest, Now),
                new SongArtistRelation { Id = Guid.NewGuid(), SongId = snow, ArtistId = artist, Role = ArtistRole.Guest, Order = 1, LastModifiedAt = Now },
            ],
            Albums = [new Album { Id = album, Title = "Mevsimler", LastModifiedAt = Now }, new Album { Id = other, Title = "Başka", LastModifiedAt = Now }],
            AlbumTracks = [Track(album, soil), Track(other, rain)],
            Genres = [new Genre { Id = genre, Name = "Halk Müziği", EnglishName = "Folk", LastModifiedAt = Now }],
            SongGenres = [new SongGenre { Id = Guid.NewGuid(), SongId = fire, GenreId = genre, LastModifiedAt = Now }],
        };

        // Adı eşleşen şarkı önce; sonra sanatçının birincil ve konuk olduğu şarkılar.
        var results = Find(library, "ruzgar", NoLyrics);
        Assert.Equal([wind, snow, rain], results.Songs);
        Assert.Equal([artist], results.Artists);
        Assert.Equal([other], results.Albums);

        Assert.Equal([soil], Find(library, "mevsim", NoLyrics).Songs);
        Assert.Equal([fire], Find(library, "folk", NoLyrics).Songs);
        Assert.Equal([fire], Find(library, "halk", NoLyrics).Songs);
    }

    [Fact]
    public void Library_search_box_also_matches_artist_and_album_after_titles()
    {
        var library = Songs("Deniz", "Gemi", "Liman");
        var (sea, ship, port) = (library.Songs[0].Id, library.Songs[1].Id, library.Songs[2].Id);
        var artist = Guid.NewGuid();
        var album = Guid.NewGuid();
        library = library with
        {
            Artists = [Artist.Unknown, new Artist { Id = artist, Name = "Denizciler", LastModifiedAt = Now }],
            SongArtists = [SongArtistRelation.CreatePrimary(ship, artist, Now)],
            Albums = [new Album { Id = album, Title = "Deniz Kıyısı", LastModifiedAt = Now }],
            AlbumTracks = [Track(album, port)],
        };

        var found = LibraryQueries.FindSongs(library, new SongQuery("deniz"), SongSort.Title, false).Select(song => song.Song.Id);
        Assert.Equal([sea, ship, port], found);
        Assert.Empty(LibraryQueries.FindSongs(library, new SongQuery("bilinmeyen"), SongSort.Title, false));
    }

    private static AlbumTrack Track(Guid album, Guid song) => new()
    {
        Id = Guid.NewGuid(), AlbumId = album, SongId = song, DiscNumber = 1, TrackNumber = 1, LastModifiedAt = Now,
    };

    [Fact]
    public void Ten_thousand_songs_are_searched_quickly()
    {
        var library = Songs([.. Enumerable.Range(0, 10_000).Select(i => $"Gecenin Şarkısı {i}")]);
        library = library with { Lyrics = [.. library.Songs.Select(song => Lyrics(song.Id, 0))] };
        IReadOnlyList<(string, string)> text = [.. Enumerable.Range(0, 40).Select(i => ($"Satır {i} uzun bir söz", $"satir {i} uzun bir soz"))];
        var lines = library.Lyrics.ToDictionary(version => version.TextId, _ => text);
        Find(library, "ısınma", lines);

        var watch = Stopwatch.StartNew();
        Assert.Equal(10_000, Find(library, "sarki", lines).Songs.Count);
        Assert.Equal(10_000, Find(library, "39 uzun", lines).Lyrics.Count);
        Assert.True(watch.ElapsedMilliseconds < TimedTests.Limit(1000), $"{watch.ElapsedMilliseconds} ms");
    }

    private static SearchResults Find(LibraryData library, string text, Dictionary<Guid, IReadOnlyList<(string, string)>> lyrics) =>
        GlobalSearch.Find(library, text, lyrics.ToDictionary(pair => pair.Key, pair => pair.Value), TestContext.Current.CancellationToken);

    private static LyricsVersion Lyrics(Guid song, int order) => new()
    {
        Id = Guid.NewGuid(), SongId = song, TextId = Guid.NewGuid(), Order = order, IsActive = order == 0, LastModifiedAt = Now,
    };

    private static LibraryData Songs(params string[] titles) => LibraryData.Empty with
    {
        Songs = [.. titles.Select(title => new Song { Id = Guid.NewGuid(), Title = title, Duration = new(60), AddedAt = Now, LastModifiedAt = Now })],
    };
}
