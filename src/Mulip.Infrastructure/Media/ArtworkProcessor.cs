using Mulip.Application.Import;
using SkiaSharp;

namespace Mulip.Infrastructure.Media;

public sealed class ArtworkProcessor : IArtworkProcessor
{
    private const int JpegQuality = 92;

    /// <summary>Küçük dosyada dev boyut bildiren görseller belleği tüketmesin.</summary>
    private const long MaxPixels = 100_000_000;

    public byte[]? ToJpeg(byte[] image)
    {
        using var data = SKData.CreateCopy(image);
        using var codec = SKCodec.Create(data);
        if (codec is null || codec.Info.Width <= 0 || codec.Info.Height <= 0
            || (long)codec.Info.Width * codec.Info.Height > MaxPixels)
        {
            return null;
        }

        // Animasyonda yalnız ilk kare çözülür. sRGB'ye dönüştürülür; renk profili taşınmadan renk korunur.
        var info = new SKImageInfo(
            codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        using var decoded = new SKBitmap(info);
        if (codec.GetPixels(info, decoded.GetPixels()) is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        var isRotated = codec.EncodedOrigin
            is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var (width, height) = isRotated ? (info.Height, info.Width) : (info.Width, info.Height);

        using var surface = SKSurface.Create(
            new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb()));
        if (surface is null)
        {
            return null;
        }

        // EXIF silineceği için yön bilgisi piksellere uygulanır; saydam yerler siyah kalır.
        surface.Canvas.Clear(SKColors.Black);
        surface.Canvas.SetMatrix(OrientationMatrix(codec.EncodedOrigin, width, height));
        surface.Canvas.DrawBitmap(decoded, 0, 0);
        using var snapshot = surface.Snapshot();
        using var jpeg = snapshot.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
        return jpeg?.ToArray();
    }

    private static SKMatrix OrientationMatrix(SKEncodedOrigin origin, float width, float height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
