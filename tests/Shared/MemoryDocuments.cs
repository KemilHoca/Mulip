using Mulip.Application.Storage;

namespace Mulip.Tests.Shared;

/// <summary>Belgeleri bellekte tutar; yazma hatası ve bozuk belge taklit edilebilir.</summary>
internal sealed class MemoryDocuments : IDocumentStore
{
    public Dictionary<string, object> All { get; } = [];

    public HashSet<string> Damaged { get; } = [];

    public List<string> Preserved { get; } = [];

    public int SaveCount { get; private set; }

    public bool FailsToSave { get; set; }

    public Task<T?> ReadAsync<T>(string name, CancellationToken cancellationToken = default)
        where T : class =>
        Damaged.Contains(name) ? throw new InvalidDataException(name) : Task.FromResult(All.GetValueOrDefault(name) as T);

    public Task SaveAsync<T>(string name, T value, CancellationToken cancellationToken = default)
        where T : class
    {
        if (FailsToSave)
        {
            throw new IOException("Disk dolu.");
        }

        SaveCount++;
        All[name] = value;
        return Task.CompletedTask;
    }

    public Task PreserveAsync(string name)
    {
        Preserved.Add(name);
        Damaged.Remove(name);
        All.Remove(name);
        return Task.CompletedTask;
    }

    public IReadOnlyList<string> List(string prefix) =>
        [.. All.Keys.Concat(Damaged).Where(name => name.StartsWith(prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
}
