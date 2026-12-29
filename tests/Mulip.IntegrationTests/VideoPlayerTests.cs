using System.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Videos;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>Gerçek FFmpeg ile video çözme, ses eşleme, atlama ve döngü.</summary>
[Collection(TimedTests.Name)]
public sealed class VideoPlayerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private string Clip => Path.Combine(_root, "a.mp4");

    public void Dispose()
    {
        TestFolder.Delete(_root);
    }

    [Fact]
    public async Task Picture_follows_sound_through_pause_and_seek()
    {
        // Her saniyenin ilk onda birinde ekran beyaz, aynı anda bip sesi.
        CreateClip("color=black:s=320x180:r=60:d=12,drawbox=color=white:t=fill:enable='lt(mod(t,1),0.1)'",
            "aevalsrc='0.5*sin(6283*t)*lt(mod(t,1),0.1)':s=48000:d=12");
        var output = new FakeOutput();
        using var player = new VideoPlayer(MediaFixture.Runner, Request(60, 12, hasAudio: true), 320, 180, output);
        player.Play();
        var flashes = await WatchAsync(player, 2.5);
        player.Pause();
        Assert.Equal(VideoPlayerState.Paused, player.State);
        var paused = player.Position;
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.Equal(paused, player.Position);

        for (var i = 0; i < 5; i++)
        {
            player.Play();
            await Task.Delay(60, TestContext.Current.CancellationToken);
            player.Pause();
            await Task.Delay(30, TestContext.Current.CancellationToken);
        }

        player.Seek(TimeSpan.FromSeconds(6.5));
        player.Play();
        flashes.AddRange(await WatchAsync(player, 2.8));
        Assert.InRange(player.Position.TotalSeconds, 8.5, 9.4);

        Assert.InRange(flashes.Count, 4, 6);
        foreach (var flash in flashes)
        {
            var offset = output.Beeps.Min(beep => Math.Abs(Stopwatch.GetElapsedTime(beep, flash).TotalMilliseconds));
            TestContext.Current.TestOutputHelper?.WriteLine($"görüntü-ses farkı: {offset:0.0} ms");
            Assert.True(offset < 45, $"Görüntü ve ses {offset:0} ms ayrı.");
        }
    }

    [Fact]
    public async Task Seek_shows_the_exact_frame_and_the_end_stops_the_video()
    {
        // Karenin parlaklığı sıra numarasını verir.
        CreateClip("nullsrc=s=64x36:r=25:d=4,geq=lum='16+2*N':cb=128:cr=128");
        using var player = new VideoPlayer(MediaFixture.Runner, Request(25, 4, hasAudio: false), 64, 36, output: null);
        long shown = 0;
        Assert.InRange(await NextFrameAsync(player, () => shown, value => shown = value), 0, 1);

        foreach (var second in new[] { 2.0, 0.4, 3.2 })
        {
            player.Seek(TimeSpan.FromSeconds(second));
            var number = await NextFrameAsync(player, () => shown, value => shown = value);
            Assert.InRange(number, (second * 25) - 1, (second * 25) + 1);
            Assert.Equal(TimeSpan.FromSeconds(second), player.Position);
        }

        player.Play();
        await WaitAsync(() => player.State == VideoPlayerState.Ended);
        Assert.Equal(4, player.Position.TotalSeconds, 2);

        // Bitince oynat, baştan başlatır.
        player.Play();
        await WaitAsync(() => player.State == VideoPlayerState.Playing);
        Assert.InRange(player.Position.TotalSeconds, 0, 1);
    }

    [Fact]
    public async Task Canvas_loops_and_continues_from_the_same_frame()
    {
        CreateClip("nullsrc=s=64x36:r=30:d=1,geq=lum='16+6*N':cb=128:cr=128");
        using var player = new VideoPlayer(MediaFixture.Runner, Request(30, 1, hasAudio: false) with { IsLoop = true }, 64, 36, output: null);
        player.Play();
        var numbers = new List<double>();
        long shown = 0;
        for (var watch = Stopwatch.StartNew(); watch.Elapsed.TotalSeconds < 3.3;)
        {
            if (Read(player, ref shown) is { } level)
            {
                numbers.Add(level);
            }

            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        // Parlaklık döngü başına bir kez düşer; kareler sırayla gelir.
        var restarts = numbers.Zip(numbers.Skip(1)).Count(pair => pair.Second < pair.First - 5);
        Assert.InRange(restarts, 2, 3);

        player.Pause();
        var before = player.Position;
        await Task.Delay(300, TestContext.Current.CancellationToken);
        player.Play();
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.InRange((player.Position - before).TotalSeconds, 0, 0.2);
    }

    [Fact]
    public async Task Broken_files_fail_and_closing_leaves_no_process()
    {
        MediaFixture.RequireFfmpeg();
        await File.WriteAllTextAsync(Clip, "bu bir video değil", TestContext.Current.CancellationToken);
        using (var broken = new VideoPlayer(MediaFixture.Runner, Request(25, 4, hasAudio: false), 64, 36, output: null))
        {
            broken.Play();
            await WaitAsync(() => broken.State == VideoPlayerState.Failed);
        }

        CreateClip("color=black:s=1280x720:r=30:d=20", "sine=d=20");
        for (var i = 0; i < 5; i++)
        {
            using var player = new VideoPlayer(MediaFixture.Runner, Request(30, 20, hasAudio: true), 1280, 720, new FakeOutput());
            player.Play();
            await Task.Delay(i * 30, TestContext.Current.CancellationToken);
            player.Seek(TimeSpan.FromSeconds(5));
        }

        // Açık dosya kalsaydı silme başarısız olurdu.
        await WaitAsync(() =>
        {
            try
            {
                File.Delete(Clip);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
        });
    }

    private VideoRequest Request(double rate, double seconds, bool hasAudio) =>
        new(MediaInput.File(Clip), new VideoInfo(64, 36, rate, hasAudio, TimeSpan.FromSeconds(seconds), 1));

    private void CreateClip(string video, string? audio = null)
    {
        MediaFixture.RequireFfmpeg();
        var encoder = OperatingSystem.IsWindows() ? "h264_mf" : OperatingSystem.IsMacOS() ? "h264_videotoolbox" : "libopenh264";
        MediaFixture.Run(
        [
            "-f", "lavfi", "-i", video,
            .. audio is null ? Array.Empty<string>() : ["-f", "lavfi", "-i", audio, "-c:a", "aac"],
            "-vf", "format=nv12", "-c:v", encoder, .. OperatingSystem.IsMacOS() ? ["-allow_sw", "1"] : Array.Empty<string>(), "-b:v", "3M", "-movflags", "+faststart", Clip,
        ]);
    }

    private static async Task<List<long>> WatchAsync(VideoPlayer player, double seconds)
    {
        var flashes = new List<long>();
        var pixels = new byte[player.FrameWidth * player.FrameHeight * 4];
        long shown = 0;
        var wasWhite = true;
        for (var watch = Stopwatch.StartNew(); watch.Elapsed.TotalSeconds < seconds;)
        {
            if (player.TryCopyFrame(pixels, player.FrameWidth * 4, ref shown))
            {
                var isWhite = pixels[0] > 128;
                if (isWhite && !wasWhite)
                {
                    flashes.Add(Stopwatch.GetTimestamp());
                }

                wasWhite = isWhite;
            }

            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        return flashes;
    }

    private static async Task<double> NextFrameAsync(VideoPlayer player, Func<long> get, Action<long> set)
    {
        double? number = null;
        await WaitAsync(() =>
        {
            var shown = get();
            number = Read(player, ref shown);
            set(shown);
            return number is not null;
        });
        return number!.Value / 2;
    }

    /// <summary>Karenin parlaklığı, 16 çıkarılmış hâliyle (0–219 ölçeğinde).</summary>
    private static double? Read(VideoPlayer player, ref long shown)
    {
        var pixels = new byte[player.FrameWidth * player.FrameHeight * 4];
        return player.TryCopyFrame(pixels, player.FrameWidth * 4, ref shown)
            ? pixels.Skip((10 * player.FrameWidth + 10) * 4).Take(1).Average(value => value) / 255 * 219
            : null;
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        for (var watch = Stopwatch.StartNew(); !condition();)
        {
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "Beklenen durum oluşmadı.");
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>Gerçek aygıt gibi 10 ms'lik bloklarla ses ister ve bip başlangıçlarının anını tutar.</summary>
    private sealed class FakeOutput : IAudioOutput
    {
        private CancellationTokenSource? _stop;
        private Task _loop = Task.CompletedTask;

        public List<long> Beeps { get; } = [];

        public void Start(IAudioSource source)
        {
            _stop = new CancellationTokenSource();
            var token = _stop.Token;
            _loop = Task.Factory.StartNew(() =>
            {
                var buffer = new float[480 * 2];
                var silence = 10_000;
                var watch = Stopwatch.StartNew();
                for (long block = 0; !token.IsCancellationRequested; block++)
                {
                    while (watch.ElapsedMilliseconds < block * 10)
                    {
                        Thread.Sleep(1);
                    }

                    source.Render(buffer);
                    var now = Stopwatch.GetTimestamp();
                    for (var i = 0; i < buffer.Length; i += 2)
                    {
                        if (Math.Abs(buffer[i]) < 0.05f)
                        {
                            silence++;
                            continue;
                        }

                        if (silence > 4800)
                        {
                            lock (Beeps)
                            {
                                Beeps.Add(now + (i / 2 * Stopwatch.Frequency / 48000));
                            }
                        }

                        silence = 0;
                    }
                }
            }, TaskCreationOptions.LongRunning);
        }

        public void Stop()
        {
            _stop?.Cancel();
            _loop.Wait();
        }

        public bool IsHealthy() => true;

        public void Dispose() => Stop();
    }
}
