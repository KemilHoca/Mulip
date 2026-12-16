using System.Text.Json;
using Mulip.Application.Playback;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Playback;

/// <summary>Demo alanının oynatma durumu. Bozulursa kuyruk boş başlar; müzik ve kütüphane etkilenmez.</summary>
public sealed class JsonPlaybackStateStore(string file) : IPlaybackStateStore
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public async Task<PlaybackState> LoadAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(file, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<PlaybackState>(content, MulipJson.Options) is { } state && state.IsValid()
                ? state
                : PlaybackState.Default;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return PlaybackState.Default;
        }
    }

    public async Task SaveAsync(PlaybackState state, CancellationToken cancellationToken = default)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await AtomicFileWriter.WriteAsync(
                file, JsonSerializer.SerializeToUtf8Bytes(state, MulipJson.Options), cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _lock.Release();
        }
    }
}
