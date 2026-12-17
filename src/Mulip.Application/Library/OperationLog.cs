using Mulip.Application.Diagnostics;
using Mulip.Application.Storage;

namespace Mulip.Application.Library;

/// <summary>Kullanıcının yaptığı bir işlem.</summary>
/// <param name="Kind"><see cref="LibraryOperation"/> adı veya <see cref="OperationKinds"/> değeri. Metindir; yeni sürümün eklediği tür dosyayı bozuk göstermez.</param>
/// <param name="Name">Tek kaydı etkileyen işlemde kaydın o günkü adı.</param>
/// <param name="Step">Geri alınan veya yinelenen işlemin türü.</param>
public sealed record OperationRecord(
    Guid Id, DateTimeOffset At, string Kind, bool Succeeded, int Count = 0, string? Name = null, string? Step = null);

/// <summary>Geri alma yığınında bulunmayan işlem türleri.</summary>
public static class OperationKinds
{
    public const string Undo = "Undo";
    public const string Redo = "Redo";
    public const string Import = "Import";
    public const string DeletePermanently = "DeletePermanently";
    public const string EmptyTrash = "EmptyTrash";
    public const string Backup = "Backup";
    public const string Merge = "Merge";
    public const string ExportMusic = "ExportMusic";
    public const string MoveAccount = "MoveAccount";
    public const string RenewMasterKey = "RenewMasterKey";

    public static IReadOnlyList<string> All { get; } =
        [.. Enum.GetNames<LibraryOperation>(), Undo, Redo, Import, DeletePermanently, EmptyTrash, Backup, Merge, ExportMusic, MoveAccount, RenewMasterKey];
}

/// <summary>
/// Kalıcı işlem geçmişi: son 20 işlem, en fazla 30 gün (Belge 03 §17). Geri alma yığınından ayrıdır. Yazılamaması
/// işlemin kendisini etkilemez.
/// </summary>
public sealed class OperationLog(IDocumentStore store, TimeProvider clock)
{
    public const int Limit = 20;

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private IReadOnlyList<OperationRecord> _items = [];
    private bool _isLoaded;

    /// <summary>En yeni işlem başta.</summary>
    public IReadOnlyList<OperationRecord> Items => Trim(_items, clock.GetUtcNow());

    public event EventHandler? Changed;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            await LoadCoreAsync();
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public async Task AddAsync(string kind, bool succeeded, int count = 0, string? name = null, string? step = null)
    {
        await _lock.WaitAsync();
        try
        {
            if (!_isLoaded)
            {
                await LoadCoreAsync();
            }

            var now = clock.GetUtcNow();
            _items = Trim([new OperationRecord(Guid.NewGuid(), now, kind, succeeded, count, name, step), .. _items], now);
            if (_isLoaded)
            {
                await store.SaveAsync(DocumentNames.Operations, new OperationBook(_items));
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("operation-log", exception);
            // Bu oturumda görünür; sonraki işlemle birlikte yeniden yazılır.
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    internal static IReadOnlyList<OperationRecord> Trim(IEnumerable<OperationRecord> items, DateTimeOffset now) =>
        [.. items.Where(item => now - item.At < Lifetime).OrderByDescending(item => item.At).Take(Limit)];

    private async Task LoadCoreAsync()
    {
        try
        {
            _items = (await store.ReadAsync<OperationBook>(DocumentNames.Operations))?.Items ?? [];
            _isLoaded = true;
        }
        catch (InvalidDataException)
        {
            await store.PreserveAsync(DocumentNames.Operations);
            (_items, _isLoaded) = ([], true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("operation-log", exception);
            // Okunamayan dosyanın üzerine yazılmaz.
            _isLoaded = false;
        }
    }
}

public sealed record OperationBook(IReadOnlyList<OperationRecord> Items);
