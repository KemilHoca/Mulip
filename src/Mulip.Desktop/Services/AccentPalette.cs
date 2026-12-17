using Avalonia.Media;
using Mulip.Desktop.Views;

namespace Mulip.Desktop.Services;

/// <param name="Accent">Düğme zemini ve vurgular.</param>
/// <param name="Hover">Düğmenin üzerine gelinince.</param>
/// <param name="Text">Vurgu renginde yazı ve simge.</param>
/// <param name="OnAccent">Vurgu zemininin üstündeki yazı.</param>
public sealed record AccentShades(Color Accent, Color Hover, Color Text, Color OnAccent);

/// <summary>
/// Kullanıcının seçtiği renkten, temada okunan tonları üretir. Renk tonu korunur; yalnız gerektiği kadar açılır veya koyulur.
/// </summary>
public static class AccentPalette
{
    private static readonly Color DarkInk = Color.Parse("#0B1220");

    /// <param name="surfaces">Vurgu renginin yazı olarak göründüğü zeminler.</param>
    /// <param name="textContrast">Yazının zeminle en az kontrastı (WCAG AA 4,5; yüksek kontrastta 7).</param>
    public static AccentShades For(Color chosen, bool isDark, IReadOnlyList<Color> surfaces, double textContrast = 4.5)
    {
        // Düğme, zeminden ayırt edilebilmeli: çok yakın bir renk seçilirse biraz uzaklaştırılır.
        var accent = Away(chosen, isDark, surfaces, 2.4);
        var onAccent = LyricsTone.Contrast(accent, DarkInk) >= LyricsTone.Contrast(accent, Colors.White) ? DarkInk : Colors.White;
        return new AccentShades(
            accent,
            Mix(accent, onAccent == DarkInk ? Colors.White : Colors.Black, 0.12),
            Away(chosen, isDark, surfaces, textContrast),
            onAccent);
    }

    public static Color Mix(Color color, Color other, double amount) => Color.FromRgb(
        Mix(color.R, other.R, amount), Mix(color.G, other.G, amount), Mix(color.B, other.B, amount));

    /// <summary>Koyu temada beyaza, açık temada siyaha doğru, istenen kontrasta ulaşana kadar.</summary>
    private static Color Away(Color color, bool isDark, IReadOnlyList<Color> surfaces, double contrast)
    {
        for (var amount = 0.0; amount < 1; amount += 0.02)
        {
            var candidate = Mix(color, isDark ? Colors.White : Colors.Black, amount);
            if (surfaces.All(surface => LyricsTone.Contrast(candidate, surface) >= contrast))
            {
                return candidate;
            }
        }

        return isDark ? Colors.White : Colors.Black;
    }

    private static byte Mix(byte from, byte to, double amount) => (byte)Math.Round(from + ((to - from) * amount));
}
