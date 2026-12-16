namespace Mulip.Core.Playback;

public enum RepeatMode
{
    Off,
    All,
    One,
}

/// <summary>Kuyruktaki bir sıra. Aynı şarkı iki kez eklenebildiği için kendi kimliği vardır.</summary>
public sealed record QueueItem(Guid Id, Guid SongId);

/// <summary>Çalma kuyruğu. Değişmezdir; her işlem yeni kuyruk döndürür ve çalan şarkıyı kesmez.</summary>
public sealed record PlaybackQueue
{
    public static PlaybackQueue Empty { get; } = new();

    /// <summary>Çalınacak sıra.</summary>
    public IReadOnlyList<QueueItem> Items { get; init; } = [];

    /// <summary>Karıştırma kapatılınca dönülecek sıra.</summary>
    public IReadOnlyList<Guid> OriginalOrder { get; init; } = [];

    public Guid? CurrentId { get; init; }

    public bool IsShuffled { get; init; }

    public RepeatMode Repeat { get; init; }

    public QueueItem? Current() => Items.FirstOrDefault(item => item.Id == CurrentId);

    /// <summary>Diskten okunan kuyruk kendi içinde tutarlı mı?</summary>
    public bool IsConsistent() =>
        Items is not null && OriginalOrder is not null && !Items.Contains(null!) &&
        Items.Select(item => item.Id).Order().SequenceEqual(OriginalOrder.Order()) &&
        Items.DistinctBy(item => item.Id).Count() == Items.Count;

    /// <summary>Verilen sırayla yeni kuyruk kurar; karıştırma açıksa seçilen şarkı başta kalır.</summary>
    public PlaybackQueue Start(IReadOnlyList<Guid> songIds, int startIndex, Random random)
    {
        var items = songIds.Select(songId => new QueueItem(Guid.NewGuid(), songId)).ToList();
        var started = this with
        {
            Items = items,
            OriginalOrder = [.. items.Select(item => item.Id)],
            CurrentId = items[startIndex].Id,
            IsShuffled = false,
        };
        return IsShuffled ? started.SetShuffle(true, random) : started;
    }

    /// <param name="isAutomatic">Şarkı kendiliğinden bitti. "Tek şarkıyı tekrarla" yalnız bu durumda geçerlidir.</param>
    public QueueItem? Next(bool isAutomatic)
    {
        var index = IndexOfCurrent();
        if (index < 0)
        {
            return Items.Count > 0 ? Items[0] : null;
        }

        return isAutomatic && Repeat == RepeatMode.One ? Items[index]
            : index + 1 < Items.Count ? Items[index + 1]
            : Repeat == RepeatMode.Off ? null
            : Items[0];
    }

    public QueueItem? Previous()
    {
        var index = IndexOfCurrent();
        return index > 0 ? Items[index - 1]
            : index == 0 && Repeat == RepeatMode.All ? Items[^1]
            : null;
    }

    public PlaybackQueue MoveTo(Guid itemId) => Items.Any(item => item.Id == itemId) ? this with { CurrentId = itemId } : this;

    /// <summary>Çalan şarkıdan hemen sonraya ekler.</summary>
    public PlaybackQueue PlayNext(Guid songId) => Insert(songId, IndexOfCurrent() + 1);

    public PlaybackQueue Append(Guid songId) => Insert(songId, Items.Count);

    public PlaybackQueue RemoveWhere(Func<QueueItem, bool> shouldRemove)
    {
        var removed = Items.Where(shouldRemove).Select(item => item.Id).ToHashSet();
        if (removed.Count == 0)
        {
            return this;
        }

        // Çalan şarkı çıkarılırsa yerini kendisinden sonraki ilk kalan şarkı alır.
        var current = CurrentId is { } id && removed.Contains(id)
            ? Items.Skip(IndexOfCurrent() + 1).FirstOrDefault(item => !removed.Contains(item.Id))?.Id
            : CurrentId;
        return this with
        {
            Items = [.. Items.Where(item => !removed.Contains(item.Id))],
            OriginalOrder = [.. OriginalOrder.Where(other => !removed.Contains(other))],
            CurrentId = current,
        };
    }

    public PlaybackQueue Move(Guid itemId, int targetIndex)
    {
        var items = Items.ToList();
        var index = items.FindIndex(item => item.Id == itemId);
        if (index < 0 || targetIndex < 0 || targetIndex >= items.Count || index == targetIndex)
        {
            return this;
        }

        var moved = items[index];
        items.RemoveAt(index);
        items.Insert(targetIndex, moved);
        return this with
        {
            Items = items,
            OriginalOrder = IsShuffled ? OriginalOrder : [.. items.Select(item => item.Id)],
        };
    }

    /// <summary>Çalan şarkı dışındakileri kaldırır.</summary>
    public PlaybackQueue Clear() => RemoveWhere(item => item.Id != CurrentId);

    public PlaybackQueue SetShuffle(bool isShuffled, Random random)
    {
        if (isShuffled == IsShuffled)
        {
            return this;
        }

        if (!isShuffled)
        {
            var byId = Items.ToDictionary(item => item.Id);
            return this with { IsShuffled = false, Items = [.. OriginalOrder.Select(id => byId[id])] };
        }

        var current = Current();
        var others = Items.Where(item => item != current).ToArray();
        random.Shuffle(others);
        return this with { IsShuffled = true, Items = current is null ? others : [current, .. others] };
    }

    private int IndexOfCurrent() => Items.ToList().FindIndex(item => item.Id == CurrentId);

    private PlaybackQueue Insert(Guid songId, int index)
    {
        var item = new QueueItem(Guid.NewGuid(), songId);
        var original = OriginalOrder.ToList();
        var anchor = index > 0 && index < Items.Count ? original.IndexOf(Items[index - 1].Id) + 1 : original.Count;
        original.Insert(anchor, item.Id);
        return this with { Items = [.. Items.Take(index), item, .. Items.Skip(index)], OriginalOrder = original };
    }
}
