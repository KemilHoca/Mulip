using Mulip.Application.Diagnostics;

namespace Mulip.Application.Storage;

/// <summary>Dönüştürme sırasında oluşan geçici dosyalar.</summary>
internal static class WorkFile
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// Geçici dosyayı siler. Windows, durdurulan FFmpeg'in dosyasını süreç bittikten sonra da kısa süre kilitli
    /// tutabilir (0,3 saniyeye kadar ölçüldü); bu yüzden silme birkaç kez denenir. Yine silinemezse hata kaydedilir.
    /// </summary>
    public static async Task DeleteAsync(string? path, string area)
    {
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        for (var waited = TimeSpan.Zero; ; waited += Pause)
        {
            try
            {
                File.Delete(path);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                if (exception is DirectoryNotFoundException)
                {
                    return;
                }

                if (waited >= Patience)
                {
                    Errors.Report(area, exception);
                    return;
                }
            }

            await Task.Delay(Pause).ConfigureAwait(false);
        }
    }
}
