using Mulip.Application.Library;
using Mulip.Application.Workspaces;

namespace Mulip.Application.Demo;

/// <summary>Demo alanını açar: örnek veriyi yalnız ilk kurulumda, sonra yalnız açık sıfırlama komutuyla yazar.</summary>
public sealed class DemoWorkspaceService(
    IWorkspace workspace, LibraryService library, IDemoWorkspaceMarker marker, TimeProvider clock)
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

    public Task<LibraryResult> ResetAsync()
    {
        EnsureDemo();
        return library.ReplaceAllAsync(DemoSeed.Create(clock.GetUtcNow()));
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
