using Mulip.Application.Listening;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Demo;

/// <summary>
/// Demo'nun örnek dinleme geçmişi ve hedefleri: istatistik ve Smart Mix ilk açılışta boş görünmesin diye. Gerçek
/// dinlemeyle karışmaması için kimliklerinden tanınır ve ekranda örnek olduğu yazılır.
/// </summary>
public static class DemoHistory
{
    private const int Days = 90;

    /// <summary>Her gün en az bir dinleme olan son günler; "kesintisiz gün" göstergesi için.</summary>
    private const int StreakDays = 9;
    private static readonly byte[] SampleMark = [0xD3, 0x30, 0x5A, 0x3E];

    /// <summary>Kütüphanedeki sıraya göre sevilme ağırlıkları.</summary>
    private static readonly int[] Weights = [10, 4, 9, 7, 6, 5, 8, 3, 2, 4, 1, 1];

    public static bool IsSample(ListeningEvent item)
    {
        Span<byte> bytes = stackalloc byte[16];
        return item.Id.TryWriteBytes(bytes, bigEndian: true, out _) && bytes.StartsWith(SampleMark);
    }

    public static IReadOnlyList<ListeningEvent> Create(LibraryData library, TimeProvider clock)
    {
        var random = new Random(90);
        var zone = clock.LocalTimeZone;
        var now = clock.GetUtcNow();
        var today = TimeZoneInfo.ConvertTime(now, zone).Date;
        var songs = library.Songs.Take(Weights.Length).ToList();
        var total = Weights.Take(songs.Count).Sum();
        var events = new List<ListeningEvent>();
        for (var day = Days - 1; day >= 0 && songs.Count > 0; day--)
        {
            var date = today.AddDays(-day);
            var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            if (day >= StreakDays && random.NextDouble() < 0.15)
            {
                continue;
            }

            var hour = isWeekend ? random.Next(11, 22) : random.NextDouble() < 0.3 ? random.Next(7, 9) : random.Next(17, 22);
            var local = date.AddHours(hour).AddMinutes(random.Next(60));
            if (zone.IsInvalidTime(local))
            {
                local = local.AddHours(1);
            }

            var at = new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
            for (var i = random.Next(2, isWeekend ? 9 : 6); i > 0; i--)
            {
                var song = songs[Pick(random.Next(total))];
                var duration = TimeSpan.FromSeconds(song.Duration.TotalSeconds);
                var isSkipped = random.NextDouble() < 0.1;
                var listened = isSkipped ? TimeSpan.FromSeconds(Math.Max(2, Math.Floor(duration.TotalSeconds * (0.05 + (random.NextDouble() * 0.3))))) : duration;
                if (at + listened >= now)
                {
                    break;
                }

                events.Add(new ListeningEvent
                {
                    Id = NewId(random),
                    SongId = song.Id,
                    StartedAt = at,
                    EndedAt = at + listened,
                    Listened = listened,
                    EndPosition = listened,
                    End = isSkipped ? ListeningEnd.Skipped : ListeningEnd.Finished,
                    Song = ListeningHistory.Describe(library, song.Id, duration)!,
                });
                at += listened + TimeSpan.FromSeconds(2);
            }
        }

        return events;
    }

    public static GoalBook CreateGoals(DateTimeOffset now) => GoalBook.Empty with
    {
        Goals =
        [
            new Goal { Id = Guid.NewGuid(), Period = GoalPeriod.Daily, Metric = GoalMetric.Minutes, Target = 30, CreatedAt = now, LastModifiedAt = now },
            new Goal { Id = Guid.NewGuid(), Period = GoalPeriod.Weekly, Metric = GoalMetric.Plays, Target = 40, CreatedAt = now, LastModifiedAt = now },
        ],
    };

    private static int Pick(int value)
    {
        var index = 0;
        while (value >= Weights[index])
        {
            value -= Weights[index++];
        }

        return index;
    }

    private static Guid NewId(Random random)
    {
        var bytes = new byte[16];
        random.NextBytes(bytes);
        SampleMark.CopyTo(bytes, 0);
        return new Guid(bytes, bigEndian: true);
    }
}
