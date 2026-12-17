#:package SkiaSharp
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

// Mulip simgesini logodaki çizgiden üretir. Çalıştırma: dotnet run tools/app-icon/Generate.cs
using SkiaSharp;

int[] sizes = [16, 24, 32, 48, 256];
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
    canvas.Scale(size / 24f);
    using var paint = new SKPaint { IsAntialias = true, Color = SKColor.Parse("#111827") };
    canvas.DrawRoundRect(0, 0, 24, 24, 5, 5, paint);
    using var path = SKPath.ParseSvgPathData("M6,18 L6,7 L12,13 L18,7 L18,18");
    paint.Color = SKColor.Parse("#2CCB9C");
    paint.Style = SKPaintStyle.Stroke;
    paint.StrokeWidth = 3;
    paint.StrokeCap = SKStrokeCap.Round;
    paint.StrokeJoin = SKStrokeJoin.Round;
    canvas.DrawPath(path, paint);
    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    return data.ToArray();
}
