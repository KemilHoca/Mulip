using Mulip.Application.Diagnostics;
using Mulip.Application.Library;
using Mulip.Application.Storage;
using Mulip.Core.Library;
using Mulip.Core.Listening;

namespace Mulip.Application.Listening;

/// <param name="Deleted">Silinen olayların kimlikleri; eski bir yedek birleştirilirse geri gelmesinler.</param>
public sealed record HistoryMonth(IReadOnlyList<ListeningEvent> Events, IReadOnlyList<Guid> Deleted);

/// <summary>
/// Dinleme geçmişi. Aylık belgelerde durur; istatistiklerin ve önerilerin tek kaynağıdır. Olaylar değiştirilmez, yalnız
/// eklenir ve silinir.
/// </summary>
public sealed class ListeningHistory(IDocumentStore store)
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly Dictionary<string, HistoryMonth> _months = [];

    /// <summary>Yazılamayan aylar; sonraki kayıtta yeniden denenir.</summary>
    private readonly HashSet<string> _unsaved = [];

    /// <summary>Şu an okunamayan aylar. İçinde kayıt olabileceği için üzerine yazılmaz.</summary>
    private readonly HashSet<string> _unreadable = [];
    private readonly HashSet<Guid> _ids = [];

    /// <summary>Eskiden yeniye bütün olaylar. Her değişiklikte yeni liste oluşur.</summary>
    public IReadOnlyList<ListeningEvent> Events { get; private set; } = [];

    /// <summary>Okunamayan ay sayısı; dosyaları kenara ayrılmıştır.</summary>
    public int DamagedMonths { get; private set; }

    public event EventHandler? Changed;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            _months.Clear();
            _unreadable.Clear();
            DamagedMonths = 0;
            foreach (var name in store.List(DocumentNames.HistoryPrefix))
            {
                try
                {
                    if (await store.ReadAsync<HistoryMonth>(name, cancellationToken) is { } month)
                    {
                        _months[name] = IsValid(month) ? month : throw new InvalidDataException(name);
                    }
                }
                catch (InvalidDataException)
                {
                    DamagedMonths++;
                    await store.PreserveAsync(name);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Errors.Report("history", exception);
                    _unreadable.Add(name);
                    DamagedMonths++;
                }
            }

            Rebuild();
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Aynı kimlikli olay ikinci kez eklenmez (çökmeden sonra kurtarılan kayıt gibi).</summary>
    public Task AddAsync(ListeningEvent listened) => ChangeAsync(() =>
    {
        if (!_ids.Add(listened.Id))
        {
            return [];
        }

        var name = DocumentNames.HistoryOf(listened.StartedAt);
        var month = _months.GetValueOrDefault(name) ?? new HistoryMonth([], []);
        _months[name] = month with { Events = [.. month.Events, listened] };
        Events = Events.Count == 0 || Events[^1].StartedAt <= listened.StartedAt
            ? [.. Events, listened]
            : [.. Events.Append(listened).OrderBy(item => item.StartedAt)];
        return [name];
    });

    /// <returns>Geri almak için silinen olaylar.</returns>
    public async Task<IReadOnlyList<ListeningEvent>> RemoveAsync(IReadOnlySet<Guid> ids)
    {
        IReadOnlyList<ListeningEvent> removed = [];
        await ChangeAsync(() =>
        {
            removed = [.. Events.Where(item => ids.Contains(item.Id))];
            return Update(removed, (month, items) => new HistoryMonth(
                [.. month.Events.Where(item => !ids.Contains(item.Id))], [.. month.Deleted, .. items.Select(item => item.Id)]));
        });
        return removed;
    }

    public Task RestoreAsync(IReadOnlyList<ListeningEvent> removed)
    {
        var ids = removed.Select(item => item.Id).ToHashSet();
        return ChangeAsync(() => Update(removed.Where(item => !_ids.Contains(item.Id)).ToList(), (month, items) => new HistoryMonth(
            [.. month.Events.Concat(items).OrderBy(item => item.StartedAt)], [.. month.Deleted.Where(id => !ids.Contains(id))])));
    }

    /// <summary>Demo'nun örnek geçmişi; eskisinin yerine geçer.</summary>
    public Task ReplaceAllAsync(IReadOnlyList<ListeningEvent> events) => ChangeAsync(() =>
    {
        var old = _months.Keys.ToList();
        _months.Clear();
        foreach (var month in events.GroupBy(item => DocumentNames.HistoryOf(item.StartedAt)))
        {
            _months[month.Key] = new HistoryMonth([.. month.OrderBy(item => item.StartedAt)], []);
        }

        foreach (var name in old.Where(name => !_months.ContainsKey(name)))
        {
            _months[name] = new HistoryMonth([], []);
        }

        Rebuild();
        return [.. _months.Keys];
    });

    /// <summary>Şarkının o anki bilgileri; şarkı kütüphanede yoksa <c>null</c>.</summary>
    public static ListeningSnapshot? Describe(LibraryData library, Guid songId, TimeSpan duration)
    {
        var index = LibraryIndex.Of(library);
        if (!index.Songs.TryGetValue(songId, out var song))
        {
            return null;
        }

        var artist = index.PrimaryArtistOf(songId);
        var album = index.AlbumOf(songId);
        return new ListeningSnapshot
        {
            Title = song.Title,
            Duration = duration > TimeSpan.Zero ? duration : TimeSpan.FromSeconds(song.Duration.TotalSeconds),
            Artist = new(artist.Id, artist.Name),
            Guests = [.. index.GuestsOf(songId).Select(guest => new NamedId(guest.Id, guest.Name))],
            Album = album is null ? null : new(album.Id, album.Title),
            Genres = [.. index.GenresOfSong(songId).Select(genre => new NamedId(genre.Id, genre.Name))],
        };
    }

    internal static bool IsValid(HistoryMonth month) => month is { Events: not null, Deleted: not null }
        && month.Events.All(item => item is { Song: { Artist: not null, Guests: not null, Genres: not null } }
            && item.Id != Guid.Empty && item.Listened >= TimeSpan.Zero && item.EndedAt >= item.StartedAt);

    private List<string> Update(IReadOnlyList<ListeningEvent> events, Func<HistoryMonth, IReadOnlyList<ListeningEvent>, HistoryMonth> change)
    {
        var names = new List<string>();
        foreach (var group in events.GroupBy(item => DocumentNames.HistoryOf(item.StartedAt)))
        {
            var month = _months.GetValueOrDefault(group.Key) ?? new HistoryMonth([], []);
            _months[group.Key] = change(month, [.. group]);
            names.Add(group.Key);
        }

        if (names.Count > 0)
        {
            Rebuild();
        }

        return names;
    }

    private void Rebuild()
    {
        Events = [.. _months.Values.SelectMany(month => month.Events).DistinctBy(item => item.Id).OrderBy(item => item.StartedAt)];
        _ids.Clear();
        _ids.UnionWith(Events.Select(item => item.Id));
    }

    /// <summary>Değişiklik hemen görünür; yazılamazsa kaybolmaz, sonraki kayıtta yeniden denenir.</summary>
    private async Task ChangeAsync(Func<IReadOnlyList<string>> change)
    {
        await _lock.WaitAsync();
        try
        {
            _unsaved.UnionWith(change());
            foreach (var name in _unsaved.Except(_unreadable).ToList())
            {
                try
                {
                    await store.SaveAsync(name, _months[name]);
                    _unsaved.Remove(name);
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    Errors.Report("history", exception);
                    break;
                }
            }
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
