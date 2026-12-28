using System.Text.Json;
using Mulip.Application.Import;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Media;

public sealed class JsonImportSessionStore(string file) : IImportSessionStore
{
    public async Task<ImportSession?> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
            var session = JsonSerializer.Deserialize<ImportSession>(content, MulipJson.Options);
            return session is { SchemaVersion: 1 } && session.Items.All(item => item is not null) ? session : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public Task SaveAsync(ImportSession session, CancellationToken cancellationToken = default) => AtomicFileWriter.WriteAsync(
        file, JsonSerializer.SerializeToUtf8Bytes(session, MulipJson.Options), cancellationToken);

    public Task DeleteAsync()
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }

        return Task.CompletedTask;
    }
}
