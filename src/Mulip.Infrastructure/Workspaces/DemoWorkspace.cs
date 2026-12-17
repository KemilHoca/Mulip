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

    public async Task<IReadOnlyList<IntegrityFinding>> InspectAllAsync(CancellationToken cancellationToken = default)
    {
        // Ayrı bir okuyucu kullanılır; açık kütüphanenin "son bilinen içerik" bilgisi değişmez.
        var reader = new JsonLibraryRepository(paths);
        var findings = new List<IntegrityFinding>();
        var library = await reader.LoadAsync(cancellationToken).ConfigureAwait(false);
        if (library.Status == LibraryLoadStatus.Corrupt)
        {
            findings.Add(Untouched(IntegrityProblem.DamagedFile, paths.DemoLibraryFile));
        }
        else if (library.Status == LibraryLoadStatus.Unavailable)
        {
            throw new IOException("Demo kütüphanesi okunamadı.");
        }

        if (File.Exists(paths.DemoPreviousLibraryFile)
            && await reader.LoadPreviousAsync(cancellationToken).ConfigureAwait(false) is null)
        {
            findings.Add(Untouched(IntegrityProblem.DamagedFile, paths.DemoPreviousLibraryFile));
        }

        if (library.Status == LibraryLoadStatus.Loaded)
        {
            findings.AddRange(await Task.Run(() => InspectMedia(library.Data), cancellationToken).ConfigureAwait(false));
        }

        return findings;
    }

    /// <summary>Müzik ve video dosyalarının varlığını ve boyutunu kayıtla karşılaştırır. Hiçbir dosyayı silmez.</summary>
    private List<IntegrityFinding> InspectMedia(LibraryData library)
    {
        var findings = new List<IntegrityFinding>();
        foreach (var media in library.AllMedia())
        {
            var file = new FileInfo(Media.PathOf(media.Id));
            if (!file.Exists || file.Length != media.Archive.SizeBytes)
            {
                findings.Add(Untouched(IntegrityProblem.MissingMedia, file.Name));
            }
        }

        var audioIds = library.AllMedia().Select(media => media.Id).ToHashSet();
        findings.AddRange(Media.List().Where(id => !audioIds.Contains(id))
            .Select(id => Untouched(IntegrityProblem.OrphanedMedia, Media.PathOf(id))));
        foreach (var kind in (ManagedFileKind[])[ManagedFileKind.Video, ManagedFileKind.Canvas])
        {
            var sizes = kind == ManagedFileKind.Video
                ? library.AllVideos().ToDictionary(video => video.Id, video => video.Info.SizeBytes)
                : library.AllCanvases().ToDictionary(canvas => canvas.Id, canvas => canvas.Info.SizeBytes);
            findings.AddRange(sizes.Select(pair => (new FileInfo(Videos.PathOf(kind, pair.Key)), Size: pair.Value))
                .Where(pair => !pair.Item1.Exists || pair.Item1.Length != pair.Size)
                .Select(pair => Untouched(IntegrityProblem.MissingVideo, pair.Item1.Name)));
            findings.AddRange(Videos.List(kind).Where(id => !sizes.ContainsKey(id))
                .Select(id => Untouched(IntegrityProblem.OrphanedMedia, Videos.PathOf(kind, id))));
        }

        findings.AddRange(FileInspector.Inspect(Artwork, Lyrics, library));
        return findings;
    }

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

    private static IntegrityFinding Untouched(IntegrityProblem problem, string path) =>
        new(problem, IntegrityAction.LeftUntouched, Path.GetFileName(path));
}
