using Mulip.Application.Notifications;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Diagnostics;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

public sealed class ErrorLogTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly ManualClock _clock = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Records_where_it_happened_but_never_the_message()
    {
        var log = new ErrorLog(_folder, "1.0", _clock);
        var secret = Path.Combine(_folder, "Gizli Şarkı", "parola123.flac");
        log.Write("import", Catch(() => File.ReadAllBytes(secret)));
        log.Write("account", Catch(() => throw new InvalidOperationException("dış parola123", new IOException("iç parola123"))));

        var text = string.Join("\n", Directory.GetFiles(_folder).Select(File.ReadAllText));
        Assert.DoesNotContain("parola123", text);
        Assert.DoesNotContain("Gizli", text);
        Assert.DoesNotContain(Environment.UserName, text);

        var reports = new ErrorLog(_folder, "1.0", _clock).Read();
        Assert.Equal(["System.InvalidOperationException", "System.IO.IOException"], reports[0].Types);
        Assert.Equal(("import", "1.0"), (reports[1].Place, reports[1].Version));
        Assert.Contains(reports[1].Frames, frame => frame.Contains("File.ReadAllBytes", StringComparison.Ordinal));
    }

    [Fact]
    public void New_version_removes_old_records_and_only_those()
    {
        new ErrorLog(_folder, "1.0", _clock).Write("import", Catch(() => throw new IOException()));
        File.WriteAllText(Path.Combine(_folder, "notlarim.txt"), "benim");

        var updated = new ErrorLog(_folder, "1.1", _clock);

        Assert.Empty(updated.Read());
        Assert.Equal(["notlarim.txt"], Directory.GetFiles(_folder).Select(Path.GetFileName));
    }

    [Fact]
    public void Repeated_error_is_counted_and_the_log_is_limited()
    {
        var log = new ErrorLog(_folder, "1.0", _clock);
        var same = Catch(() => throw new IOException());
        log.Write("import", same);
        log.Write("import", same);
        Assert.Equal(2, Assert.Single(log.Read()).Count);

        for (var i = 0; i < ErrorLog.Limit + 10; i++)
        {
            log.Write($"place-{i}", same);
        }

        Assert.Equal(ErrorLog.Limit, log.Read().Count);
        Assert.True(log.Clear());
        Assert.Empty(log.Read());
    }

    [Fact]
    public void Unwritable_or_damaged_log_never_throws()
    {
        var file = Path.Combine(_folder, "dosya");
        File.WriteAllText(file, "");
        var blocked = new ErrorLog(file, "1.0", _clock);
        blocked.Write("import", new IOException());
        Assert.Empty(blocked.Read());

        File.WriteAllText(Path.Combine(_folder, "errors-1.0.json"), "{bozuk");
        var log = new ErrorLog(_folder, "1.0", _clock);
        log.Write("import", new IOException());
        Assert.Single(log.Read());
    }

    [Theory]
    [InlineData(NoticeLevel.Info)]
    [InlineData(NoticeLevel.Warning)]
    [InlineData(NoticeLevel.Error)]
    public void Interface_sounds_are_short_quiet_and_start_and_end_silent(NoticeLevel level)
    {
        var samples = InterfaceSounds.Render(level, 1);

        Assert.InRange(samples.Length / 2.0 / AudioFormatInfo.SampleRate, 0.1, 0.5);
        Assert.InRange(samples.Max(Math.Abs), 0.1, 0.75);
        Assert.InRange(Math.Abs(samples[0]), 0, 0.001);
        Assert.InRange(Math.Abs(samples[^1]), 0, 0.001);
        Assert.All(InterfaceSounds.Render(level, 0), sample => Assert.Equal(0, sample));
    }

    [Fact]
    public async Task Missing_sound_device_is_ignored_and_the_output_is_always_released()
    {
        var broken = new Output { Fails = true };
        using (var sounds = new InterfaceSounds(broken))
        {
            await sounds.PlayAsync(NoticeLevel.Error, 50);
            broken.Fails = false;
            await sounds.PlayAsync(NoticeLevel.Info, 50);
            await sounds.PlayAsync(NoticeLevel.Info, 0);
        }

        Assert.Equal((1, 1, true), (broken.Started, broken.Stopped, broken.IsDisposed));
    }

    private static Exception Catch(Action action) => Record.Exception(action)!;

    private sealed class Output : IAudioOutput
    {
        public bool Fails { get; set; }

        public int Started { get; private set; }

        public int Stopped { get; private set; }

        public bool IsDisposed { get; private set; }

        public void Start(IAudioSource source)
        {
            if (Fails)
            {
                throw new IOException("Aygıt yok.");
            }

            Started++;
            source.Render(new float[512]);
        }

        public void Stop() => Stopped++;

        public bool IsHealthy() => true;

        public void Dispose() => IsDisposed = true;
    }
}
