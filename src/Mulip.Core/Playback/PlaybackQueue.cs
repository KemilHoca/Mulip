namespace Mulip.Core.Playback;

public enum RepeatMode
{
    Off,
    All,
    One,
}

public enum ShuffleMode
{
    Off,
    Random,

    /// <summary>Smart Mix: zevke ve uyuma göre sıralanır.</summary>
    Smart,
}

/// <summary>Kuyruktaki bir sıra. Aynı şarkı iki kez eklenebildiği için kendi kimliği vardır.</summary>
public sealed record QueueItem(Guid Id, Guid SongId)
{
    /// <summary>Kullanıcı elle ekledi veya taşıdı; Smart Mix yerini değiştirmez.</summary>
    public bool IsManual { get; init; }

    /// <summary>"Sıradaki çalsın" veya "Kuyruğa ekle" ile geldi; kuyruğun kaynağından değildir.</summary>
    public bool IsAdded { get; init; }
}

/// <summary>Çalma kuyruğu. Değişmezdir; her işlem yeni kuyruk döndürür ve çalan şarkıyı kesmez.</summary>
public sealed record PlaybackQueue
{
    public static PlaybackQueue Empty { get; } = new();

    /// <summary>Çalınacak sıra.</summary>
    public IReadOnlyList<QueueItem> Items { get; init; } = [];

    /// <summary>Karıştırma kapatılınca dönülecek sıra.</summary>
    public IReadOnlyList<Guid> OriginalOrder { get; init; } = [];

    public Guid? CurrentId { get; init; }

    /// <summary>Kuyruğun kurulduğu yer; bilinmiyorsa (ör. tek tek eklenen şarkılarda) boştur.</summary>
    public QueueSource? Source { get; init; }

    public bool IsShuffled { get; init; }

    /// <summary>Karıştırma açıkken sıra Smart Mix'in mi?</summary>
    public bool IsSmart { get; init; }

    /// <summary>Smart Mix'in dışladığı türlerden olduğu için ayrılanlar; mod kapanınca eski yerlerine döner.</summary>
    public IReadOnlyList<QueueItem> Held { get; init; } = [];

    public ShuffleMode Mode => !IsShuffled ? ShuffleMode.Off : IsSmart ? ShuffleMode.Smart : ShuffleMode.Random;

    public RepeatMode Repeat { get; init; }

    /// <summary>Çalan (veya çalmak üzere seçili) öğe; sıra boşsa null.</summary>
    public QueueItem? Current() => Items.FirstOrDefault(item => item.Id == CurrentId);

    /// <summary>Diskten okunan kuyruk kendi içinde tutarlı mı?</summary>
    public bool IsConsistent() =>
        Items is not null && OriginalOrder is not null && Held is not null && !Items.Contains(null!) && !Held.Contains(null!) &&
        Items.Concat(Held).Select(item => item.Id).Order().SequenceEqual(OriginalOrder.Order()) &&
        Items.Concat(Held).DistinctBy(item => item.Id).Count() == Items.Count + Held.Count;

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
            IsSmart = false,
            Held = [],
        };

        // Smart Mix sırasını oynatıcı kurar; burada yalnız rastgele mod sürer.
        return Mode == ShuffleMode.Random ? started.SetShuffle(true, random) : started;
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

    /// <summary>Önceki öğe. İlk şarkıdaysa ve "hepsini tekrarla" açıksa son şarkıya döner.</summary>
    public QueueItem? Previous()
    {
        var index = IndexOfCurrent();
        return index > 0 ? Items[index - 1]
            : index == 0 && Repeat == RepeatMode.All ? Items[^1]
            : null;
    }

    /// <summary>Çalan öğeyi değiştirir; öğe sırada yoksa sıra aynen kalır.</summary>
    public PlaybackQueue MoveTo(Guid itemId) => Items.Any(item => item.Id == itemId) ? this with { CurrentId = itemId } : this;

    /// <summary>Çalan şarkıdan hemen sonraya ekler.</summary>
    public PlaybackQueue PlayNext(Guid songId) => Insert(songId, IndexOfCurrent() + 1);

    /// <summary>Şarkıyı sıranın sonuna ekler; elle eklenmiş sayılır, Smart Mix yenilenince yerini korur.</summary>
    public PlaybackQueue Append(Guid songId) => Insert(songId, Items.Count);

    /// <summary>Koşula uyan öğeleri çıkarır (ör. silinen veya dosyası kaybolan şarkılar).</summary>
    public PlaybackQueue RemoveWhere(Func<QueueItem, bool> shouldRemove)
    {
        var removed = Items.Concat(Held).Where(shouldRemove).Select(item => item.Id).ToHashSet();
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
            Held = [.. Held.Where(item => !removed.Contains(item.Id))],
            OriginalOrder = [.. OriginalOrder.Where(other => !removed.Contains(other))],
            CurrentId = current,
        };
    }

    /// <summary>Öğeyi verilen sıra numarasına taşır; geçersiz numarada sıra değişmez.</summary>
    public PlaybackQueue Move(Guid itemId, int targetIndex)
    {
        var items = Items.ToList();
        var index = items.FindIndex(item => item.Id == itemId);
        if (index < 0 || targetIndex < 0 || targetIndex >= items.Count || index == targetIndex)
        {
            return this;
        }

        var moved = items[index] with { IsManual = true };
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

    /// <summary>
    /// Çalan şarkıdan sonrasını Smart Mix sırasına koyar. Elle eklenen ve taşınanlar sıradaki yerini korur; dışlanan
    /// türdeki şarkılar ayrılır.
    /// </summary>
    /// <param name="order">Verilen şarkıları dizer; vermediği şarkı dışlanmıştır.</param>
    public PlaybackQueue SetSmart(Func<IReadOnlyList<Guid>, Guid?, IReadOnlyList<Guid>> order)
    {
        var start = IndexOfCurrent() + 1;
        var rest = Items.Skip(start).ToList();
        var free = rest.Where(item => !item.IsManual).Concat(Held).ToList();
        var ordered = new Queue<QueueItem>();
        var waiting = free.ToLookup(item => item.SongId).ToDictionary(group => group.Key, group => new Queue<QueueItem>(group));
        foreach (var songId in order([.. free.Select(item => item.SongId).Distinct()], Current()?.SongId))
        {
            ordered.Enqueue(waiting[songId].Dequeue());
        }

        // Aynı şarkı (veya çalan şarkı) kuyrukta ikinci kez varsa en sona kalır.
        var playing = Current()?.SongId;
        var left = waiting.Where(pair => pair.Key == playing || pair.Value.Count < free.Count(item => item.SongId == pair.Key)).SelectMany(pair => pair.Value);
        foreach (var item in left)
        {
            ordered.Enqueue(item);
        }

        var used = ordered.Select(item => item.Id).ToHashSet();
        var result = new List<QueueItem>();
        foreach (var item in rest)
        {
            if (item.IsManual)
            {
                result.Add(item);
            }
            else if (ordered.TryDequeue(out var next))
            {
                result.Add(next);
            }
        }

        return this with
        {
            Items = [.. Items.Take(start), .. result, .. ordered], Held = [.. free.Where(item => !used.Contains(item.Id))], IsShuffled = true, IsSmart = true,
        };
    }

    /// <summary>Rastgele sırayı yeniden karıştırır. Çalan şarkı, öncesi ve elle eklenen veya taşınanlar yerinde kalır.</summary>
    public PlaybackQueue Reshuffle(Random random)
    {
        if (!IsShuffled || IsSmart)
        {
            return this;
        }

        var start = CurrentId is { } id ? Items.ToList().FindIndex(item => item.Id == id) + 1 : 0;
        var free = Items.Skip(start).Where(item => !item.IsManual).ToArray();
        random.Shuffle(free);
        var next = 0;
        return this with { Items = [.. Items.Take(start), .. Items.Skip(start).Select(item => item.IsManual ? item : free[next++])] };
    }

    /// <summary>Rastgele karıştırmayı açar veya kapatır. Kapanınca özgün sıra geri gelir; açılınca çalan şarkı başa alınır.</summary>
    public PlaybackQueue SetShuffle(bool isShuffled, Random random)
    {
        if (isShuffled == IsShuffled && !IsSmart)
        {
            return this;
        }

        if (!isShuffled)
        {
            var byId = Items.Concat(Held).ToDictionary(item => item.Id);
            return this with { IsShuffled = false, IsSmart = false, Held = [], Items = [.. OriginalOrder.Select(id => byId[id])] };
        }

        var current = Current();
        var others = Items.Concat(Held).Where(item => item != current).ToArray();
        random.Shuffle(others);
        return this with { IsShuffled = true, IsSmart = false, Held = [], Items = current is null ? others : [current, .. others] };
    }

    private int IndexOfCurrent() => Items.ToList().FindIndex(item => item.Id == CurrentId);

    private PlaybackQueue Insert(Guid songId, int index)
    {
        var item = new QueueItem(Guid.NewGuid(), songId) { IsManual = true, IsAdded = true };
        var original = OriginalOrder.ToList();
        var anchor = index > 0 && index < Items.Count ? original.IndexOf(Items[index - 1].Id) + 1 : original.Count;
        original.Insert(anchor, item.Id);
        return this with { Items = [.. Items.Take(index), item, .. Items.Skip(index)], OriginalOrder = original };
    }
}
