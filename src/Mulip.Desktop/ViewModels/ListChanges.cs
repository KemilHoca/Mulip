namespace Mulip.Desktop.ViewModels;

internal static class ListChanges
{
    /// <summary>
    /// İçerik aynıysa eski liste kalır. Böylece arka planda yenilenen sayfada satırlar yeniden kurulmaz; kaydırma, seçim ve
    /// o anda yapılan tıklama kaybolmaz.
    /// </summary>
    public static IReadOnlyList<T> Keep<T>(this IReadOnlyList<T> old, IReadOnlyList<T> fresh) => fresh.SequenceEqual(old) ? old : fresh;
}
