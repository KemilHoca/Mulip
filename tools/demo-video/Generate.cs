#:package SkiaSharp
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

// Demo hesabının örnek videosunu ve iki Canvas'ını üretir. Bütün görüntü bu koddan doğar; videonun sesi
// tools/demo-music/Generate.cs'in ürettiği melodidir. Çalıştırma: dotnet run tools/demo-video/Generate.cs
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SkiaSharp;

const int Rate = 30;
var root = Directory.GetCurrentDirectory();
var output = Path.Combine(root, "src", "Mulip.Infrastructure", "Demo", "Media");
var ffmpeg = Path.Combine(root, "tools", "ffmpeg", "bin", "ffmpeg");

Clip[] clips =
[
    new("gece-yolu-klip", "Video", 1280, 720, 14, "gece-yolu-1.flac", DrawRoad),
    new("ilk-isik-canvas-1", "Canvas", 720, 1280, 6, null, DrawSunrise),
    new("ilk-isik-canvas-2", "Canvas", 720, 1280, 5, null, DrawLights),
];

var manifest = new List<object>();
foreach (var clip in clips)
{
    var target = Path.Combine(output, $"{clip.Name}.mp4");
    Encode(clip, target);
    if (clip.Sound is not null)
    {
        SavePoster(clip, Path.Combine(output, $"{clip.Name}.jpg"));
    }

    manifest.Add(new
    {
        name = clip.Name,
        kind = clip.Kind,
        width = clip.Width,
        height = clip.Height,
        frameRate = Rate,
        hasAudio = clip.Sound is not null,
        seconds = clip.Seconds,
    });
    Console.WriteLine($"{clip.Name}: {clip.Seconds} sn, {new FileInfo(target).Length / 1024} KB");
}

File.WriteAllText(
    Path.Combine(output, "videos.json"),
    JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n");

void Encode(Clip clip, string target)
{
    var size = $"{clip.Width}x{clip.Height}";
    List<string> arguments = ["-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "bgra", "-s", size, "-r", $"{Rate}", "-i", "pipe:0"];
    if (clip.Sound is not null)
    {
        arguments.AddRange(["-i", Path.Combine(output, clip.Sound), "-af", $"afade=t=out:st={clip.Seconds - 2}:d=2", "-c:a", "aac", "-b:a", "128k"]);
    }

    arguments.AddRange(
    [
        "-t", clip.Seconds.ToString(CultureInfo.InvariantCulture), "-map_metadata", "-1",
        "-vf", "scale=out_color_matrix=bt709:out_range=tv,format=nv12,setparams=range=tv:colorspace=bt709:color_primaries=bt709:color_trc=bt709",
        "-c:v", "h264_mf", "-b:v", "1300k", "-movflags", "+faststart", target,
    ]);
    var start = new ProcessStartInfo(ffmpeg) { RedirectStandardInput = true, UseShellExecute = false };
    arguments.ForEach(start.ArgumentList.Add);
    using var process = Process.Start(start)!;
    using var bitmap = new SKBitmap(clip.Width, clip.Height, SKColorType.Bgra8888, SKAlphaType.Opaque);
    using var canvas = new SKCanvas(bitmap);
    for (var frame = 0; frame < clip.Seconds * Rate; frame++)
    {
        // 0–1 arası; Canvas çizimleri bu değere göre dönemseldir, döngünün eki görünmez.
        clip.Draw(canvas, clip.Width, clip.Height, frame / (float)(clip.Seconds * Rate));
        canvas.Flush();
        process.StandardInput.BaseStream.Write(bitmap.GetPixelSpan());
    }

    process.StandardInput.Close();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException("FFmpeg hata verdi.");
    }
}

static void SavePoster(Clip clip, string path)
{
    using var bitmap = new SKBitmap(640, 360, SKColorType.Bgra8888, SKAlphaType.Opaque);
    using (var canvas = new SKCanvas(bitmap))
    {
        clip.Draw(canvas, 640, 360, 0.4f);
    }

    using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 88);
    File.WriteAllBytes(path, data.ToArray());
}

// Gece yolu: ay, tepeler ve yaklaşan şerit çizgileri.
static void DrawRoad(SKCanvas canvas, int width, int height, float t)
{
    var horizon = height * 0.56f;
    using var sky = Gradient(0, horizon, "#0B1026", "#2A3B6B");
    canvas.DrawRect(0, 0, width, horizon, sky);
    using var star = new SKPaint { Color = SKColors.White, IsAntialias = true };
    var random = new Random(5);
    for (var i = 0; i < 90; i++)
    {
        var (x, y, phase) = (random.NextSingle() * width, random.NextSingle() * horizon * 0.8f, random.NextSingle());
        star.Color = SKColors.White.WithAlpha((byte)(90 + (110 * Wave((t * 5) + phase))));
        canvas.DrawCircle(x, y, (1 + random.NextSingle()) * height / 720, star);
    }

    using var moon = new SKPaint { Color = SKColor.Parse("#F5EBC8"), IsAntialias = true };
    canvas.DrawCircle(width * (0.72f + (0.06f * t)), height * (0.22f - (0.04f * t)), height * 0.07f, moon);

    for (var layer = 0; layer < 2; layer++)
    {
        using var hill = new SKPaint { Color = SKColor.Parse(layer == 0 ? "#1B2A52" : "#111C3A"), IsAntialias = true };
        using var path = new SKPath();
        path.MoveTo(0, horizon);
        for (var x = 0; x <= width; x += 8)
        {
            var position = (x / (float)width * (3 + layer)) + (t * (0.6f + (layer * 0.8f)));
            path.LineTo(x, horizon - (height * (0.10f - (layer * 0.04f)) * (1 + MathF.Sin(position * 2.1f) + (0.4f * MathF.Sin(position * 5.3f)))));
        }

        path.LineTo(width, horizon);
        path.Close();
        canvas.DrawPath(path, hill);
    }

    using var ground = Gradient(horizon, height, "#0C1224", "#1A2138");
    canvas.DrawRect(0, horizon, width, height - horizon, ground);
    using var road = new SKPaint { Color = SKColor.Parse("#252C42"), IsAntialias = true };
    using var surface = new SKPath();
    surface.MoveTo((width / 2f) - (width * 0.01f), horizon);
    surface.LineTo((width / 2f) + (width * 0.01f), horizon);
    surface.LineTo(width * 0.92f, height);
    surface.LineTo(width * 0.08f, height);
    surface.Close();
    canvas.DrawPath(surface, road);

    using var line = new SKPaint { Color = SKColor.Parse("#2CCB9C"), IsAntialias = true };
    for (var i = 0; i < 9; i++)
    {
        var near = ((i / 9f) + (t * 9)) % 1;
        var (top, bottom) = (Depth(near), Depth(Math.Min(1, near + 0.055f)));
        using var dash = new SKPath();
        dash.MoveTo((width / 2f) - (width * 0.010f * top), horizon + ((height - horizon) * top));
        dash.LineTo((width / 2f) + (width * 0.010f * top), horizon + ((height - horizon) * top));
        dash.LineTo((width / 2f) + (width * 0.012f * bottom), horizon + ((height - horizon) * bottom));
        dash.LineTo((width / 2f) - (width * 0.012f * bottom), horizon + ((height - horizon) * bottom));
        dash.Close();
        canvas.DrawPath(dash, line);
    }

    static float Depth(float value) => value * value * value;
}

// Güneş hafifçe yükselip alçalır, sudaki çizgiler kayar.
static void DrawSunrise(SKCanvas canvas, int width, int height, float t)
{
    using var sky = Gradient(0, height, "#F4A259", "#F7C983");
    canvas.DrawRect(0, 0, width, height, sky);
    var water = height * 0.62f;
    using var glow = new SKPaint { Color = SKColor.Parse("#FDE8B5").WithAlpha(60), IsAntialias = true };
    using var sun = new SKPaint { Color = SKColor.Parse("#FDE8B5"), IsAntialias = true };
    var y = water - (height * 0.07f) - (height * 0.02f * Wave(t));
    for (var ring = 3; ring > 0; ring--)
    {
        canvas.DrawCircle(width / 2f, y, width * (0.24f + (ring * 0.05f) + (0.015f * Wave(t + (ring * 0.2f)))), glow);
    }

    canvas.DrawCircle(width / 2f, y, width * 0.24f, sun);
    using var sea = Gradient(water, height, "#B85C38", "#7A3B2A");
    canvas.DrawRect(0, water, width, height - water, sea);
    using var ripple = new SKPaint { Color = SKColor.Parse("#FDE8B5").WithAlpha(170), IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeWidth = height * 0.006f };
    for (var i = 0; i < 9; i++)
    {
        var length = width * (0.30f - (i * 0.026f)) * (0.8f + (0.35f * Wave((t * 2) + (i * 0.17f))));
        var center = (width / 2f) + (width * 0.03f * MathF.Sin(MathF.Tau * (t + (i * 0.13f))));
        var line = water + (height * (0.035f + (i * 0.036f)));
        canvas.DrawLine(center - length, line, center + length, line, ripple);
    }
}

// Yavaşça süzülen ışıklar.
static void DrawLights(SKCanvas canvas, int width, int height, float t)
{
    using var background = Gradient(0, height, "#3B1F2B", "#B85C38");
    canvas.DrawRect(0, 0, width, height, background);
    var random = new Random(9);
    for (var i = 0; i < 26; i++)
    {
        var (x, start, size, phase) = (random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());
        var radius = width * (0.03f + (0.10f * size));
        var travel = (start + t) % 1;
        var center = new SKPoint(
            width * (x + (0.04f * MathF.Sin(MathF.Tau * (t + phase)))), height + radius - (travel * (height + (2 * radius))));
        using var light = new SKPaint { IsAntialias = true };
        light.Shader = SKShader.CreateRadialGradient(
            center, radius, [SKColor.Parse("#FDE8B5").WithAlpha((byte)(60 + (90 * Wave(t + phase)))), SKColor.Parse("#FDE8B5").WithAlpha(0)], SKShaderTileMode.Clamp);
        canvas.DrawCircle(center, radius, light);
    }
}

static float Wave(float t) => (1 - MathF.Cos(MathF.Tau * t)) / 2;

static SKPaint Gradient(float top, float bottom, string first, string second) => new()
{
    Shader = SKShader.CreateLinearGradient(
        new SKPoint(0, top), new SKPoint(0, bottom), [SKColor.Parse(first), SKColor.Parse(second)], SKShaderTileMode.Clamp),
};

internal sealed record Clip(string Name, string Kind, int Width, int Height, int Seconds, string? Sound, Action<SKCanvas, int, int, float> Draw);
