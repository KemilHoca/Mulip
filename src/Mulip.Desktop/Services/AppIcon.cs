using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Mulip.Core.Preferences;
using Mulip.Desktop.Views;

namespace Mulip.Desktop.Services;

/// <summary>
/// Pencere, görev çubuğu ve tepsi simgesi: koyu zeminde logo işareti, seçilen vurgu renginde (özellik turu 2, 18. madde).
/// Program dosyasına gömülü simge (masaüstü kısayolu) değişmez.
/// </summary>
public static class AppIcon
{
    private static readonly int[] Sizes = [16, 24, 32, 48, 256];

    /// <summary>Son çizilen simge; aynı renk yeniden istenince baştan çizilmez.</summary>
    private static (string Accent, byte[] Bytes)? _last;

    /// <summary>Varsayılan renkte hazır dosya kullanılır; öteki renkler çizilir.</summary>
    public static WindowIcon Create(string accent) => accent == AccentColors.Default
        ? new WindowIcon(AssetLoader.Open(new Uri("avares://Mulip.Desktop/Assets/Mulip.ico")))
        : new WindowIcon(new MemoryStream(Drawn(accent)));

    private static byte[] Drawn(string accent)
    {
        if (_last?.Accent != accent)
        {
            using var stream = Draw(accent);
            _last = (accent, stream.ToArray());
        }

        return _last!.Value.Bytes;
    }

    /// <summary>Her boyu ayrı çizilmiş .ico; işletim sistemi küçük boyu büyüğünden küçültmez.</summary>
    public static MemoryStream Draw(string accent)
    {
        var images = Sizes.Select(size => Draw(accent, size)).ToList();
        var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write((short)0);
        writer.Write((short)1);
        writer.Write((short)Sizes.Length);
        var offset = 6 + (16 * Sizes.Length);
        foreach (var (size, image) in Sizes.Zip(images))
        {
            writer.Write((byte)(size % 256));
            writer.Write((byte)(size % 256));
            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(image.Length);
            writer.Write(offset);
            offset += image.Length;
        }

        images.ForEach(writer.Write);
        writer.Flush();
        stream.Position = 0;
        return stream;
    }

    private static byte[] Draw(string accent, int size)
    {
        using var bitmap = new RenderTargetBitmap(new PixelSize(size, size));
        using (var context = bitmap.CreateDrawingContext())
        {
            context.DrawRectangle(new SolidColorBrush(Color.Parse("#111827")), null, new Rect(0, 0, size, size), size * 0.21, size * 0.21);
            var area = LogoArt.MarkArea;
            var scale = size * 0.74 / area.Width;
            using var placed = context.PushTransform(Matrix.CreateTranslation(-area.Center.X, -area.Center.Y) * Matrix.CreateScale(scale, scale)
                * Matrix.CreateTranslation(size / 2.0, size / 2.0));
            LogoArt.DrawMark(context, new SolidColorBrush(Color.Parse(accent)), size > LogoArt.ShadeAbove);
        }

        using var image = new MemoryStream();
        bitmap.Save(image, PngBitmapEncoderOptions.Default);
        return image.ToArray();
    }
}
