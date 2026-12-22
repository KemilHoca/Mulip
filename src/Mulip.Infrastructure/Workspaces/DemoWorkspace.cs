using System.Text.Json;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Storage;
using Mulip.Application.Videos;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Infrastructure.Accounts;
using Mulip.Infrastructure.Library;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Playback;
using Mulip.Infrastructure.Preferences;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Workspaces;

/// <summary>
/// Şifresiz demo alanı. Yalnız <c>Demo</c> klasörünün yollarını bilir; hesap kayıt defterine, anahtarlara ve
/// hesap klasörlerine erişimi yoktur.
/// </summary>
public sealed class DemoWorkspace(MulipDataPaths paths) : IWorkspace, IWorkspaceInspector, IIntegrityStore
{
    public bool IsDemo => true;

    IMediaStore? IWorkspace.Media => Media;

    public ILibraryRepository Library { get; } = new JsonLibraryRepository(paths);

    public IPreferencesStore Preferences { get; } = new JsonPreferencesStore(paths.DemoSettingsFile);

    public IMediaStore Media { get; } = new DemoMediaStore(paths);

    public IFileStore Artwork { get; } = new DemoFileStore(paths.DemoArtworkDirectory, ".jpg");

    public IFileStore Lyrics { get; } = new DemoFileStore(paths.DemoLyricsDirectory, ".json");

    public IVideoStore Videos { get; } = new DemoVideoStore(paths);

    IVideoStore? IWorkspace.Videos => Videos;

    public IPlaybackStateStore PlaybackState { get; } = new JsonPlaybackStateStore(paths.DemoPlaybackFile);

    public IDocumentStore Documents { get; } = new JsonDocumentStore(paths.DemoDirectory);

    public IWorkspaceInspector Inspector => this;

    public IIntegrityStore IntegrityHistory => this;

    public IReadOnlyList<IntegrityFinding> TakeStartupFindings() => [];

    public Task<IReadOnlyList<IntegrityFinding>> InspectAllAsync(CancellationToken cancellationToken = default) =>
        PlainFolderInspector.InspectAsync(paths.Demo, Media, Videos, Artwork, Lyrics, photoId: null, cancellationToken);

    public Task<StorageUsage> MeasureAsync(CancellationToken cancellationToken = default) => Task.Run(
        () => StorageMeter.Measure(paths.DemoDirectory, AccountFilesWalker.List(paths.DemoDirectory, _ => true).Own), cancellationToken);

    async Task<IntegrityHistory> IIntegrityStore.LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            var content = await File.ReadAllBytesAsync(paths.DemoIntegrityFile, cancellationToken).ConfigureAwait(false);
            return JsonSerializer.Deserialize<IntegrityHistory>(content, MulipJson.Options) ?? Application.Integrity.IntegrityHistory.Empty;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return Application.Integrity.IntegrityHistory.Empty;
        }
    }

    Task IIntegrityStore.SaveAsync(IntegrityHistory history, CancellationToken cancellationToken) =>
        AtomicFileWriter.WriteAsync(
            paths.DemoIntegrityFile, JsonSerializer.SerializeToUtf8Bytes(history, MulipJson.Options), cancellationToken);
}
