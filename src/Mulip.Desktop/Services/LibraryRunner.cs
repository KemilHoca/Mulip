using Mulip.Application.Library;

namespace Mulip.Desktop.Services;

/// <summary>Kütüphane işlemini çalıştırır; başarılıysa "Geri al" düğmeli mesajı, değilse nedenini gösterir.</summary>
public sealed class LibraryRunner(LibraryService library, NotificationService notifications, LocalizationService localization)
{
    public async Task<bool> RunAsync(Func<Task<LibraryResult>> change, Func<LibraryResult, string> describe)
    {
        var result = await SaveAsync(change);
        if (result.Succeeded)
        {
            notifications.ShowUndo(describe(result));
        }
        else
        {
            notifications.ShowError(localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }

        return result.Succeeded;
    }

    /// <summary>Dosya dışarıda değiştiyse güncel hâli yüklenir; işlem tekrarlanmaz, kullanıcıya bildirilir.</summary>
    public async Task<LibraryResult> SaveAsync(Func<Task<LibraryResult>> change)
    {
        var result = await change();
        if (result.Error == LibraryError.ChangedOutside)
        {
            await library.LoadAsync();
        }

        return result;
    }
}
