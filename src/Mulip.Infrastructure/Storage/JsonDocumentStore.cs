using System.Text.Json;
using Mulip.Application.Storage;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Storage;

/// <summary>Demo alanının şifresiz belgeleri. Geçmiş <c>History/2026/12.json</c> gibi aylık dosyalardadır.</summary>
public sealed class JsonDocumentStore(string folder) : IDocumentStore
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Adı verilen JSON belgesini okur. Dosya yoksa null döner; bozuksa veya daha yeni sürümle yazılmışsa hata fırlatır, böylece çağıran üzerine yazmaz.</summary>
    public async Task<T?> ReadAsync<T>(string name, CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            return VaultDocument<T>.Parse(await File.ReadAllBytesAsync(PathOf(name), cancellationToken).ConfigureAwait(false));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
        catch (Exception exception) when (exception is JsonException or NewerFormatException)
        {
            throw new InvalidDataException($"Belge okunamadı: {name}", exception);
        }
    }

    /// <summary>Belgeyi <see cref="AtomicFileWriter"/> ile güvenli yazar: kesinti olursa eski geçerli dosya yerinde kalır.</summary>
    public async Task SaveAsync<T>(string name, T value, CancellationToken cancellationToken = default)
        where T : class
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await AtomicFileWriter.WriteAsync(PathOf(name), VaultDocument<T>.Serialize(value), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>Bozuk belgeyi silmek yerine tarihli bir adla kenara ayırır; kullanıcı verisi kaybolmaz.</summary>
    public Task PreserveAsync(string name)
    {
        var path = PathOf(name);
        if (File.Exists(path))
        {
            File.Move(path, Path.ChangeExtension(path, $".corrupt-{DateTime.UtcNow:yyyyMMdd'T'HHmmssfff'Z'}.json"));
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<string> List(string prefix)
    {
        if (prefix != DocumentNames.HistoryPrefix)
        {
            return File.Exists(PathOf(prefix)) ? [prefix] : [];
        }

        var root = Path.Combine(folder, "History");
        return Directory.Exists(root)
            ? [.. Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
                .Select(file => $"{prefix}{Path.GetFileName(Path.GetDirectoryName(file))}-{Path.GetFileNameWithoutExtension(file)}")
                .Where(name => name.Length == prefix.Length + 7)
                .Order(StringComparer.Ordinal)]
            : [];
    }

    private string PathOf(string name) => name.StartsWith(DocumentNames.HistoryPrefix, StringComparison.Ordinal)
        ? Path.Combine(folder, "History", name.Substring(DocumentNames.HistoryPrefix.Length, 4), $"{name[^2..]}.json")
        : Path.Combine(folder, $"{name}.json");
}
