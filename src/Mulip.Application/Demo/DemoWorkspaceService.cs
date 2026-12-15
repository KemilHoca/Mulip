using Mulip.Application.Library;

namespace Mulip.Application.Demo;

/// <summary>Demo alanını açar: örnek veriyi yalnız ilk kurulumda, sonra yalnız açık sıfırlama komutuyla yazar.</summary>
public sealed class DemoWorkspaceService(LibraryService library, IDemoWorkspaceMarker marker, TimeProvider clock)
{
    public async Task<LibraryOpenReport> OpenAsync(CancellationToken cancellationToken = default)
    {
        var report = await library.LoadAsync(cancellationToken);
        if (report.State != LibraryState.Ready || marker.Exists())
        {
            return report;
        }

        // İşaret yok ama kütüphane varsa kullanıcı verisidir; örnek veriyle ezilmez.
        if (!report.FileFound)
        {
            var seeded = await library.ReplaceAllAsync(DemoSeed.Create(clock.GetUtcNow()));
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

    public Task<LibraryResult> ResetAsync() => library.ReplaceAllAsync(DemoSeed.Create(clock.GetUtcNow()));
}
