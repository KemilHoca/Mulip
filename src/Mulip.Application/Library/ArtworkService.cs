using Mulip.Application.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Workspaces;

namespace Mulip.Application.Library;

/// <summary>Kullanıcının seçtiği görseli JPG'ye çevirip çalışma alanına kopyalar. Kaynak dosya değişmez.</summary>
public sealed class ArtworkService(IWorkspace workspace, IArtworkProcessor processor)
{
    public IFileStore Store => workspace.Artwork;

    /// <returns>Kaydedilen görselin kimliği; dosya görsel değilse veya yazılamadıysa <c>null</c>.</returns>
    public Task<Guid?> ImportAsync(string path) => Task.Run<Guid?>(() =>
    {
        try
        {
            if (processor.ToJpeg(File.ReadAllBytes(path)) is not { } jpeg)
            {
                return null;
            }

            var id = Guid.NewGuid();
            Store.Save(id, jpeg);
            return id;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Errors.Report("artwork-save", exception);
            return null;
        }
    });

    /// <summary>
    /// Görseli kaydeder ve onu kullanan kütüphane işlemini çalıştırır. İşlem başarısızsa görsel geri silinir; sahipsiz
    /// dosya kalmaz.
    /// </summary>
    /// <param name="path">Boşsa görsel değişmeden işlem çalışır.</param>
    public async Task<LibraryResult> ApplyAsync(string? path, Func<Guid?, Task<LibraryResult>> change)
    {
        if (path is null)
        {
            return await change(null);
        }

        if (await ImportAsync(path) is not { } id)
        {
            return new LibraryResult(LibraryError.InvalidImage);
        }

        var result = await change(id);
        if (!result.Succeeded)
        {
            Store.Delete(id);
        }

        return result;
    }
}
