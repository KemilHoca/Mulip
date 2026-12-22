#:package SkiaSharp
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

// Kurulum ekranının görsellerini logodan üretir; çizgiler src/Mulip.Desktop/Views/LogoArt.cs ile aynıdır.
// Çalıştırma (depo kökünde): dotnet run tools/package/windows/Generate.cs
using SkiaSharp;

var folder = Path.Combine(Directory.GetCurrentDirectory(), "tools", "package", "windows", "images");
Directory.CreateDirectory(folder);
var accent = SKColor.Parse("#00A878");
var ink = SKColor.Parse("#F3F4F6");

// Ölçüler, Inno Setup'ın %100, %150 ve %250 ekran ölçeğinde ayırdığı alanlardır.
foreach (var (scale, back, side, corner) in ((int, SKSizeI, SKSizeI, int)[])
    [(100, new(596, 432), new(202, 386), 58), (150, new(994, 720), new(336, 643), 97), (250, new(1630, 1148), new(534, 1022), 159)])
{
    Save($"zemin-{scale}.png", back.Width, back.Height, canvas => DrawBackground(canvas, back.Width, back.Height));
    Save($"yan-{scale}.png", side.Width, side.Height, canvas => DrawSide(canvas, side.Width, side.Height));
    Save($"kose-{scale}.png", corner, corner, canvas =>
    {
        canvas.Translate(corner * 0.12f, corner * 0.13f);
        canvas.Scale(corner * 0.76f / 332.2f);
        canvas.Translate(-202.6f, -218.2f);
        DrawMark(canvas);
    });
}

// Uygulamanın zemini: koyu lacivert, sol üstten gelen yeşil ışık ve seyrek parçacıklar.
void DrawBackground(SKCanvas canvas, int width, int height)
{
    canvas.Clear(SKColor.Parse("#111827"));
    using var glow = new SKPaint
    {
        IsDither = true,
        Shader = SKShader.CreateRadialGradient(
            new(0, 0), width * 0.85f, [accent.WithAlpha(105), accent.WithAlpha(30), accent.WithAlpha(0)], [0, 0.5f, 1], SKShaderTileMode.Clamp),
    };
    canvas.DrawRect(0, 0, width, height, glow);

    // Tohum sabit: görsel her üretimde aynı çıkar. Yazıların geldiği sağ bölümde parçacıklar daha soluktur.
    var random = new Random(12);
    using var dot = new SKPaint { IsAntialias = true };
    for (var index = 0; index < 46; index++)
    {
        var (x, y) = ((float)random.NextDouble(), (float)random.NextDouble());
        var alpha = (byte)((x < 0.34f ? 95 : 22) * (0.4 + (random.NextDouble() * 0.6)));
        dot.Color = (index % 3 == 0 ? accent : ink).WithAlpha(alpha);
        canvas.DrawCircle(x * width, y * height, width * (0.0011f + ((float)random.NextDouble() * 0.0016f)), dot);
    }
}

// Karşılama ve bitiş sayfasının sol yanı: işaret üstte, yazısı altta; docs/logolar/mulipAlttaYazili.jpeg ile aynı düzen.
void DrawSide(SKCanvas canvas, int width, int height)
{
    var markWidth = width * 0.62f;
    var scale = markWidth / 332.2f;
    canvas.Save();
    canvas.Translate((width - markWidth) / 2, height * 0.24f);
    canvas.Scale(scale);
    canvas.Translate(-202.6f, -218.2f);
    DrawMark(canvas);
    canvas.Restore();

    // Yazı ve alt yazı tasarımda x 602–1142, y 275–492 arasındadır.
    var wordScale = width * 0.72f / 539.6f;
    canvas.Translate((width - (539.6f * wordScale)) / 2, (height * 0.24f) + (319.4f * scale) + (height * 0.05f));
    canvas.Scale(wordScale);
    canvas.Translate(-602.35f, -275.6f);
    DrawWord(canvas);
}

void DrawMark(SKCanvas canvas)
{
    canvas.Save();
    canvas.Translate(77.329f, 85.082f);
    canvas.Scale(0.30315f);
    using var fill = new SKPaint { IsAntialias = true, Color = accent };
    using var line = new SKPaint { IsAntialias = true, Color = accent, Style = SKPaintStyle.Stroke, StrokeWidth = 125 };
    using var loop = SKPath.ParseSvgPathData("M746.5,760 L746.5,745 A241.5,241.5 0 0 1 1229.5,745 L1229.5,890");
    using var end = SKPath.ParseSvgPathData("M1167,690 L1292,690 L1292,888 L1167,814 Z");
    using var shade = new SKPaint
    {
        IsAntialias = true,
        Shader = SKShader.CreateLinearGradient(
            new(1297, 708.8f), new(1241, 848), [new SKColor(4, 12, 54, 0), new SKColor(4, 12, 54, 150)], [0.3f, 1], SKShaderTileMode.Clamp),
    };
    ForEachArm(canvas, () => canvas.DrawPath(loop, line));
    ForEachArm(canvas, () => canvas.DrawPath(end, shade));
    using var triangle = SKPath.ParseSvgPathData("M1175.1,1028.7 L867,850.8 L867,1206.6 Z");
    using var round = new SKPaint { Style = SKPaintStyle.Stroke, StrokeWidth = 58, StrokeJoin = SKStrokeJoin.Round };
    using var border = round.GetFillPath(triangle);
    using var hole = border.Op(triangle, SKPathOp.Union);
    canvas.ClipPath(hole, SKClipOperation.Difference, true);
    ForEachArm(canvas, () =>
    {
        canvas.DrawRect(684, 745, 154, 441, fill);
        canvas.DrawCircle(900, 836, 153.7f, fill);
    });
    canvas.Restore();
}

void DrawWord(SKCanvas canvas)
{
    using var fill = new SKPaint { IsAntialias = true, Color = ink };
    Fill("M602.4,283.4 H623.8 L680.7,369.3 L738.1,283.4 H759.55 V434.8 H729.3 V348.1 L685.7,412.3 H675.5 L632.1,347.7 V434.8 H602.4 Z "
        + "M787,323 H816 V388.2 A22.05,22.3 0 0 0 860.1,388.2 V323 H889.2 V391.6 A51.1,45.9 0 0 1 787,391.6 Z "
        + "M914,279.1 H942.95 V434.8 H914 Z M969.6,323 H998.7 V434.75 H969.6 Z");
    using var bowl = new SKPath();
    bowl.AddOval(SKRect.Create(1033.1f, 319.7f, 108.8f, 117.6f));
    using var stem = new SKPath();
    stem.AddRect(SKRect.Create(1024.1f, 323, 28.65f, 156.5f));
    using var hole = new SKPath();
    hole.AddOval(SKRect.Create(1052.1f, 346.9f, 60.2f, 64));
    using var solid = bowl.Op(stem, SKPathOp.Union);
    using var letterP = solid.Op(hole, SKPathOp.Difference);
    canvas.DrawPath(letterP, fill);

    fill.Color = accent;
    canvas.DrawOval(SKRect.Create(966.4f, 275.6f, 35.5f, 34.9f), fill);
    Fill("M602.35,462.75 H605.65 L617.1,479.8 L628.55,462.75 H631.9 V491.95 H627.1 V473 L618,487.1 H616.2 L607.1,473 V491.95 H602.35 Z "
        + "M712.95,462.75 H717.75 V491.95 H712.95 Z M788.25,462.75 H793.05 V487.35 H808.15 V491.95 H788.25 Z M820,462.75 H824.9 V491.95 H820 Z "
        + "M839.3,462.7 H850 C856,462.7 859.4,465.4 859.4,469.6 C859.4,472.6 857.8,474.7 855.6,475.8 C859.2,476.9 861.2,479.7 861.2,483.3 "
        + "C861.2,488.8 857,491.95 850.8,491.95 H839.3 Z M844.2,467 V474.3 H849.8 C852.8,474.3 854.5,473 854.5,470.6 C854.5,468.3 852.8,467 849.8,467 Z "
        + "M844.2,478.6 V487.7 H850.3 C854,487.7 856.1,486 856.1,483.1 C856.1,480.3 854,478.6 850.3,478.6 Z "
        + "M915.7,462.7 H919.5 L931,491.95 H926 L923.1,484.75 H912.1 L909.2,491.95 H904.3 Z M917.5,470.6 L913.5,480.7 H921.5 Z "
        + "M972.3,462.7 H977.5 L984.45,475.9 L991.3,462.7 H996.8 L986.85,480.5 V491.95 H982.1 V480.4 Z");
    const string LetterR = "M874.1,462.7 H883.6 C890.2,462.7 894.1,466.3 894.1,471.7 C894.1,476 891.7,479.1 887.7,480 L895.6,491.95 H890.1 L882.6,480.6 H878.9 V491.95 H874.1 Z "
        + "M878.9,467 V476.2 H883.4 C887.1,476.2 889.2,474.6 889.2,471.6 C889.2,468.7 887.1,467 883.4,467 Z";
    Fill(LetterR);
    canvas.Save();
    canvas.Translate(68.25f, 0);
    Fill(LetterR);
    canvas.Restore();
    using var curves = SKPath.ParseSvgPathData(
        "M648.45,462.7 V480.9 A8.62,9.1 0 0 0 665.7,480.9 V462.7 "
        + "M698.2,467.8 C696,465.4 693,464.4 690.3,464.4 C686.6,464.4 684.1,466.6 684.1,470 C684.1,473.9 687,475.5 690.2,477 "
        + "C694,478.7 697.8,480.2 697.8,484 C697.8,487.9 694.6,490.2 690.3,490.2 C686.6,490.2 683.5,488.3 681.3,485.1 "
        + "M755.9,469.3 A12.8,12.8 0 1 0 755.9,485.2");
    using var line = new SKPaint { IsAntialias = true, Color = accent, Style = SKPaintStyle.Stroke, StrokeWidth = 4.75f };
    canvas.DrawPath(curves, line);

    // Harflerin delikleri çizim yönüne değil, iç içe olmalarına bağlıdır.
    void Fill(string data)
    {
        using var path = SKPath.ParseSvgPathData(data);
        path.FillType = SKPathFillType.EvenOdd;
        canvas.DrawPath(path, fill);
    }
}

static void ForEachArm(SKCanvas canvas, Action draw)
{
    foreach (var angle in (int[])[0, 120, 240])
    {
        canvas.Save();
        canvas.RotateDegrees(angle, 969.7f, 1028.7f);
        draw();
        canvas.Restore();
    }
}

void Save(string name, int width, int height, Action<SKCanvas> draw)
{
    using var bitmap = new SKBitmap(width, height);
    using var canvas = new SKCanvas(bitmap);
    canvas.Clear(SKColors.Transparent);
    draw(canvas);
    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Png, 100);
    File.WriteAllBytes(Path.Combine(folder, name), data.ToArray());
}
