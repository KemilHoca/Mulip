using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.UnitTests;

internal sealed class MemoryLibraryRepository : ILibraryRepository
{
    public LibraryLoadResult Stored { get; set; } = new(LibraryLoadStatus.NotFound, LibraryData.Empty);

    public LibraryData? Previous { get; set; }

    public Exception? SaveError { get; set; }

    public int SaveCount { get; private set; }

    public int CorruptReplacements { get; private set; }

    public Task<LibraryLoadResult> LoadAsync(CancellationToken cancellationToken = default) => Task.FromResult(Stored);

    public Task<LibraryData?> LoadPreviousAsync(CancellationToken cancellationToken = default) => Task.FromResult(Previous);

    public Task SaveAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        if (SaveError is not null)
        {
            return Task.FromException(SaveError);
        }

        SaveCount++;
        Stored = new(LibraryLoadStatus.Loaded, data);
        return Task.CompletedTask;
    }

    public Task ReplaceCorruptAsync(LibraryData data, CancellationToken cancellationToken = default)
    {
        CorruptReplacements++;
        Stored = new(LibraryLoadStatus.Loaded, data);
        return Task.CompletedTask;
    }
}
