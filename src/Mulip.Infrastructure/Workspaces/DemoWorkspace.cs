using System.Text.Json;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Infrastructure.Library;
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

    public ILibraryRepository Library { get; } = new JsonLibraryRepository(paths);

    public IPreferencesStore Preferences { get; } = new JsonPreferencesStore(paths.DemoSettingsFile);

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
