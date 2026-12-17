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

    public static void Run(params string[] arguments)
    {
        var start = new ProcessStartInfo(Location.PathOf("ffmpeg")) { RedirectStandardError = true, CreateNoWindow = true };
        foreach (var argument in (string[])["-nostdin", "-v", "error", "-y", .. arguments])
        {
            start.ArgumentList.Add(argument);
        }

        if (OperatingSystem.IsLinux())
        {
            start.Environment["LD_LIBRARY_PATH"] = Location.Folder;
        }

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, errors);
    }
}
