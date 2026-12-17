using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Listening;

public sealed record SongListening(int Plays, TimeSpan Time, DateTimeOffset LastAt);

/// <summary>
/// Şarkı, sanatçı, albüm ve liste için hazır dinleme bilgisi. Geçmiş değişmedikçe yeniden hesaplanmaz.
/// </summary>
public sealed class ListeningInsights(ListeningHistory history, LibraryService library, PreferencesService preferences, TimeProvider clock)
{
    private (IReadOnlyList<ListeningEvent>? Events, DateTimeOffset? Since) _source;
    private IReadOnlyList<ListeningEvent> _events = [];
    private Dictionary<Guid, SongListening> _songs = [];

    public TimeZoneInfo Zone => clock.LocalTimeZone;

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>İstatistik sıfırlamasından sonraki olaylar.</summary>
    public IReadOnlyList<ListeningEvent> Events
    {
        get
        {
            Refresh();
            return _events;
        }
    }

    public IReadOnlyDictionary<Guid, SongListening> Songs
    {
        get
        {
            Refresh();
            return _songs;
        }
    }

    public int PlaysOf(Guid songId) => Songs.GetValueOrDefault(songId)?.Plays ?? 0;

    /// <summary>Verilen şarkıların toplamı; sanatçı, albüm ve liste sayfalarında kullanılır.</summary>
    public SongListening? Of(IEnumerable<Guid> songIds)
    {
        var all = songIds.Distinct().Select(id => Songs.GetValueOrDefault(id)).OfType<SongListening>().ToList();
        return all.Count == 0
            ? null
            : new(all.Sum(item => item.Plays), TimeSpan.FromTicks(all.Sum(item => item.Time.Ticks)), all.Max(item => item.LastAt));
    }

    /// <summary>Son çalınanlar; her şarkı bir kez, en yenisi başta.</summary>
    public IEnumerable<Guid> RecentSongs()
    {
        var songs = LibraryIndex.Of(library.Current).Songs;
        return Songs.Where(pair => songs.ContainsKey(pair.Key)).OrderByDescending(pair => pair.Value.LastAt).Select(pair => pair.Key);
    }

    public IEnumerable<Guid> Top(StatisticsSubject subject, int count) =>
        ListeningStatistics.Top(Events, subject, StatisticsMetric.Plays, library.Current, count).Select(point => point.Id!.Value);

    private void Refresh()
    {
        var since = preferences.Current.StatisticsSince;
        if (ReferenceEquals(_source.Events, history.Events) && _source.Since == since)
        {
            return;
        }

        _source = (history.Events, since);
        _events = since is null ? history.Events : [.. history.Events.Where(item => item.StartedAt >= since)];
        _songs = _events.GroupBy(item => item.SongId).ToDictionary(group => group.Key, group => new SongListening(
            group.Count(item => item.IsCounted()), TimeSpan.FromTicks(group.Sum(item => item.Listened.Ticks)), group.Max(item => item.StartedAt)));
    }
}
