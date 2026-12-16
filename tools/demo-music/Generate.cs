#:package SkiaSharp
#:property PublishAot=false
#:property RestorePackagesWithLockFile=false

// Demo hesabının dört örnek melodisini ve kapağını üretir. Bütün ses ve görsel bu koddan doğar; hazır kayıt,
// örnekleme veya başka bir eserin melodisi kullanılmaz. Çalıştırma: dotnet run tools/demo-music/Generate.cs
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SkiaSharp;

const int Rate = 44100;
var root = Directory.GetCurrentDirectory();
var output = Path.Combine(root, "src", "Mulip.Infrastructure", "Demo", "Media");
var ffmpeg = Path.Combine(root, "tools", "ffmpeg", "bin", "ffmpeg");

Piece[] pieces =
[
    new("gece-yolu-1", Seed: 11, Bpm: 84, Root: 57, Minor: true, Chords: [0, 5, 2, 6, 0, 5, 3, 4], Decay: 1.6, Peak: 0.70, "#14213D", "#2CCB9C", 0),
    new("gece-yolu-2", Seed: 23, Bpm: 66, Root: 50, Minor: true, Chords: [0, 3, 5, 4, 0, 3, 6, 0], Decay: 2.8, Peak: 0.45, "#1B1B2F", "#7A6FF0", 1),
    new("ilk-isik", Seed: 37, Bpm: 96, Root: 60, Minor: false, Chords: [0, 4, 5, 3, 0, 4, 3, 4], Decay: 1.2, Peak: 0.80, "#F4A259", "#FDE8B5", 2),
    new("sehrin-sarkisi", Seed: 41, Bpm: 112, Root: 55, Minor: false, Chords: [0, 5, 3, 4, 0, 5, 1, 4, 0, 0], Decay: 0.8, Peak: 0.85, "#233D4D", "#F26A4B", 3),
];

var manifest = new List<object>();
foreach (var piece in pieces)
{
    var samples = Compose(piece);
    var wave = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.wav");
    var flac = Path.Combine(output, $"{piece.Name}.flac");
    WriteWave(wave, samples);
    Run("-i", wave, "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "flac", "-compression_level", "8", flac);
    File.Delete(wave);
    File.WriteAllBytes(Path.Combine(output, $"{piece.Name}.jpg"), DrawCover(piece));

    var (gain, peak) = Measure(flac);
    var content = File.ReadAllBytes(flac);
    manifest.Add(new
    {
        name = piece.Name,
        frames = samples.Length / 2,
        sha256 = Convert.ToHexStringLower(SHA256.HashData(content)),
        trackGain = gain,
        trackPeak = peak,
    });
    Console.WriteLine($"{piece.Name}: {samples.Length / 2 / (double)Rate:0.0} sn, {content.Length / 1024} KB, {gain:0.00} dB, tepe {peak:0.000}");
}

File.WriteAllText(
    Path.Combine(output, "manifest.json"),
    JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }).ReplaceLineEndings("\n") + "\n");

// Akor dizisi üzerinde bas, yumuşak zemin, arpej ve tohumlu rastgele yürüyüşle oluşan melodi.
static double[] Compose(Piece piece)
{
    var random = new Random(piece.Seed);
    var beat = 60.0 / piece.Bpm;
    var bar = beat * 4;
    var frames = (int)(((piece.Chords.Length * bar) + 3) * Rate);
    var dry = new double[frames * 2];
    int[] scale = piece.Minor ? [0, 2, 3, 5, 7, 8, 10] : [0, 2, 4, 5, 7, 9, 11];
    var step = 7;

    for (var index = 0; index < piece.Chords.Length; index++)
    {
        var start = index * bar;
        var chord = piece.Chords[index];
        Add(start, Pitch(chord) - 12, bar, 0.30, 0, isPad: true);
        for (var voice = 0; voice < 3; voice++)
        {
            Add(start, Pitch(chord + (voice * 2)), bar * 1.05, 0.10, (voice - 1) * 0.5, isPad: true);
        }

        for (var eighth = 0; eighth < 8; eighth++)
        {
            int[] pattern = [0, 2, 4, 7, 4, 2, 4, 2];
            Add(start + (eighth * beat / 2), Pitch(chord + pattern[eighth]), piece.Decay, 0.11, eighth % 2 == 0 ? -0.45 : 0.45, isPad: false);
        }

        // Son ölçüde melodi susar, parça kendiliğinden söner.
        for (var position = 0.0; position < 4 && index < piece.Chords.Length - 1;)
        {
            double[] lengths = [0.5, 1, 1, 1.5];
            var length = lengths[random.Next(lengths.Length)];
            step = Math.Clamp(step + random.Next(-2, 3), 4, 12);
            // Güçlü vuruşta akorun sesine yaklaşılır.
            var degree = position % 2 == 0 ? chord + (2 * (int)Math.Round((step - chord) / 2.0)) : step;
            if (random.NextDouble() > 0.15)
            {
                Add(start + (position * beat), Pitch(degree) + 12, piece.Decay * 1.3, 0.20, 0.1, isPad: false);
            }

            position += length;
        }
    }

    var wet = Reverb(dry);
    var fade = (int)(2.5 * Rate);
    for (var frame = 0; frame < frames; frame++)
    {
        var level = Math.Min(1, (frames - frame) / (double)fade);
        wet[frame * 2] *= level;
        wet[(frame * 2) + 1] *= level;
    }

    var scaleTo = piece.Peak / wet.Max(Math.Abs);
    return [.. wet.Select(sample => sample * scaleTo)];

    int Pitch(int degree) => piece.Root + scale[((degree % 7) + 7) % 7] + (12 * (int)Math.Floor(degree / 7.0));

    void Add(double start, int note, double length, double volume, double pan, bool isPad)
    {
        var frequency = 440 * Math.Pow(2, (note - 69) / 12.0);
        var first = (int)(start * Rate);
        var count = (int)((isPad ? length : length * 4) * Rate);
        double[] harmonics = isPad ? [1, 0.35, 0.12] : [1, 0.45, 0.22, 0.10, 0.05];
        for (var frame = 0; frame < count && first + frame < frames; frame++)
        {
            var time = frame / (double)Rate;
            var envelope = isPad
                ? Math.Min(1, time / 0.4) * Math.Min(1, (length - time) / 0.5)
                : Math.Min(1, time / 0.004) * Math.Exp(-time * 3 / length);
            var value = 0.0;
            for (var harmonic = 0; harmonic < harmonics.Length; harmonic++)
            {
                // Yüksek sesler daha çabuk söner; tele vurulmuş gibi duyulur.
                var damping = isPad ? 1 : Math.Exp(-time * harmonic * 2.5);
                value += harmonics[harmonic] * damping * Math.Sin(2 * Math.PI * frequency * (harmonic + 1) * time);
            }

            value *= envelope * volume;
            dry[(first + frame) * 2] += value * Math.Cos((pan + 1) * Math.PI / 4);
            dry[((first + frame) * 2) + 1] += value * Math.Sin((pan + 1) * Math.PI / 4);
        }
    }
}

static double[] Reverb(double[] dry)
{
    var result = (double[])dry.Clone();
    for (var channel = 0; channel < 2; channel++)
    {
        foreach (var delay in (int[])[1557, 1617, 1491, 1422])
        {
            var line = new double[delay + (channel * 23)];
            var filtered = 0.0;
            for (int frame = 0, index = 0; frame < dry.Length / 2; frame++, index = (index + 1) % line.Length)
            {
                filtered = (line[index] * 0.7) + (filtered * 0.3);
                line[index] = dry[(frame * 2) + channel] + (filtered * 0.82);
                result[(frame * 2) + channel] += filtered * 0.10;
            }
        }
    }

    return result;
}

static void WriteWave(string path, double[] samples)
{
    using var writer = new BinaryWriter(File.Create(path));
    writer.Write("RIFF"u8);
    writer.Write(36 + (samples.Length * 2));
    writer.Write("WAVEfmt "u8);
    writer.Write(16);
    writer.Write((short)1);
    writer.Write((short)2);
    writer.Write(Rate);
    writer.Write(Rate * 4);
    writer.Write((short)4);
    writer.Write((short)16);
    writer.Write("data"u8);
    writer.Write(samples.Length * 2);
    foreach (var sample in samples)
    {
        writer.Write((short)Math.Round(sample * short.MaxValue));
    }
}

(double Gain, double Peak) Measure(string path)
{
    // ReplayGain 2.0: hedef -18 LUFS.
    var log = Run("-i", path, "-af", "ebur128=peak=sample", "-f", "null", "-");
    var summary = log[log.LastIndexOf("Summary:", StringComparison.Ordinal)..];
    var loudness = Value(summary, "I:");
    return (Math.Round(-18 - loudness, 2), Math.Round(Math.Pow(10, Value(summary, "Peak:") / 20), 6));

    static double Value(string text, string label) => double.Parse(
        text[(text.LastIndexOf(label, StringComparison.Ordinal) + label.Length)..].Split(' ', StringSplitOptions.RemoveEmptyEntries)[0],
        CultureInfo.InvariantCulture);
}

string Run(params string[] arguments)
{
    var start = new ProcessStartInfo(ffmpeg) { RedirectStandardError = true };
    foreach (var argument in (string[])["-nostdin", "-hide_banner", "-y", .. arguments])
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start)!;
    var log = process.StandardError.ReadToEnd();
    process.WaitForExit();
    return process.ExitCode == 0 ? log : throw new InvalidOperationException(log);
}

static byte[] DrawCover(Piece piece)
{
    const int Size = 800;
    using var bitmap = new SKBitmap(Size, Size);
    using var canvas = new SKCanvas(bitmap);
    var (dark, light) = (SKColor.Parse(piece.Background), SKColor.Parse(piece.Accent));
    using var paint = new SKPaint { IsAntialias = true };
    using (var gradient = SKShader.CreateLinearGradient(new(0, 0), new(Size, Size), [dark, Mix(dark, light, 0.35f)], SKShaderTileMode.Clamp))
    {
        paint.Shader = gradient;
        canvas.DrawRect(0, 0, Size, Size, paint);
        paint.Shader = null;
    }

    switch (piece.Drawing)
    {
        case 0: // Geceye uzanan yol
            paint.Color = light;
            canvas.DrawCircle(560, 220, 80, paint);
            for (var line = 0; line < 9; line++)
            {
                paint.Color = light.WithAlpha((byte)(40 + (line * 22)));
                paint.StrokeWidth = 6 + (line * 3);
                var y = 420 + (line * line * 5);
                canvas.DrawLine(400 - (line * 42) - 20, y, 400 + (line * 42) + 20, y, paint);
            }

            break;
        case 1: // Harita eğrileri
            paint.Style = SKPaintStyle.Stroke;
            paint.StrokeWidth = 8;
            for (var ring = 1; ring <= 8; ring++)
            {
                paint.Color = light.WithAlpha((byte)(255 - (ring * 24)));
                canvas.DrawOval(300 + (ring * 12), 470 - (ring * 10), ring * 62, ring * 46, paint);
            }

            break;
        case 2: // Gün doğumu
            paint.Color = light;
            canvas.DrawCircle(400, 520, 170, paint);
            paint.Color = SKColor.Parse("#B85C38");
            canvas.DrawRect(0, 520, Size, 280, paint);
            paint.Color = light.WithAlpha(150);
            for (var wave = 0; wave < 5; wave++)
            {
                canvas.DrawRoundRect(250 + (wave * 26), 560 + (wave * 40), 300 - (wave * 52), 12, 6, 6, paint);
            }

            break;
        default: // Şehir silueti
            var random = new Random(piece.Seed);
            for (var x = 60; x < 740; x += 85)
            {
                var height = random.Next(180, 520);
                paint.Color = light.WithAlpha((byte)random.Next(130, 256));
                canvas.DrawRoundRect(x, 720 - height, 65, height, 8, 8, paint);
            }

            break;
    }

    using var image = SKImage.FromBitmap(bitmap);
    using var data = image.Encode(SKEncodedImageFormat.Jpeg, 92);
    return data.ToArray();
}

static SKColor Mix(SKColor first, SKColor second, float amount) => new(
    (byte)(first.Red + ((second.Red - first.Red) * amount)),
    (byte)(first.Green + ((second.Green - first.Green) * amount)),
    (byte)(first.Blue + ((second.Blue - first.Blue) * amount)));

internal sealed record Piece(
    string Name, int Seed, int Bpm, int Root, bool Minor, int[] Chords, double Decay, double Peak,
    string Background, string Accent, int Drawing);
