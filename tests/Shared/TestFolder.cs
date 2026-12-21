namespace Mulip.Tests.Shared;

internal static class TestFolder
{
    /// <summary>
    /// Testin geçici klasörünü siler. Durdurulan FFmpeg'in dosyası veya yeni yazılan büyük bir dosya Windows'ta kısa süre
    /// kilitli kalabildiği için birkaç kez denenir.
    /// </summary>
    public static void Delete(string folder)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
                return;
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException && attempt < 20)
            {
                Thread.Sleep(250);
            }
        }
    }
}
