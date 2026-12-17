using Mulip.Application.Accounts;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Preferences;

namespace Mulip.Application.Backup;

/// <summary>Hesabın birleştirilen bütün kayıtları. Güvenlik bilgisi, cihazlar ve oynatma kuyruğu burada yoktur.</summary>
public sealed record AccountContent
{
    public required LibraryData Library { get; init; }

    public required AccountProfile Profile { get; init; }

    public AppPreferences Preferences { get; init; } = AppPreferences.Default;

    /// <summary>Belge adına göre aylar, ör. <c>history-2026-12</c>.</summary>
    public IReadOnlyDictionary<string, HistoryMonth> History { get; init; } = new Dictionary<string, HistoryMonth>();

    public GoalBook Goals { get; init; } = GoalBook.Empty;

    public MixSettings Mix { get; init; } = MixSettings.Default;

    public OperationBook Operations { get; init; } = new([]);
}

/// <summary>Belge 03 §14'ün birleştirme kuralları. Dosya okumaz ve yazmaz.</summary>
public static class AccountMerge
{
    /// <exception cref="InvalidDataException">Sonuç tutarlı değil; uygulanmamalıdır.</exception>
    public static (AccountContent Content, MergeReport Report) Merge(AccountContent current, AccountContent backup, DateTimeOffset now)
    {
        var notes = new MergeNotes();
        var library = LibraryMerge.Merge(current.Library, backup.Library, notes, now);
        var history = MergeHistory(current.History, backup.History, notes);
        var goals = MergeGoals(current.Goals, backup.Goals, notes);
        var mix = MergeMix(current.Mix, backup.Mix, notes);
        var (preferences, settings) = MergeSettings(current.Preferences, backup.Preferences, notes);
        var profile = notes.Newer(current.Profile, backup.Profile, item => item.LastModifiedAt, MergeCategory.Profile, item => item.Name);

        return (new AccountContent
        {
            Library = library.Data,
            Profile = profile,
            Preferences = preferences,
            History = history,
            Goals = goals,
            Mix = mix,
            Operations = new OperationBook(OperationLog.Trim(
                current.Operations.Items.Concat(backup.Operations.Items).DistinctBy(item => item.Id), now)),
        }, new MergeReport
        {
            Counts =
            [
                .. library.Counts,
                notes.Count(MergeCategory.Listening, EventsOf(current.History), EventsOf(history), item => item.Id),
                notes.Count(MergeCategory.Goals, current.Goals.Goals, goals.Goals, item => item.Id),
                notes.Count(MergeCategory.Mix, ItemsOf(current.Mix), ItemsOf(mix), item => item.Key),
                settings,
                notes.Count(MergeCategory.Profile, [current.Profile], [profile], _ => 0),
            ],
            Conflicts = notes.Conflicts,
            Deleted = library.Deleted,
            MovedToTrash = library.MovedToTrash,
        });
    }

    /// <summary>Olaylar değişmez; yalnız eklenir. Birinde silinen olay diğerinden geri gelmez.</summary>
    private static Dictionary<string, HistoryMonth> MergeHistory(
        IReadOnlyDictionary<string, HistoryMonth> current, IReadOnlyDictionary<string, HistoryMonth> backup, MergeNotes notes)
    {
        var known = EventsOf(current).Select(item => item.Id).ToHashSet();
        var deletedHere = current.Values.SelectMany(month => month.Deleted).ToHashSet();
        var deleted = deletedHere.Concat(backup.Values.SelectMany(month => month.Deleted)).ToHashSet();
        foreach (var _ in EventsOf(backup).Where(item => !known.Contains(item.Id) && deletedHere.Contains(item.Id)))
        {
            notes.KeepDeletion(MergeCategory.Listening);
        }

        var result = new Dictionary<string, HistoryMonth>();
        foreach (var name in current.Keys.Union(backup.Keys))
        {
            var (here, there) = (current.GetValueOrDefault(name), backup.GetValueOrDefault(name));
            var month = new HistoryMonth(
                [.. (here?.Events ?? []).Concat(there?.Events ?? []).DistinctBy(item => item.Id)
                    .Where(item => !deleted.Contains(item.Id)).OrderBy(item => item.StartedAt)],
                [.. (here?.Deleted ?? []).Concat(there?.Deleted ?? []).Distinct()]);

            // Değişmeyen ay aynı nesne olarak kalır ve yeniden yazılmaz.
            result[name] = here is not null && ContentComparer.AreSame(here, month) ? here : month;
        }

        return result;
    }

    private static List<ListeningEvent> EventsOf(IReadOnlyDictionary<string, HistoryMonth> history) =>
        [.. history.Values.SelectMany(month => month.Events).DistinctBy(item => item.Id)];

    private static GoalBook MergeGoals(GoalBook current, GoalBook backup, MergeNotes notes)
    {
        var deleted = current.Deleted.Concat(backup.Deleted).GroupBy(item => item.GoalId)
            .ToDictionary(group => group.Key, group => group.MaxBy(item => item.DeletedAt)!);
        var known = current.Goals.Select(goal => goal.Id).ToHashSet();
        var others = backup.Goals.ToDictionary(goal => goal.Id);
        var goals = current.Goals.Select(goal => others.TryGetValue(goal.Id, out var other)
                ? notes.Newer(goal, other, item => item.LastModifiedAt, MergeCategory.Goals)
                : goal)
            .Concat(backup.Goals.Where(goal => !known.Contains(goal.Id)))
            .Where(goal =>
            {
                var isDeleted = deleted.TryGetValue(goal.Id, out var mark) && mark.DeletedAt >= goal.LastModifiedAt;
                if (isDeleted && !known.Contains(goal.Id))
                {
                    notes.KeepDeletion(MergeCategory.Goals);
                }

                return !isDeleted;
            })
            .ToList();

        var clearedAt = Latest(current.CompletionsClearedAt, backup.CompletionsClearedAt);
        return new GoalBook(
            goals,
            [.. current.Completions.Concat(backup.Completions)
                .DistinctBy(item => (item.GoalId, item.PeriodStart, item.Period, item.Metric, item.Target))
                .Where(item => clearedAt is null || item.CompletedAt > clearedAt)],
            [.. current.Notified.Union(backup.Notified)])
        {
            Deleted = [.. deleted.Values.Where(mark => goals.TrueForAll(goal => goal.Id != mark.GoalId))],
            CompletionsClearedAt = clearedAt,
        };
    }

    private static List<MixItem> ItemsOf(MixSettings settings) =>
    [
        .. settings.Links.Select(link => new MixItem(MixSettings.KeyOf(link), link.LastModifiedAt, link)),
        .. settings.Excluded.Select(item => new MixItem(MixSettings.KeyOf(item), item.LastModifiedAt, item)),
        .. settings.Hidden.Select(item => new MixItem(MixSettings.KeyOf(item), item.HiddenAt, item)),
    ];

    private static MixSettings MergeMix(MixSettings current, MixSettings backup, MergeNotes notes)
    {
        var removed = current.Removed.Concat(backup.Removed).GroupBy(item => item.Key)
            .ToDictionary(group => group.Key, group => group.MaxBy(item => item.RemovedAt)!);
        var known = ItemsOf(current).ToDictionary(item => item.Key);
        var others = ItemsOf(backup).ToDictionary(item => item.Key);
        var items = known.Values.Select(item => others.TryGetValue(item.Key, out var other)
                ? notes.Newer(item, other, value => value.At, MergeCategory.Mix)
                : item)
            .Concat(others.Values.Where(item => !known.ContainsKey(item.Key)))
            .Where(item =>
            {
                var isRemoved = removed.TryGetValue(item.Key, out var mark) && mark.RemovedAt >= item.At;
                if (isRemoved && !known.ContainsKey(item.Key))
                {
                    notes.KeepDeletion(MergeCategory.Mix);
                }

                return !isRemoved;
            })
            .ToList();

        var keys = items.Select(item => item.Key).ToHashSet();
        var takesDiscovery = TakesOther(
            current.DiscoveryChangedAt, backup.DiscoveryChangedAt, current.DiscoveryPercent == backup.DiscoveryPercent, MergeCategory.Mix, null, notes);
        return new MixSettings
        {
            Links = [.. items.Select(item => item.Value).OfType<GenreLink>()],
            Excluded = [.. items.Select(item => item.Value).OfType<ExcludedGenre>()],
            Hidden = [.. items.Select(item => item.Value).OfType<HiddenSuggestion>()],
            Removed = [.. removed.Values.Where(mark => !keys.Contains(mark.Key))],
            DiscoveryPercent = takesDiscovery ? backup.DiscoveryPercent : current.DiscoveryPercent,
            DiscoveryChangedAt = Latest(current.DiscoveryChangedAt, backup.DiscoveryChangedAt),
        };
    }

    private static (AppPreferences Preferences, MergeCount Count) MergeSettings(AppPreferences current, AppPreferences backup, MergeNotes notes)
    {
        var (result, updated) = (current, 0);
        var times = new Dictionary<string, DateTimeOffset>(current.ChangedAt ?? new Dictionary<string, DateTimeOffset>());
        foreach (var field in SettingFields.All)
        {
            DateTimeOffset? here = current.ChangedAt?.TryGetValue(field.Key, out var at) == true ? at : null;
            DateTimeOffset? there = backup.ChangedAt?.TryGetValue(field.Key, out var other) == true ? other : null;
            var value = field.Get(backup);
            if (TakesOther(here, there, ContentComparer.AreSame(field.Get(current), value), MergeCategory.Settings, field.Key, notes))
            {
                result = field.With(result, value);
                updated++;
            }

            if (Latest(here, there) is { } latest)
            {
                times[field.Key] = latest;
            }
        }

        var total = SettingFields.All.Count;
        return (times.Count == 0 ? result : result with { ChangedAt = times },
            new MergeCount(MergeCategory.Settings, total, total, 0, updated, total - updated, Conflicts: notes.ConflictsIn(MergeCategory.Settings)));
    }

    /// <summary>
    /// Zamanı bilinmeyen değer, zamanı bilinenden eskidir. İkisi de bilinmiyorsa veya eşitse hangisinin yeni olduğu tahmin
    /// edilmez: buradaki kalır ve bildirilir.
    /// </summary>
    private static bool TakesOther(
        DateTimeOffset? current, DateTimeOffset? other, bool isSame, MergeCategory category, string? name, MergeNotes notes)
    {
        if (isSame)
        {
            return false;
        }

        var order = (other ?? DateTimeOffset.MinValue).CompareTo(current ?? DateTimeOffset.MinValue);
        if (order == 0)
        {
            notes.AddConflict(category, MergeConflictReason.SameTime, name);
        }

        return order > 0;
    }

    private static DateTimeOffset? Latest(DateTimeOffset? first, DateTimeOffset? second) =>
        first is null ? second : second is null || first > second ? first : second;

    private sealed record MixItem(string Key, DateTimeOffset At, object Value);
}
