using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;

namespace Mulip.Application.Demo;

/// <summary>Demo alanını açar: örnek veriyi yalnız ilk kurulumda, sonra yalnız açık sıfırlama komutuyla yazar.</summary>
public sealed class DemoWorkspaceService(
    IWorkspace workspace, LibraryService library, IDemoWorkspaceMarker marker, IDemoMedia media, TimeProvider clock)
{
    public async Task<LibraryOpenReport> OpenAsync(CancellationToken cancellationToken = default)
    {
        EnsureDemo();
        var report = await library.LoadAsync(cancellationToken);
        if (report.State != LibraryState.Ready || marker.Exists())
        {
            return report;
        }

        // İşaret yok ama kütüphane varsa kullanıcı verisidir; örnek veriyle ezilmez.
        if (!report.FileFound)
        {
            var seeded = await SeedAsync(cancellationToken);
            if (!seeded.Succeeded)
            {
                return report;
            }
        }

        try
        {
            await marker.CreateAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Kütüphane dosyası artık var; işaret sonraki açılışta yeniden denenir ve veri ezilmez.
        }

        return report;
    }

    public Task<LibraryResult> ResetAsync()
    {
        EnsureDemo();
        return SeedAsync(CancellationToken.None);
    }

    /// <summary>Önce melodiler, sonra onları gösteren kayıtlar yazılır; kütüphanede dosyası olmayan şarkı oluşmaz.</summary>
    private async Task<LibraryResult> SeedAsync(CancellationToken cancellationToken)
    {
        var files = await InstallMediaAsync(cancellationToken);
        var result = await library.ReplaceAllAsync(DemoSeed.Create(clock.GetUtcNow(), files));
        if (!result.Succeeded)
        {
            Delete(files.Values);
        }

        return result;
    }

    private async Task<IReadOnlyDictionary<string, DemoMediaFiles>> InstallMediaAsync(CancellationToken cancellationToken)
    {
        var installed = new Dictionary<string, DemoMediaFiles>();
        if (workspace.Media is not { } store)
        {
            return installed;
        }

        try
        {
            foreach (var track in media.Tracks)
            {
                var files = new DemoMediaFiles(track, Guid.NewGuid(), Guid.NewGuid(), SizeBytes: 0);
                installed[track.Name] = files;
                await using (var artwork = media.OpenArtwork(track))
                {
                    await CopyAsync(artwork, MediaKind.Artwork, files.ArtworkId, ".jpg");
                }

                await using var audio = media.OpenAudio(track);
                await CopyAsync(audio, MediaKind.Audio, files.AudioId, ".flac");
                installed[track.Name] = files with { SizeBytes = audio.Length };
            }

            return installed;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Disk dolu olsa bile demo açılır; kayıtlar yalnız sessiz olur.
            Delete(installed.Values);
            return new Dictionary<string, DemoMediaFiles>();
        }

        async Task CopyAsync(Stream source, MediaKind kind, Guid id, string extension)
        {
            var workFile = store.CreateWorkFile(extension);
            await using (var target = File.Create(workFile))
            {
                await source.CopyToAsync(target, cancellationToken);
            }

            store.Commit(workFile, kind, id);
        }
    }

    private void Delete(IEnumerable<DemoMediaFiles> files)
    {
        foreach (var file in files)
        {
            workspace.Media?.Delete(MediaKind.Audio, file.AudioId);
            workspace.Media?.Delete(MediaKind.Artwork, file.ArtworkId);
        }
    }

    /// <summary>Son savunma: örnek veri hiçbir koşulda gerçek hesaba yazılamaz.</summary>
    private void EnsureDemo()
    {
        if (!workspace.IsDemo)
        {
            throw new InvalidOperationException("Demo işlemi gerçek hesapta çalıştırılamaz.");
        }
    }
}
