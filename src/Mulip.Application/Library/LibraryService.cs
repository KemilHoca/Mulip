using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;

namespace Mulip.Application.Library;

public enum LibraryState
{
    NotLoaded,
    Ready,
    Corrupt,
    NewerVersion,
    Unavailable,
}

public enum LibraryError
{
    None,
    InvalidFields,
    NotFound,
    NotReady,
    SaveFailed,
    ChangedOutside,
    NameRequired,
    InvalidDate,
    GenreExists,

    /// <summary>Seçilen dosya okunabilir bir görsel değil veya kaydedilemedi.</summary>
    InvalidImage,

    /// <summary>Bir şarkıda en çok üç Canvas bulunabilir.</summary>
    TooManyCanvases,

    /// <summary>Korumalı profil (Unknown Artist) veya yerleşik tür değiştirilemez.</summary>
    Protected,

    /// <summary>Sonradan yapılan başka bir değişiklik yüzünden geri alınamıyor.</summary>
    CannotUndo,
}

public sealed record LibraryResult(LibraryError Error)
{
    public static LibraryResult Success { get; } = new(LibraryError.None);

    public bool Succeeded => Error == LibraryError.None;

    public IReadOnlyList<SongFieldError> FieldErrors { get; init; } = [];

    /// <summary>Eklenen, güncellenen veya geri yüklenen kaydın kimliği.</summary>
    public Guid? Id { get; init; }

    /// <summary>İşlemden etkilenen kayıt sayısı.</summary>
    public int Count { get; init; }

    /// <summary>Geri yüklenen şarkının sanatçısı artık yoktu; Unknown Artist'e bağlandı.</summary>
    public bool ArtistWasMissing { get; init; }

    /// <summary>Uygulanamayan bağ sayısı (ör. bu arada başka albüme konmuş şarkılar).</summary>
    public int Skipped { get; init; }

    /// <summary>İşlemin oluşturduğu sanatçı, albüm ve tür profilleri.</summary>
    public IReadOnlyList<Guid> CreatedProfiles { get; init; } = [];
}

public sealed record LibraryOpenReport(LibraryState State)
{
    public bool FileFound { get; init; }

    /// <summary>Saklama süresi dolduğu için bu açılışta kalıcı silinen öğe sayısı.</summary>
    public int ExpiredItems { get; init; }

    /// <summary>Sanatçısı bulunamadığı için Unknown Artist'e bağlanan şarkı sayısı.</summary>
    public int ReassignedSongs { get; init; }
}

/// <summary>
/// Kütüphane işlemlerinin tek giriş noktası. Her işlem önce diske kaydedilir; kayıt başarısızsa
/// ekrandaki kütüphane de değişmez, böylece ekran ile dosya birbirinden ayrılmaz.
/// </summary>
/// <param name="retentionDays">Çöp Kutusu'nun geçerli saklama süresi; 0 sınırsız.</param>
public sealed partial class LibraryService(
    ILibraryRepository repository,
    TimeProvider clock,
    IMediaStore? media = null,
    IFileStore? artwork = null,
    Func<int>? retentionDays = null,
    IFileStore? lyrics = null,
    IVideoStore? videos = null,
    OperationLog? operations = null) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private readonly LibraryHistory _history = new();

    /// <summary>Kayıttan çıkmış ama geri alma için henüz silinmemiş dosyalar.</summary>
    private readonly HashSet<ManagedFile> _unusedFiles = [];

    public LibraryData Current { get; private set; } = LibraryData.Empty;

    public LibraryState State { get; private set; }

    /// <summary>Dosya bozuksa geri dönülebilecek önceki sağlam sürüm.</summary>
    public LibraryData? PreviousVersion { get; private set; }

    public LibraryOperation? NextUndo => _history.NextUndo?.Operation;

    /// <summary>Geri alınacak adımın kendisi; mesajdaki düğmenin hâlâ o işleme ait olup olmadığı bununla anlaşılır.</summary>
    public object? UndoStep => _history.NextUndo;

    public LibraryOperation? NextRedo => _history.NextRedo?.Operation;

    public int RetentionDays => retentionDays?.Invoke() ?? TrashRules.DefaultRetentionDays;

    public event EventHandler? Changed;

    /// <summary>Kütüphane değişmeden geri alma sırası değişti (dinleme geçmişi veya Smart Mix işlemi).</summary>
    public event EventHandler? StepsChanged;

    /// <summary>Hesap kapanınca çözülmüş kayıtlar bellekte tutulmaz.</summary>
    public void Dispose()
    {
        _history.Clear();
        DeleteReleasedFiles();
        Current = LibraryData.Empty;
        PreviousVersion = null;
        State = LibraryState.NotLoaded;
    }

    /// <summary>
    /// Kütüphane dosyasını okur ve servisi kullanıma hazırlar.
    /// Dosya bozuksa servis "bozuk" durumda açılır ve kurtarma için önceki geçerli sürüm de okunur; hiçbir şey sessizce silinmez.
    /// Sanatçısı kaybolmuş şarkılar Unknown Artist'e bağlanır, saklama süresi dolan çöp kutusu öğeleri kalıcı silinir.
    /// Örnek: açılışta bir kez çağrılır; dönen rapordaki sayılar kullanıcıya bildirim olarak gösterilir.
    /// </summary>
    public async Task<LibraryOpenReport> LoadAsync(CancellationToken cancellationToken = default)
    {
        LibraryOpenReport report;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            _history.Clear();
            var result = await repository.LoadAsync(cancellationToken);
            State = result.Status switch
            {
                LibraryLoadStatus.Loaded or LibraryLoadStatus.NotFound => LibraryState.Ready,
                LibraryLoadStatus.Corrupt => LibraryState.Corrupt,
                LibraryLoadStatus.NewerVersion => LibraryState.NewerVersion,
                _ => LibraryState.Unavailable,
            };
            PreviousVersion = State == LibraryState.Corrupt
                ? await repository.LoadPreviousAsync(cancellationToken)
                : null;

            var (data, reassigned) = LibraryRepair.Apply(result.Data, clock.GetUtcNow());
            Current = data;
            report = new LibraryOpenReport(State)
            {
                FileFound = result.Status != LibraryLoadStatus.NotFound,
                ReassignedSongs = reassigned,
                ExpiredItems = State == LibraryState.Ready ? await RemoveExpiredAsync(cancellationToken) : 0,
            };
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return report;
    }

    /// <summary>Bütün kütüphaneyi değiştirir. Dosya bozuksa önce onun kopyası saklanır. Geri alınamaz.</summary>
    public async Task<LibraryResult> ReplaceAllAsync(LibraryData data)
    {
        await _lock.WaitAsync();
        try
        {
            if (State is not (LibraryState.Ready or LibraryState.Corrupt))
            {
                return new LibraryResult(LibraryError.NotReady);
            }

            var error = await TrySaveAsync(() => State == LibraryState.Corrupt
                ? repository.ReplaceCorruptAsync(data)
                : repository.SaveAsync(data));
            if (error != LibraryError.None)
            {
                return new LibraryResult(error);
            }

            _history.Clear();
            var before = Current;
            Current = data;
            DeleteUnusedFiles(before);
            State = LibraryState.Ready;
            PreviousVersion = null;
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return LibraryResult.Success;
    }

    /// <summary>Bozuk dosya yerine, kurtarma için saklanan önceki geçerli sürümü kütüphane yapar. Önceki sürüm yoksa NotFound döner.</summary>
    public Task<LibraryResult> RestorePreviousVersionAsync() => PreviousVersion is { } previous
        ? ReplaceAllAsync(LibraryRepair.Apply(previous, clock.GetUtcNow()).Data)
        : Task.FromResult(new LibraryResult(LibraryError.NotFound));

    /// <summary>Son işlemi geri alır; arada içe aktarılan şarkılar gibi ilgisiz değişiklikler korunur.</summary>
    public Task<LibraryResult> UndoAsync() => StepAsync(isUndo: true);

    /// <summary>Geri alınan son işlemi yeniden uygular; arada yapılan ilgisiz değişiklikler korunur.</summary>
    public Task<LibraryResult> RedoAsync() => StepAsync(isUndo: false);

    /// <summary>
    /// Kütüphane dosyasının dışında yapılmış bir işlemi geri alma sırasına ekler; böylece Ctrl+Z bütün işlemleri yapılış sırasıyla
    /// geri alır. Örnek: dinleme geçmişinden silme.
    /// </summary>
    public async Task AddOutsideStepAsync(LibraryOperation operation, int count, Func<Task<bool>> undo, Func<Task<bool>> redo)
    {
        await _lock.WaitAsync();
        try
        {
            _history.Add(new LibraryStep(operation, LibraryData.Empty, LibraryData.Empty) { Outside = new(count, undo, redo) });
            DeleteReleasedFiles();
        }
        finally
        {
            _lock.Release();
        }

        StepsChanged?.Invoke(this, EventArgs.Empty);
        await LogAsync(operation.ToString(), succeeded: true, count);
    }

    private Task<LibraryResult> StepAsync(bool isUndo) =>
        (isUndo ? _history.NextUndo : _history.NextRedo) is { Outside: not null } step ? OutsideStepAsync(step, isUndo) : LibraryStepAsync(isUndo);

    private async Task<LibraryResult> OutsideStepAsync(LibraryStep step, bool isUndo)
    {
        LibraryResult result;
        await _lock.WaitAsync();
        try
        {
            // Beklerken sıra değiştiyse başka bir işlem geri alınmaz.
            if (!ReferenceEquals(step, isUndo ? _history.NextUndo : _history.NextRedo))
            {
                return new LibraryResult(LibraryError.NotFound);
            }

            if (await (isUndo ? step.Outside!.Undo() : step.Outside!.Redo()))
            {
                (isUndo ? _history.MoveToRedo : (Action)_history.MoveToUndo)();
                result = LibraryResult.Success with { Count = step.Outside.Count };
            }
            else
            {
                result = new LibraryResult(LibraryError.SaveFailed);
            }
        }
        finally
        {
            _lock.Release();
        }

        StepsChanged?.Invoke(this, EventArgs.Empty);
        if (operations is not null)
        {
            await operations.AddAsync(isUndo ? OperationKinds.Undo : OperationKinds.Redo, result.Succeeded, result.Count, step: step.Operation.ToString());
        }

        return result;
    }

    private Task<LibraryResult> LibraryStepAsync(bool isUndo) => ChangeAsync((library, now) =>
    {
        if ((isUndo ? _history.NextUndo : _history.NextRedo) is not { Outside: null } step)
        {
            return Failed(LibraryError.NotFound);
        }

        var (from, to) = isUndo ? (step.After, step.Before) : (step.Before, step.After);
        var changed = LibraryRepair.Apply(LibraryDiff.Apply(library, from, to, now), now).Data;
        return changed.IsConsistent() ? Done(changed) : Failed(LibraryError.CannotUndo);
    }, saved: isUndo ? _history.MoveToRedo : _history.MoveToUndo, isUndo ? OperationKinds.Undo : OperationKinds.Redo);

    /// <summary>Geri alınabilen işlem.</summary>
    private Task<LibraryResult> ChangeAsync(
        LibraryOperation operation, Func<LibraryData, DateTimeOffset, (LibraryData? Data, LibraryResult Result)> change)
    {
        LibraryData? before = null;
        return ChangeAsync(
            (library, now) =>
            {
                before = library;
                return change(library, now);
            },
            saved: () => _history.Add(new LibraryStep(operation, before!, Current)),
            operation.ToString());
    }

    private async Task<LibraryResult> ChangeAsync(
        Func<LibraryData, DateTimeOffset, (LibraryData? Data, LibraryResult Result)> change, Action? saved = null, string? kind = null)
    {
        LibraryResult result;
        string? name = null;
        var step = (kind == OperationKinds.Undo ? NextUndo : kind == OperationKinds.Redo ? NextRedo : null)?.ToString();
        await _lock.WaitAsync();
        try
        {
            if (State != LibraryState.Ready)
            {
                return new LibraryResult(LibraryError.NotReady);
            }

            var now = clock.GetUtcNow();
            (var data, result) = change(Current, now);
            if (data is null || ReferenceEquals(data, Current))
            {
                return result;
            }

            data = LibraryDiff.WithTombstones(Current, data, now);
            var error = await TrySaveAsync(() => repository.SaveAsync(data));
            if (error != LibraryError.None)
            {
                result = new LibraryResult(error);
            }
            else
            {
                name = result is { Id: { } id, Count: <= 1 } ? data.NameOf(id) : null;
                var before = Current;
                Current = data;
                saved?.Invoke();
                DeleteUnusedFiles(before);
            }
        }
        finally
        {
            _lock.Release();
        }

        if (result.Succeeded)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        if (kind is not null && operations is not null)
        {
            await operations.AddAsync(kind, result.Succeeded, result.Count, name, step);
        }

        return result;
    }

    /// <summary>Kütüphane kaydını değiştirmeyen veya birçok kayıttan oluşan işi işlem geçmişine yazar.</summary>
    public Task LogAsync(string kind, bool succeeded, int count) => operations?.AddAsync(kind, succeeded, count) ?? Task.CompletedTask;

    private static async Task<LibraryError> TrySaveAsync(Func<Task> save)
    {
        try
        {
            await save();
            return LibraryError.None;
        }
        catch (LibraryChangedOutsideException)
        {
            return LibraryError.ChangedOutside;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("library-save", exception);
            return LibraryError.SaveFailed;
        }
    }

    /// <summary>
    /// Kayıttan çıkan dosyaları siler. Yalnız kayıt diske yazıldıktan sonra çağrılır. Geri alınabilecek işlemlerin
    /// görsel, söz ve videoları bekletilir. Silinemeyen dosya bütünlük kontrolünde "sahipsiz" olarak bildirilir.
    /// </summary>
    private void DeleteUnusedFiles(LibraryData before)
    {
        foreach (var id in before.AllMedia().Select(asset => asset.Id).Except(Current.AllMedia().Select(asset => asset.Id)))
        {
            media?.Delete(id);
        }

        _unusedFiles.UnionWith(before.AllFiles().Except(Current.AllFiles()));
        DeleteReleasedFiles();
    }

    private void DeleteReleasedFiles()
    {
        if (_unusedFiles.Count == 0)
        {
            return;
        }

        _unusedFiles.ExceptWith(Current.AllFiles());
        foreach (var file in _unusedFiles.Except(_history.Files()).ToList())
        {
            _ = file.Kind switch
            {
                ManagedFileKind.Artwork => artwork?.Delete(file.Id),
                ManagedFileKind.Lyrics => lyrics?.Delete(file.Id),
                _ => videos?.Delete(file.Kind, file.Id),
            };
            _unusedFiles.Remove(file);
        }
    }

    private static (LibraryData?, LibraryResult) Done(LibraryData library, Guid? id = null, int count = 1) =>
        (library, LibraryResult.Success with { Id = id, Count = count });

    private static (LibraryData?, LibraryResult) Failed(LibraryError error) => (null, new LibraryResult(error));

    private static (LibraryData?, LibraryResult) Invalid(IReadOnlyList<SongFieldError> errors) =>
        (null, new LibraryResult(LibraryError.InvalidFields) { FieldErrors = errors });
}
