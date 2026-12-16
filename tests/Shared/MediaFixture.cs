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
        Assert.SkipUnless(Location.IsAvailable, "FFmpeg yok: tools/ffmpeg/Get-FFmpeg.ps1 betiğini çalıştırın.");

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

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        Assert.True(process.ExitCode == 0, errors);
    }
}
