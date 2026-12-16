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
