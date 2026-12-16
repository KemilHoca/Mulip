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
        var now = clock.GetUtcNow();
        var extras = new DemoExtras(workspace, media, now);
        var result = await library.ReplaceAllAsync(await extras.AddAsync(DemoSeed.Create(now, files), cancellationToken));
        if (!result.Succeeded)
        {
            Delete(files.Values);
            extras.Delete();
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
                using (var artwork = new MemoryStream())
                {
                    await using var source = media.OpenArtwork(track);
                    await source.CopyToAsync(artwork, cancellationToken);
                    workspace.Artwork.Save(files.ArtworkId, artwork.ToArray());
                }

                await using var audio = media.OpenAudio(track);
                var workFile = store.CreateWorkFile(".flac");
                await using (var target = File.Create(workFile))
                {
                    await audio.CopyToAsync(target, cancellationToken);
                }

                store.Commit(workFile, files.AudioId);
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
    }

    private void Delete(IEnumerable<DemoMediaFiles> files)
    {
        foreach (var file in files)
        {
            workspace.Media?.Delete(file.AudioId);
            workspace.Artwork.Delete(file.ArtworkId);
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
