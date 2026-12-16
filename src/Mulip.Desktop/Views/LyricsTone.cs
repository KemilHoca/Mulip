using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.Views;

/// <summary>
/// Söz alanının zemin rengi. Aktif satır beyaz, uzak satırlar siyah olduğu için zemin ikisiyle de en az 4,5:1 kontrast
/// veren tek parlaklıkta tutulur; kapaktan yalnız renk tonu alınır.
/// </summary>
public static class LyricsTone
{
    /// <summary>Beyazla 4,57:1, siyahla 4,6:1.</summary>
    private const double Luminance = 0.18;

    /// <summary>Kapak çok canlıysa göz yormasın diye griye yaklaştırılır.</summary>
    private const double MaxSaturation = 0.75;

    public static Color Default { get; } = From(Color.Parse("#00A878"));

    public static Color From(Color color)
    {
        double[] linear = [ToLinear(color.R), ToLinear(color.G), ToLinear(color.B)];
        var luminance = LuminanceOf(linear);
        if (luminance < 0.0005)
        {
            linear = [1, 1, 1];
            luminance = 1;
        }

        // Aynı parlaklıktaki griyle karıştırmak parlaklığı değiştirmez; taşan renk böyle sınıra sokulur.
        var scaled = linear.Select(channel => channel * Luminance / luminance).ToArray();
        var strength = Math.Min(MaxSaturation, scaled.Max() <= 1 ? 1 : (1 - Luminance) / (scaled.Max() - Luminance));
        var mixed = scaled.Select(channel => Luminance + ((channel - Luminance) * strength)).ToArray();
        return Color.FromRgb(ToByte(mixed[0]), ToByte(mixed[1]), ToByte(mixed[2]));
    }

    /// <returns>Kapağın ortalama renginden zemin; kapak yoksa veya okunamıyorsa varsayılan.</returns>
    public static Color From(ArtworkSource? source)
    {
        if (source is null || ArtworkView.TryDecode(source, 16) is not { } bitmap)
        {
            return Default;
        }

        using (bitmap)
        {
            var size = bitmap.PixelSize;
            var pixels = new byte[size.Width * size.Height * 4];
            var handle = GCHandle.Alloc(pixels, GCHandleType.Pinned);
            try
            {
                bitmap.CopyPixels(new PixelRect(size), handle.AddrOfPinnedObject(), pixels.Length, size.Width * 4);
            }
            finally
            {
                handle.Free();
            }

            var isRgba = bitmap.Format == Avalonia.Platform.PixelFormat.Rgba8888;
            var (red, green, blue) = (0.0, 0.0, 0.0);
            for (var i = 0; i < pixels.Length; i += 4)
            {
                red += ToLinear(pixels[i + (isRgba ? 0 : 2)]);
                green += ToLinear(pixels[i + 1]);
                blue += ToLinear(pixels[i + (isRgba ? 2 : 0)]);
            }

            var count = pixels.Length / 4;
            return From(Color.FromRgb(ToByte(red / count), ToByte(green / count), ToByte(blue / count)));
        }
    }

    /// <summary>WCAG kontrast oranı.</summary>
    public static double Contrast(Color first, Color second)
    {
        var (a, b) = (LuminanceOf([ToLinear(first.R), ToLinear(first.G), ToLinear(first.B)]),
            LuminanceOf([ToLinear(second.R), ToLinear(second.G), ToLinear(second.B)]));
        return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
    }

    private static double LuminanceOf(double[] linear) => (0.2126 * linear[0]) + (0.7152 * linear[1]) + (0.0722 * linear[2]);

    private static double ToLinear(byte value)
    {
        var channel = value / 255.0;
        return channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);
    }

    private static byte ToByte(double linear) => (byte)Math.Round(255 * Math.Clamp(
        linear <= 0.0031308 ? linear * 12.92 : (1.055 * Math.Pow(linear, 1 / 2.4)) - 0.055, 0, 1));
}
