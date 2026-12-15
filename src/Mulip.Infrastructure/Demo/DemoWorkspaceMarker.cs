using System.Text.Json;
using Mulip.Application.Demo;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Demo;

public sealed class DemoWorkspaceMarker(MulipDataPaths paths, TimeProvider clock) : IDemoWorkspaceMarker
{
    public bool Exists() => File.Exists(paths.DemoMarkerFile);

    public Task CreateAsync(CancellationToken cancellationToken = default) => AtomicFileWriter.WriteAsync(
        paths.DemoMarkerFile,
        JsonSerializer.SerializeToUtf8Bytes(new { schemaVersion = 1, createdAt = clock.GetUtcNow() }),
        cancellationToken);
}
