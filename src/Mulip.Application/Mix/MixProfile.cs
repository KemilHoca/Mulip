using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Mix;

public enum MixReasonKind
{
    LovedGenre,
    LovedArtist,
    Favorite,

    /// <summary>Uzun süredir çalınmayan favori.</summary>
    ForgottenFavorite,

    /// <summary>Sevilen türe yakın.</summary>
    RelatedGenre,
    NeverPlayed,

    /// <summary>Önceki şarkıyla uyumlu.</summary>
    GoodFlow,
}

/// <param name="SubjectId">Nedenin türü veya sanatçısı.</param>
public sealed record MixReason(MixReasonKind Kind, Guid? SubjectId = null);

public sealed record MixChoice(Guid SongId, MixReason Reason, bool IsDiscovery);

/// <summary>
/// Smart Mix'in puanlaması. Dinleme geçmişi, favoriler ve tür yakınlığından hesaplanır; rastgelelik yalnız eşit
/// şarkıları karıştırır. Ağırlıklar docs/Smart_Mix.md içinde anlatılır.
/// </summary>
public sealed class MixProfile
{
    /// <summary>Alışkanlığın etkisi bu sürede yarılanır; hiçbir zaman sıfırlanmaz.</summary>
    private const double HalfLifeDays = 60;
    private const double OldHabitShare = 0.1;
    private const int DetailedLength = 200;
    private const int SkipsBeforePenalty = 3;

    /// <summary>Ayrıntılı sıralamaya giren aday sayısı (her tür için). Genel puanı daha düşük olanlar zaten öne geçemez.</summary>
    private const int MaxCandidates = 1500;
    private static readonly TimeSpan SessionGap = TimeSpan.FromMinutes(30);

    private readonly LibraryIndex _index;
    private readonly MixSettings _settings;
    private readonly DateTimeOffset _now;
    private readonly Dictionary<Guid, double> _genreTaste;
    private readonly Dictionary<Guid, double> _artistTaste;
    private readonly Dictionary<Guid, SongFacts> _facts = [];
    private readonly Dictionary<(Guid, Guid), double> _learned;
    private readonly Dictionary<(Guid, Guid), double> _manual;
    private readonly HashSet<Guid> _excluded;
    private readonly Dictionary<(Guid, Guid), double> _similarity = [];
    private readonly Dictionary<Guid, double> _genreFit = [];

    public MixProfile(LibraryData library, IReadOnlyList<ListeningEvent> events, MixSettings settings, DateTimeOffset now)
    {
        _index = LibraryIndex.Of(library);
        _settings = settings;
        _now = now;
        _manual = settings.Links.ToDictionary(link => GenreMap.Key(link.GenreA, link.GenreB), link => link.Strength);
        _excluded = [.. settings.Excluded.Select(item => item.GenreId)];

        var genres = new Dictionary<Guid, double>();
        var artists = new Dictionary<Guid, double>();
        var together = new Dictionary<(Guid, Guid), double>();
        ListeningEvent? previous = null;
        foreach (var item in events)
        {
            if (!_index.Songs.ContainsKey(item.SongId))
            {
                continue;
            }

            var facts = _facts.GetValueOrDefault(item.SongId);
            if (!item.IsCounted())
            {
                if (item.End == ListeningEnd.Skipped)
                {
                    _facts[item.SongId] = facts with { Skips = facts.Skips + 1 };
                }

                continue;
            }

            // Sonuna kadar dinlenen şarkının eski atlamaları affedilir.
            _facts[item.SongId] = new SongFacts(facts.Plays + 1, item.End == ListeningEnd.Finished ? 0 : facts.Skips, item.StartedAt);
            var weight = OldHabitShare + ((1 - OldHabitShare) * Math.Pow(0.5, Math.Max(0, (now - item.StartedAt).TotalDays) / HalfLifeDays));
            var songGenres = GenresOf(item.SongId);
            foreach (var genre in songGenres)
            {
                Add(genres, genre, weight / songGenres.Count);
            }

            Add(artists, _index.PrimaryArtistOf(item.SongId).Id, weight);
            if (previous is not null && item.StartedAt - previous.EndedAt < SessionGap && previous.SongId != item.SongId)
            {
                foreach (var pair in GenresOf(previous.SongId).SelectMany(first => songGenres.Where(second => second != first).Select(second => GenreMap.Key(first, second))))
                {
                    Add(together, pair, weight);
                }
            }

            previous = item;
        }

        // Hiç dinleme yokken favorilerin türleri başlangıç zevki sayılır.
        if (genres.Count == 0)
        {
            foreach (var genre in library.Favorites.Where(favorite => favorite.Target == LibraryEntity.Song).SelectMany(favorite => GenresOf(favorite.TargetId)))
            {
                Add(genres, genre, 1);
            }
        }

        artists.Remove(Artist.Unknown.Id);
        _genreTaste = Normalize(genres);
        _artistTaste = Normalize(artists);
        _learned = together.ToDictionary(pair => pair.Key, pair => pair.Value / (pair.Value + 5));

        static void Add<TKey>(Dictionary<TKey, double> totals, TKey key, double value)
            where TKey : notnull => totals[key] = totals.GetValueOrDefault(key) + value;

        static Dictionary<Guid, double> Normalize(Dictionary<Guid, double> totals)
        {
            var max = totals.Values.DefaultIfEmpty(1).Max();
            return totals.ToDictionary(pair => pair.Key, pair => pair.Value / max);
        }
    }

    /// <summary>Öneri yapacak kadar bilgi var mı?</summary>
    public bool HasTaste => _genreTaste.Count > 0 || _artistTaste.Count > 0;

    /// <summary>En sevilen türler, çoktan aza.</summary>
    public IReadOnlyList<Guid> LovedGenres => [.. _genreTaste.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).Select(pair => pair.Key)];

    public bool IsExcluded(Guid songId) => GenresOf(songId).Any(_excluded.Contains);

    /// <summary>Kullanıcının bağı varsa yalnız o geçerlidir; yoksa yerleşik harita ve birlikte dinleme alışkanlığı.</summary>
    public double Similarity(Guid first, Guid second)
    {
        if (first == second)
        {
            return 1;
        }

        if (_similarity.TryGetValue((first, second), out var known))
        {
            return known;
        }

        var key = GenreMap.Key(first, second);
        return _similarity[(first, second)] = _manual.TryGetValue(key, out var chosen)
            ? chosen
            : Math.Min(1, GenreMap.Between(first, second) + (0.4 * _learned.GetValueOrDefault(key)));
    }

    /// <summary>
    /// Verilen şarkıları Smart Mix sırasına dizer. Dışlanan türler çıkar, hiçbir şarkı yinelenmez. Keşif payı araya
    /// eşit aralıkla dağılır.
    /// </summary>
    /// <param name="previous">Sıranın kendisinden sonra başlayacağı şarkı.</param>
    public IReadOnlyList<MixChoice> Order(IEnumerable<Guid> songs, Guid? previous, Random random, int limit = int.MaxValue)
    {
        var pool = songs.Distinct().Where(id => _index.Songs.ContainsKey(id) && id != previous && !IsExcluded(id))
            .Select(id => new Candidate(id, GenresOf(id), _index.PrimaryArtistOf(id).Id, StaticScore(id, random), IsDiscovery(id))).ToList();
        var rest = pool.GroupBy(item => item.IsDiscovery).SelectMany(group => group.OrderByDescending(item => item.Score).Skip(MaxCandidates)).ToHashSet();
        pool.RemoveAll(rest.Contains);
        var result = new List<MixChoice>();
        var recentArtists = new List<Guid>();
        var last = previous is { } start && _index.Songs.ContainsKey(start) ? GenresOf(start) : [];
        if (previous is { } first && _index.Songs.ContainsKey(first))
        {
            recentArtists.Add(_index.PrimaryArtistOf(first).Id);
        }

        var discovered = 0.0;
        while (pool.Count > 0 && result.Count < Math.Min(limit, DetailedLength))
        {
            discovered += _settings.DiscoveryPercent / 100.0;
            var wantsDiscovery = discovered >= 1;
            var best = Pick(pool, last, recentArtists, wantsDiscovery);
            if (wantsDiscovery)
            {
                // Keşfedilecek şarkı kalmadıysa hak birikmez.
                discovered -= 1;
            }

            pool.Remove(best);
            result.Add(new(best.Id, ReasonOf(best, last), best.IsDiscovery));
            recentArtists.Add(best.Artist);
            last = best.Genres;
        }

        // Çok uzun listelerde sonrası yalnız genel puana göre gelir; oraya varmadan sıra zaten yenilenir.
        result.AddRange(pool.Concat(rest).OrderByDescending(item => item.Score).Take(limit - result.Count).Select(item => new MixChoice(item.Id, ReasonOf(item, []), item.IsDiscovery)));
        return result;
    }

    /// <summary>Uygulama yeniden açılınca sıradaki şarkıların nedeni buradan bulunur.</summary>
    public MixReason Explain(Guid songId) => _index.Songs.ContainsKey(songId)
        ? ReasonOf(new Candidate(songId, GenresOf(songId), _index.PrimaryArtistOf(songId).Id, 0, IsDiscovery(songId)), [])
        : new(MixReasonKind.GoodFlow);

    /// <summary>Az veya hiç dinlenmemiş, zevke uygun şarkılar; en uygunu başta.</summary>
    public IReadOnlyList<MixChoice> Discover(IEnumerable<Guid> songs, int count) => !HasTaste ? [] :
    [
        .. songs.Distinct().Where(id => _index.Songs.ContainsKey(id) && !IsExcluded(id) && IsDiscovery(id) && !IsHidden(id))
            .Select(id => (Id: id, Fit: FitOf(id)))
            .Where(item => item.Fit > 0.15)
            .OrderByDescending(item => item.Fit).ThenBy(item => _facts.GetValueOrDefault(item.Id).Plays).ThenBy(item => item.Id)
            .Take(count)
            .Select(item => new MixChoice(item.Id, DiscoveryReasonOf(item.Id), IsDiscovery: true)),
    ];

    /// <summary>Önerinin koşulları: dinlenme sayısı, türleri ve o anki en sevilen üç tür. Biri değişince gizleme kalkar.</summary>
    public string SignatureOf(Guid songId) =>
        $"{_facts.GetValueOrDefault(songId).Plays}|{string.Join(',', GenresOf(songId).Order())}|{string.Join(',', LovedGenres.Take(3).Order())}";

    private bool IsHidden(Guid songId) => _settings.Hidden.FirstOrDefault(item => item.SongId == songId) is { } hidden && hidden.Signature == SignatureOf(songId);

    private bool IsDiscovery(Guid songId) => _facts.GetValueOrDefault(songId).Plays <= 1;

    private Candidate Pick(List<Candidate> pool, IReadOnlyList<Guid> last, List<Guid> recentArtists, bool wantsDiscovery)
    {
        Candidate? best = null;
        var bestScore = double.MinValue;
        foreach (var item in pool)
        {
            var score = item.Score + (0.25 * (last.Count == 0 ? 0.5 : Closeness(last, item.Genres)));

            // Aynı sanatçı yasak değildir, yalnız geriye düşer.
            for (var back = 1; back <= 3 && back <= recentArtists.Count; back++)
            {
                if (recentArtists[^back] == item.Artist && item.Artist != Artist.Unknown.Id)
                {
                    score -= 0.4 / back;
                    break;
                }
            }

            if (item.IsDiscovery != wantsDiscovery)
            {
                score -= 1;
            }

            if (score > bestScore)
            {
                (best, bestScore) = (item, score);
            }
        }

        return best!;
    }

    /// <summary>Sıradan bağımsız puan.</summary>
    private double StaticScore(Guid songId, Random random)
    {
        var facts = _facts.GetValueOrDefault(songId);
        var isFavorite = _index.FavoriteOf(LibraryEntity.Song, songId) is not null;
        var score = (0.45 * FitOf(songId)) + (0.15 * _artistTaste.GetValueOrDefault(_index.PrimaryArtistOf(songId).Id));
        score += isFavorite ? 0.10 : 0;
        score += isFavorite && facts.Plays <= 2 ? 0.08 : 0;
        score -= facts.Plays > 0 ? 0.4 * Math.Pow(0.5, Math.Max(0, (_now - facts.LastAt).TotalHours) / 12) : 0;
        score -= SkipPenalty(facts.Skips);
        return score + (0.12 * random.NextDouble());
    }

    public static double SkipPenalty(int skips) => skips < SkipsBeforePenalty ? 0 : Math.Min(0.5, 0.1 * (skips - SkipsBeforePenalty + 1));

    /// <summary>Şarkının türlerinin zevke uygunluğu; doğrudan sevilmeyen tür, sevilene yakınlığı kadar puan alır.</summary>
    private double FitOf(Guid songId)
    {
        var genres = GenresOf(songId);
        return genres.Count == 0 ? 0.3 : genres.Max(genre => _genreFit.TryGetValue(genre, out var fit)
            ? fit
            : _genreFit[genre] = _genreTaste.Count == 0 ? 0 : _genreTaste.Max(taste => taste.Value * Similarity(genre, taste.Key)));
    }

    private double Closeness(IReadOnlyList<Guid> first, IReadOnlyList<Guid> second)
    {
        var best = second.Count == 0 ? 0.3 : 0.0;
        foreach (var one in first)
        {
            foreach (var other in second)
            {
                best = Math.Max(best, Similarity(one, other));
            }
        }

        return best;
    }

    private MixReason ReasonOf(Candidate item, IReadOnlyList<Guid> last)
    {
        var facts = _facts.GetValueOrDefault(item.Id);
        if (_index.FavoriteOf(LibraryEntity.Song, item.Id) is not null)
        {
            return new(facts.Plays <= 2 || (_now - facts.LastAt).TotalDays > 30 ? MixReasonKind.ForgottenFavorite : MixReasonKind.Favorite);
        }

        if (item.IsDiscovery)
        {
            return DiscoveryReasonOf(item.Id);
        }

        if (_artistTaste.GetValueOrDefault(item.Artist) >= 0.5)
        {
            return new(MixReasonKind.LovedArtist, item.Artist);
        }

        return item.Genres.Where(_genreTaste.ContainsKey).OrderByDescending(genre => _genreTaste[genre]).Cast<Guid?>().FirstOrDefault() is { } loved
                && _genreTaste[loved] >= 0.3 ? new(MixReasonKind.LovedGenre, loved)
            : last.Count > 0 && Closeness(last, item.Genres) >= 0.5 ? new(MixReasonKind.GoodFlow)
            : new(MixReasonKind.LovedArtist, item.Artist);
    }

    private MixReason DiscoveryReasonOf(Guid songId)
    {
        var genres = GenresOf(songId);
        if (genres.Count == 0 || _genreTaste.Count == 0)
        {
            return new(MixReasonKind.NeverPlayed);
        }

        var closest = _genreTaste.MaxBy(taste => taste.Value * genres.Max(genre => Similarity(genre, taste.Key))).Key;
        return new(genres.Contains(closest) ? MixReasonKind.LovedGenre : MixReasonKind.RelatedGenre, closest);
    }

    private IReadOnlyList<Guid> GenresOf(Guid songId) => _genreCache.TryGetValue(songId, out var genres)
        ? genres
        : _genreCache[songId] = [.. _index.GenresOfSong(songId).Select(genre => genre.Id)];

    private readonly Dictionary<Guid, IReadOnlyList<Guid>> _genreCache = [];

    private readonly record struct SongFacts(int Plays, int Skips, DateTimeOffset LastAt);

    private sealed record Candidate(Guid Id, IReadOnlyList<Guid> Genres, Guid Artist, double Score, bool IsDiscovery);
}
