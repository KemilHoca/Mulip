using System.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Playback;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Smart Mix'in her etkeni tek tek; rastgelelik sabit tohumla.</summary>
[Collection(TimedTests.Name)]
public sealed class SmartMixTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Jazz = Genre("Caz");
    private static readonly Guid Blues = Genre("Blues");
    private static readonly Guid Metal = Genre("Metal");
    private static readonly Guid Trap = Genre("Trap");

    private readonly List<Song> _songs = [];
    private readonly List<SongGenre> _genres = [];
    private readonly List<Artist> _artists = [Artist.Unknown];
    private readonly List<SongArtistRelation> _relations = [];
    private readonly List<Favorite> _favorites = [];
    private readonly List<ListeningEvent> _events = [];
    private MixSettings _settings = MixSettings.Default with { DiscoveryPercent = 0 };

    [Fact]
    public void Genre_map_is_symmetric_and_knows_every_built_in_genre()
    {
        Assert.Equal(GenreMap.Between(Jazz, Blues), GenreMap.Between(Blues, Jazz));
        Assert.Equal((1, 0), (GenreMap.Between(Jazz, Jazz), GenreMap.Between(Jazz, Trap)));
        Assert.All(GenreCatalog.All, genre => Assert.Contains(GenreCatalog.All, other => other.Id != genre.Id && GenreMap.Between(genre.Id, other.Id) > 0));
    }

    [Fact]
    public void Loved_genre_comes_first_then_related_and_unrelated_last()
    {
        var (metal, blues, jazz) = (Song(Metal), Song(Blues), Song(Jazz));
        Listen(Song(Jazz), times: 5);
        var order = Order(metal, blues, jazz);
        Assert.Equal([jazz, blues, metal], order.Select(choice => choice.SongId));
        Assert.Equal((MixReasonKind.LovedGenre, Jazz), (order[0].Reason.Kind, order[0].Reason.SubjectId));
        Assert.Equal((MixReasonKind.RelatedGenre, Jazz), (order[1].Reason.Kind, order[1].Reason.SubjectId));
    }

    [Fact]
    public void New_habits_weigh_more_but_old_ones_are_not_forgotten()
    {
        Listen(Song(Metal), times: 6, daysAgo: 400);
        Listen(Song(Jazz), times: 3, daysAgo: 1);
        Assert.Equal([Jazz, Metal], Profile().LovedGenres);
    }

    [Fact]
    public void Excluded_genre_is_never_offered_even_if_it_is_loved()
    {
        var (jazz, both, blues) = (Song(Jazz), Song(Jazz, Blues), Song(Blues));
        Listen(Song(Jazz), times: 9);
        _settings = _settings with { Excluded = [new(Jazz, Now)] };
        Assert.Equal([blues], Order(jazz, both, blues).Select(choice => choice.SongId));
        Assert.DoesNotContain(Profile().Discover([jazz, both, blues], 10), choice => choice.SongId != blues);
    }

    [Fact]
    public void Manual_link_wins_over_the_map_and_learning()
    {
        // Caz ile Trap hep birlikte dinlenir: yakınlık öğrenilir.
        for (var i = 0; i < 10; i++)
        {
            ListenAt(Song(Jazz), Now.AddDays(-1).AddMinutes(i * 10));
            ListenAt(Song(Trap), Now.AddDays(-1).AddMinutes((i * 10) + 5));
        }

        Assert.InRange(Profile().Similarity(Jazz, Trap), 0.1, 0.4);
        _settings = _settings with { Links = [new(Guid.NewGuid(), Trap, Jazz, 0, Now), new(Guid.NewGuid(), Jazz, Metal, 0.9, Now)] };
        Assert.Equal((0, 0.9), (Profile().Similarity(Jazz, Trap), Profile().Similarity(Metal, Jazz)));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 0.1)]
    [InlineData(5, 0.3)]
    [InlineData(50, 0.5)]
    public void Skips_lower_the_score_slowly_and_never_block(int skips, double penalty) => Assert.Equal(penalty, MixProfile.SkipPenalty(skips), 5);

    [Fact]
    public void Often_skipped_song_moves_back_but_stays_and_a_full_listen_forgives()
    {
        var (skipped, other) = (Song(Jazz), Song(Jazz));
        Listen(Song(Jazz), times: 3);
        for (var i = 0; i < 8; i++)
        {
            _events.Add(Event(skipped, Now.AddDays(-2).AddMinutes(i), seconds: 5, ListeningEnd.Skipped));
        }

        Assert.Equal([other, skipped], Order(skipped, other).Select(choice => choice.SongId));
        _events.Add(Event(skipped, Now.AddDays(-1), 180, ListeningEnd.Finished));
        Assert.Equal(0, Profile().Order([skipped], null, new Random(1)).Count(choice => choice.SongId == other));
    }

    [Fact]
    public void Same_artist_is_spread_out_but_not_forbidden()
    {
        var (first, second) = (Artist_(), Artist_());
        Guid[] songs = [Song(first, Jazz), Song(first, Jazz), Song(first, Jazz), Song(second, Jazz), Song(second, Jazz), Song(second, Jazz)];
        Listen(Song(Jazz), times: 3);
        var artists = Order(songs).Select(choice => _relations.First(relation => relation.SongId == choice.SongId).ArtistId).ToList();
        Assert.All(artists.Zip(artists.Skip(1)), pair => Assert.NotEqual(pair.First, pair.Second));
        Assert.Equal(2, Order(songs[0], songs[1]).Count);
    }

    [Fact]
    public void Discovery_share_is_spread_through_the_queue()
    {
        var loved = Enumerable.Range(0, 20).Select(_ => Song(Artist_(), Jazz)).ToArray();
        foreach (var song in loved)
        {
            Listen(song, times: 3, daysAgo: 20);
        }

        var fresh = Enumerable.Range(0, 20).Select(_ => Song(Artist_(), Blues)).ToArray();
        _settings = _settings with { DiscoveryPercent = 25 };
        var firstTwenty = Order([.. loved, .. fresh]).Take(20).ToList();
        Assert.Equal(5, firstTwenty.Count(choice => choice.IsDiscovery));
        Assert.True(firstTwenty[3].IsDiscovery);
        Assert.Equal(40, Order([.. loved, .. fresh]).Select(choice => choice.SongId).Distinct().Count());
    }

    [Fact]
    public async Task Hidden_suggestion_returns_only_when_its_conditions_change()
    {
        var blues = Song(Blues);
        Listen(Song(Jazz), times: 5);
        var documents = new MemoryDocuments();
        var history = new ListeningHistory(documents);
        await history.ReplaceAllAsync(_events);
        using var library = new LibraryService(new MemoryLibraryRepository { Stored = new(LibraryLoadStatus.Loaded, Library()) }, new ManualClock { Now = Now });
        await library.LoadAsync(TestContext.Current.CancellationToken);
        var mix = new MixService(documents, history, library, new ManualClock { Now = Now }, new Random(1));
        await mix.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal([blues], mix.Profile.Discover([blues], 5).Select(choice => choice.SongId));
        Assert.True(await mix.HideAsync(blues));
        Assert.Empty(mix.Profile.Discover([blues], 5));
        await history.AddAsync(Event(_songs[1].Id, Now, 180, ListeningEnd.Finished));
        Assert.Empty(mix.Profile.Discover([blues], 5));

        // Şarkı bir kez dinlendi: koşul değişti.
        await history.AddAsync(Event(blues, Now, 180, ListeningEnd.Finished));
        Assert.Single(mix.Profile.Discover([blues], 5));

        documents.FailsToSave = true;
        Assert.False(await mix.SetDiscoveryAsync(40));
        Assert.Equal(MixSettings.DefaultDiscovery, mix.Settings.DiscoveryPercent);
        documents.FailsToSave = false;
        await mix.SetLinkAsync(Jazz, Metal, 2);
        await mix.SetLinkAsync(Metal, Jazz, 0.4);
        Assert.Equal(0.4, Assert.Single(mix.Settings.Links).Strength);
        var reopened = new MixService(documents, history, library, new ManualClock { Now = Now }, new Random(1));
        await reopened.LoadAsync(TestContext.Current.CancellationToken);
        Assert.Equal((1, 1), (reopened.Settings.Links.Count, reopened.Settings.Hidden.Count));
        await reopened.SetDiscoveryAsync(40);
        var before = reopened.Settings;
        await reopened.ResetAsync();
        Assert.Equal((0, 1), (reopened.Settings.Links.Count, reopened.Settings.Hidden.Count));

        // Sıfırlamayı geri almak, arada yapılan değişiklikleri silmez.
        await reopened.SetExcludedAsync(Metal, true);
        await reopened.UnhideAsync(blues);
        Assert.True(await reopened.UndoResetAsync(before));
        Assert.Equal((0.4, 40), (Assert.Single(reopened.Settings.Links).Strength, reopened.Settings.DiscoveryPercent));
        Assert.Equal(Metal, Assert.Single(reopened.Settings.Excluded).GenreId);
        Assert.Empty(reopened.Settings.Hidden);
    }

    [Fact]
    public void Manual_items_keep_their_place_and_excluded_ones_return_when_turned_off()
    {
        var songs = Enumerable.Range(0, 7).Select(_ => Guid.NewGuid()).ToArray();
        var added = Guid.NewGuid();
        var queue = PlaybackQueue.Empty.Start(songs, 0, new Random(1));
        queue = queue.MoveTo(queue.Items[1].Id).PlayNext(added);
        queue = queue.Move(queue.Items[6].Id, 4);
        var moved = queue.Items[4].SongId;

        // Dizici ters çevirir ve son şarkıyı dışlar.
        var smart = queue.SetSmart((items, previous) => [.. items.Where(id => id != songs[6]).Reverse()]);
        Assert.Equal((songs[0], songs[1], added, moved), (smart.Items[0].SongId, smart.Items[1].SongId, smart.Items[2].SongId, smart.Items[4].SongId));
        Assert.Equal(ShuffleMode.Smart, smart.Mode);
        Assert.Equal([songs[6]], smart.Held.Select(item => item.SongId));
        Assert.True(smart.IsConsistent());
        Assert.Equal(7, smart.Items.Select(item => item.SongId).Distinct().Count());

        var off = smart.SetShuffle(false, new Random(1));
        Assert.Equal(queue.OriginalOrder, off.Items.Select(item => item.Id));
        Assert.Empty(off.Held);
        Assert.True(off.IsConsistent());

        // Çalan şarkının ikinci kopyası kaybolmaz.
        var twice = queue.Append(songs[1]) with { };
        Assert.Equal(2, twice.SetSmart((items, _) => [.. items]).Items.Count(item => item.SongId == songs[1]));
    }

    [Fact]
    public void Ten_thousand_songs_are_ordered_quickly()
    {
        var artists = Enumerable.Range(0, 300).Select(_ => Artist_()).ToArray();
        var genres = GenreCatalog.All.Select(genre => genre.Id).ToArray();
        for (var i = 0; i < 10_000; i++)
        {
            Song(artists[i % 300], genres[i % 48], genres[(i + 7) % 48]);
        }

        for (var i = 0; i < 20_000; i++)
        {
            _events.Add(Event(_songs[i % 4000].Id, Now.AddMinutes(-i * 10), 120, ListeningEnd.Finished));
        }

        _events.Reverse();
        var watch = Stopwatch.StartNew();
        Assert.Equal(10_000, Profile().Order(_songs.Select(song => song.Id), null, new Random(1)).Count);
        Assert.True(watch.ElapsedMilliseconds < TimedTests.Limit(3000), $"{watch.ElapsedMilliseconds} ms");
    }

    private static Guid Genre(string name) => GenreCatalog.All.Single(genre => genre.Name == name).Id;

    private static ListeningEvent Event(Guid song, DateTimeOffset start, double seconds, ListeningEnd end) =>
        ListeningHistoryTests.Create(start, seconds, song) with { End = end };

    private Guid Artist_()
    {
        var artist = new Artist { Id = Guid.NewGuid(), Name = $"Sanatçı {_artists.Count}", LastModifiedAt = Now };
        _artists.Add(artist);
        return artist.Id;
    }

    private Guid Song(params Guid[] genres) => Song(Artist.Unknown.Id, genres);

    private Guid Song(Guid artist, params Guid[] genres)
    {
        // İlk değer tür ise sanatçı verilmemiştir.
        if (GenreCatalog.Contains(artist))
        {
            (artist, genres) = (Artist.Unknown.Id, [artist, .. genres]);
        }

        var song = new Song { Id = Guid.NewGuid(), Title = $"Şarkı {_songs.Count}", Duration = new(180), AddedAt = Now, LastModifiedAt = Now };
        _songs.Add(song);
        _relations.Add(SongArtistRelation.CreatePrimary(song.Id, artist, Now));
        _genres.AddRange(genres.Select(genre => new SongGenre { Id = Guid.NewGuid(), SongId = song.Id, GenreId = genre, LastModifiedAt = Now }));
        return song.Id;
    }

    private void Listen(Guid song, int times, double daysAgo = 10)
    {
        for (var i = 0; i < times; i++)
        {
            ListenAt(song, Now.AddDays(-daysAgo).AddHours(i));
        }
    }

    private void ListenAt(Guid song, DateTimeOffset start) => _events.Add(Event(song, start, 180, ListeningEnd.Finished));

    private LibraryData Library() => LibraryData.Empty with
    {
        Songs = [.. _songs], SongGenres = [.. _genres], Artists = [.. _artists], SongArtists = [.. _relations], Favorites = [.. _favorites],
    };

    private MixProfile Profile() => new(Library(), _events, _settings, Now);

    private IReadOnlyList<MixChoice> Order(params Guid[] songs) => Profile().Order(songs, null, new Random(1));
}
