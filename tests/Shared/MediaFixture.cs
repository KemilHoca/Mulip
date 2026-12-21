using System.Diagnostics;
using ATL;
using Mulip.Infrastructure.Media;

namespace Mulip.Tests.Shared;

/// <summary>Test seslerini FFmpeg ile üretir; telifli içerik kullanılmaz. FFmpeg yoksa test açıkça atlanır.</summary>
internal static class MediaFixture
{
    public static FfmpegLocation Location { get; } = FfmpegLocation.Find(AppContext.BaseDirectory);

    public static FfmpegRunner Runner { get; } = new(Location);

    public static void RequireFfmpeg() =>
        Assert.SkipUnless(Location.IsAvailable, "FFmpeg yok: tools/ffmpeg klasöründeki betiği çalıştırın.");

    /// <summary>Linux'ta video dönüştürmek ekran kartı ister; sanal makinede ve derleme sunucusunda atlanır.</summary>
    public static void RequireVideoEncoder()
    {
        RequireFfmpeg();
        Assert.SkipUnless(Encoder.Value, "Bu bilgisayarda H.264 kodlayıcısı yok.");
    }

    /// <summary>
    /// Test dosyasını üretecek kodlayıcı bu FFmpeg'de yoksa test atlanır. macOS paketimizde VP9 kodlayıcısı yoktur; uygulama VP9
    /// videoyu yalnız okur, kodlamaz.
    /// </summary>
    public static void RequireEncoder(string name) =>
        Assert.SkipUnless(EncoderNames.Value.Contains(name), $"Bu FFmpeg'de {name} kodlayıcısı yok.");

    private static Lazy<IReadOnlySet<string>> EncoderNames { get; } = new(() =>
    {
        // Satır biçimi: " V....D libvpx-vp9   açıklama"
        var lines = Execute(["-hide_banner", "-encoders"], readsOutput: true).Split('\n');
        return lines.Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(parts => parts.Length > 1).Select(parts => parts[1]).ToHashSet();
    });

    private static Lazy<bool> Encoder { get; } = new(() => Task.Run(() => new VideoConverter(Runner).CanEncodeAsync()).GetAwaiter().GetResult());

    /// <param name="codec">FFmpeg kodlayıcısı; uzantıyla uyumlu olmalıdır.</param>
    public static string CreateAudio(
        string folder, string name, string codec, double seconds = 2, int frequency = 440, int sampleRate = 44100, int channels = 2)
    {
        RequireFfmpeg();
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, name);
        Run("-f", "lavfi", "-i", FormattableString.Invariant($"sine=frequency={frequency}:sample_rate={sampleRate}:duration={seconds}"),
            "-ac", $"{channels}", "-c:a", codec, path);
        return path;
    }

    public static void Tag(string path, Action<Track> edit)
    {
        var track = new Track(path);
        edit(track);
        Assert.True(track.Save());
    }

    public static void Run(params string[] arguments) => Execute(["-nostdin", "-v", "error", "-y", .. arguments], readsOutput: false);

    private static string Execute(string[] arguments, bool readsOutput)
    {
        var start = new ProcessStartInfo(Location.PathOf("ffmpeg"))
        {
            RedirectStandardOutput = readsOutput, RedirectStandardError = !readsOutput, CreateNoWindow = true,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        if (OperatingSystem.IsLinux())
        {
            start.Environment["LD_LIBRARY_PATH"] = Location.Folder;
        }

        using var process = Process.Start(start)!;
        var output = (readsOutput ? process.StandardOutput : process.StandardError).ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, output);
        return output;
    }
}
