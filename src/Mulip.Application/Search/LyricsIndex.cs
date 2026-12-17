using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Storage;
using Mulip.Application.Workspaces;

namespace Mulip.Application.Search;

/// <param name="Texts">Söz dosyasının kimliğine göre düz metin.</param>
public sealed record LyricsIndexDocument(IReadOnlyDictionary<Guid, string> Texts);

/// <summary>
/// Söz metinlerinin arama dizini. Türetilmiş veridir: yoksa, bozuksa veya eksikse söz dosyalarından yeniden kurulur.
/// Söz dosyaları değişmez, her kayıt yeni kimlik aldığı için dizinin eskidiği kimlikten anlaşılır.
/// </summary>
public sealed class LyricsIndex(IWorkspace workspace, LibraryService library)
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<Guid, string>? _texts;

    /// <summary>Aranabilir satırlar; satırlar hazır katlanmış hâliyle tutulur.</summary>
    public IReadOnlyDictionary<Guid, IReadOnlyList<(string Line, string Folded)>> Lines { get; private set; } =
        new Dictionary<Guid, IReadOnlyList<(string, string)>>();

    /// <summary>İlk kurulum bitti; öncesinde arama yalnız adlarda çalışır.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Son değişiklik diske yazılamadı; bellektekiyle aramaya devam edilir ve yeniden denenir.</summary>
    public bool IsStale { get; private set; }

    public event EventHandler? Changed;

    /// <summary>Kütüphane değiştikçe çağrılır; yalnız eksik metinler okunur.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (library.State != LibraryState.Ready)
            {
                return;
            }

            _texts ??= await LoadAsync(cancellationToken);
            var wanted = library.Current.Lyrics.Select(lyrics => lyrics.TextId).ToHashSet();
            var missing = wanted.Where(id => !_texts.ContainsKey(id)).ToList();
            var obsolete = _texts.Keys.Where(id => !wanted.Contains(id)).ToList();
            var added = missing.Count == 0 ? [] : await Task.Run(() => missing
                .Select(id => (Id: id, Text: LyricsService.Read(workspace.Lyrics, id)?.ToPlainText()))
                .Where(pair => pair.Text is not null).ToList(), cancellationToken);
            foreach (var (id, text) in added)
            {
                _texts[id] = text!;
            }

            obsolete.ForEach(id => _texts.Remove(id));
            if (added.Count > 0 || obsolete.Count > 0 || IsStale)
            {
                await SaveAsync(cancellationToken);
            }

            if (added.Count > 0 || obsolete.Count > 0 || !IsReady)
            {
                var texts = _texts;
                Lines = await Task.Run(() => Fold(texts, Lines), cancellationToken);
            }

            IsReady = true;
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static Dictionary<Guid, IReadOnlyList<(string, string)>> Fold(
        Dictionary<Guid, string> texts, IReadOnlyDictionary<Guid, IReadOnlyList<(string Line, string Folded)>> old) =>
        texts.ToDictionary(pair => pair.Key, pair => old.GetValueOrDefault(pair.Key)
            ?? [.. pair.Value.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => (line, SearchText.Fold(line)))]);

    private async Task<Dictionary<Guid, string>> LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            return (await workspace.Documents.ReadAsync<LyricsIndexDocument>(DocumentNames.SearchIndex, cancellationToken))?.Texts is { } texts
                && !texts.Values.Contains(null)
                    ? new(texts)
                    : [];
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            // Kaynak veri değildir; kenara ayrılmaz, yeniden kurulur.
            return [];
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await workspace.Documents.SaveAsync(DocumentNames.SearchIndex, new LyricsIndexDocument(new Dictionary<Guid, string>(_texts!)), cancellationToken);
            IsStale = false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            IsStale = true;
        }
    }
}
