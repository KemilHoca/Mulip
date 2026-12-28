#:package SkiaSharp
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

// Mulip simgesini logodan üretir; çizgiler src/Mulip.Desktop/Views/LogoArt.cs ile aynıdır. Çalıştırma: dotnet run tools/app-icon/Generate.cs
using SkiaSharp;

// Windows'un %100–%200 ölçekte istediği boylar; AppIcon.Sizes ile aynıdır.
int[] sizes = [16, 20, 24, 28, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 128, 256];
var images = sizes.Select(Draw).ToList();
var output = Path.Combine(Directory.GetCurrentDirectory(), "src", "Mulip.Desktop", "Assets", "Mulip.ico");
using var writer = new BinaryWriter(File.Create(output));
writer.Write((short)0);
writer.Write((short)1);
writer.Write((short)sizes.Length);
var offset = 6 + (16 * sizes.Length);
foreach (var (size, image) in sizes.Zip(images))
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

// Linux masaüstü PNG, macOS paketi ICNS ister.
var icons = Path.Combine(Directory.GetCurrentDirectory(), "tools", "package", "icons");
foreach (var size in (int[])[48, 128, 256, 512])
{
    File.WriteAllBytes(Path.Combine(icons, $"mulip-{size}.png"), Draw(size));
}

(string Type, int Size)[] parts = [("ic11", 32), ("ic12", 64), ("ic07", 128), ("ic13", 256), ("ic08", 256), ("ic14", 512), ("ic09", 512), ("ic10", 1024)];
var entries = parts.Select(part => (part.Type, Image: Draw(part.Size))).ToList();
using var icns = new MemoryStream();
WriteHeader(icns, "icns", 8 + entries.Sum(entry => 8 + entry.Image.Length));
foreach (var (type, image) in entries)
{
    WriteHeader(icns, type, 8 + image.Length);
    icns.Write(image);
}

File.WriteAllBytes(Path.Combine(icons, "mulip.icns"), icns.ToArray());

static void WriteHeader(Stream stream, string type, int length)
{
    stream.Write(System.Text.Encoding.ASCII.GetBytes(type));
    Span<byte> bytes = stackalloc byte[4];
    System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes, length);
    stream.Write(bytes);
}

static byte[] Draw(int size)
{
    using var bitmap = new SKBitmap(size, size);
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent);
    using var fill = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#00A878") };

    // Zemin yoktur; işaret kendi 1932 birimlik alanında; sınırları 414–1509,5 × 439–1492.
    var scale = size * 0.97f / 1095.8f;
    canvas.Translate(size / 2f, size / 2f);
    canvas.Scale(scale);
    canvas.Translate(-961.5f, -966);
    using var line = new SKPaint { IsAntialias = true, Color = fill.Color, Style = SKPaintStyle.Stroke, StrokeWidth = 125 };
    using var loop = SKPath.ParseSvgPathData("M746.5,760 L746.5,745 A241.5,241.5 0 0 1 1229.5,745 L1229.5,890");
    using var end = SKPath.ParseSvgPathData("M1167,690 L1292,690 L1292,888 L1167,814 Z");
    using var shade = new SKPaint
    {
        IsAntialias = true,
        Shader = SKShader.CreateLinearGradient(
            new(1297, 708.8f), new(1241, 848), [new SKColor(4, 12, 54, 0), new SKColor(4, 12, 54, 150)], [0.3f, 1], SKShaderTileMode.Clamp),
    };
    ForEachArm(() => canvas.DrawPath(loop, line));
    if (size > 32)
    {
        ForEachArm(() => canvas.DrawPath(end, shade));
    }

    using var triangle = SKPath.ParseSvgPathData("M1175.1,1028.7 L867,850.8 L867,1206.6 Z");
    using var round = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 58, StrokeJoin = SKStrokeJoin.Round };
    using var border = round.GetFillPath(triangle);
    using var hole = border.Op(triangle, SKPathOp.Union);
    canvas.ClipPath(hole, SKClipOperation.Difference, true);
    ForEachArm(() =>
    {
        canvas.DrawRect(684, 745, 154, 441, fill);
        canvas.DrawCircle(900, 836, 153.7f, fill);
    });
    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();

    void ForEachArm(Action draw)
    {
        foreach (var angle in (int[])[0, 120, 240])
        {
            canvas.Save();
            canvas.RotateDegrees(angle, 969.7f, 1028.7f);
            draw();
            canvas.Restore();
        }
    }
}
