using Mulip.Application.Storage;

namespace Mulip.Application.Backup;

/// <summary>Birleştirme sürerken çakışmaları ve geri getirilmeyen kayıtları toplar.</summary>
internal sealed class MergeNotes
{
    public List<MergeConflict> Conflicts { get; } = [];

    public Dictionary<MergeCategory, int> DeletionKept { get; } = [];

    public void AddConflict(MergeCategory category, MergeConflictReason reason, string? name = null) =>
        Conflicts.Add(new MergeConflict(category, reason, name));

    public void KeepDeletion(MergeCategory category) =>
        DeletionKept[category] = DeletionKept.GetValueOrDefault(category) + 1;

    public int ConflictsIn(MergeCategory category) => Conflicts.Count(conflict => conflict.Category == category);

    /// <summary>Yeni olan bütün kayıt kazanır; zaman eşit ama içerik farklıysa buradaki kalır ve bildirilir (Belge 03 §14).</summary>
    public T Newer<T>(T current, T other, Func<T, DateTimeOffset> time, MergeCategory category, Func<T, string?>? name = null)
        where T : class
    {
        var order = time(current).CompareTo(time(other));
        if (order == 0 && !ContentComparer.AreSame(current, other))
        {
            AddConflict(category, MergeConflictReason.SameTime, name?.Invoke(current));
        }

        return order >= 0 ? current : other;
    }

    /// <summary>Kütüphane dışındaki listeler için satır üretir.</summary>
    public MergeCount Count<T>(MergeCategory category, IReadOnlyCollection<T> before, IReadOnlyCollection<T> after, Func<T, object> key)
        where T : class
    {
        var old = before.ToDictionary(key);
        var (added, updated) = (0, 0);
        foreach (var item in after)
        {
            if (!old.Remove(key(item), out var previous))
            {
                added++;
            }
            else if (!ContentComparer.AreSame(previous, item))
            {
                updated++;
            }
        }

        return new MergeCount(category, before.Count, after.Count, added, updated, after.Count - added - updated,
            Deleted: old.Count, DeletionKept: DeletionKept.GetValueOrDefault(category), Conflicts: ConflictsIn(category));
    }
}
