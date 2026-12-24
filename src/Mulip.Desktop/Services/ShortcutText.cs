namespace Mulip.Desktop.Services;

/// <summary>Metinlerde geçen kısayolları macOS'un tuşlarıyla yazar; kısayolların kendisi Avalonia'nın sistem ayarından gelir.</summary>
public static class ShortcutText
{
    public static string For(string text, bool isMac) =>
        !isMac ? text : text
            .Replace("Ctrl+Y", "Cmd+Shift+Z", StringComparison.Ordinal)
            .Replace("Ctrl+← →", "Option+← →", StringComparison.Ordinal)
            .Replace("Ctrl+Tab", "Control+Tab", StringComparison.Ordinal)
            .Replace("Ctrl", "Cmd", StringComparison.Ordinal)
            .Replace("Alt+← →", "Cmd+← →", StringComparison.Ordinal)
            .Replace("Alt+", "Option+", StringComparison.Ordinal);

    public static string For(string text) => For(text, OperatingSystem.IsMacOS());
}
