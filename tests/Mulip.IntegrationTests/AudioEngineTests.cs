using Mulip.Application.Playback;
using Mulip.Core.Playback;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Security;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>Ses motorunun ürettiği örnekleri sayısal olarak denetler; hoparlör kullanılmaz.</summary>
public sealed class AudioEngineTests : IDisposable
{
    private const int Rate = AudioFormatInfo.SampleRate;

    private readonly FakeOutput _output = new();
    private readonly FakeDecoders _decoders = new();
    private readonly ManualClock _clock = new();
    private readonly PlaybackEngine _engine;

    public AudioEngineTests()
    {
        _engine = new PlaybackEngine(_output, _decoders, _clock);
        _engine.SetVolume(100, isMuted: false);
    }

    public void Dispose() => _engine.Dispose();

    [Fact]
    public void Track_is_heard_at_its_own_level_and_ends_once()
    {
        _engine.Play(Track(seconds: 1), TimeSpan.Zero, startPaused: false);

        var sound = Render(1.5);

        Assert.Equal(0.5, Peak(sound, 0.2, 0.8), 0.01);
        Assert.Equal(0, Peak(sound, 1.05, 1.5));
        Assert.Equal([EngineEventKind.Ended], Events());
        Assert.Null(_engine.Snapshot.Token);
    }

    [Fact]
    public void Volume_mute_and_fade_change_the_level_smoothly()
    {
        _engine.Play(Track(seconds: 30), TimeSpan.Zero, startPaused: false);
        Render(0.2);
        _engine.SetVolume(50, isMuted: false);
        var half = Render(0.5);
        _engine.SetVolume(50, isMuted: true);
        var muted = Render(0.5);
        _engine.SetVolume(100, isMuted: false);
        _engine.SetFade(0.5);
        var faded = Render(0.5);

        Assert.Equal(0.5 / 8, Peak(half, 0.1, 0.5), 0.01);
        Assert.Equal(0, Peak(muted, 0.1, 0.5));
        Assert.Equal(0.25, Peak(faded, 0.1, 0.5), 0.01);
        Assert.All([half, muted, faded], AssertNoClick);
    }

    [Fact]
    public void Mono_joins_both_channels_and_stereo_brings_them_back()
    {
        // Ses yalnız sol kanalda: stereo'da sağ kulaklık sessizdir.
        _engine.Play(Track(seconds: 30, leftOnly: true), TimeSpan.Zero, startPaused: false);
        var stereo = Render(0.5);
        _engine.Apply(AudioSettings.Default with { IsMono = true });
        var mono = Render(0.5);
        _engine.Apply(AudioSettings.Default);
        var back = Render(0.5);

        Assert.Equal(0.5, Peak(stereo, 0.1, 0.5), 0.01);
        Assert.Equal(0, Right(stereo).Max(Math.Abs));
        Assert.Equal(0.25, Peak(mono, 0.1, 0.5), 0.01);
        Assert.Equal(Left(mono, 0.1, 0.5), Right(mono).Skip(Rate / 10));
        Assert.Equal(0.5, Peak(back, 0.1, 0.5), 0.01);
        Assert.Equal(0, Right(back).Skip(Rate / 10).Max(Math.Abs));
        Assert.All([stereo, mono, back], AssertNoClick);

        static IEnumerable<float> Right(float[] sound) => sound.Where((_, index) => index % 2 == 1);
    }

    [Fact]
    public void Replay_gain_is_applied_per_track()
    {
        _engine.Play(Track(seconds: 5) with { Gain = 0.5 }, TimeSpan.Zero, startPaused: false);

        Assert.Equal(0.25, Peak(Render(1), 0.2, 1), 0.01);
    }

    [Fact]
    public void Prepared_track_follows_without_a_gap()
    {
        // İkinci parça birincinin tam kaldığı fazdan başlar; tek bir kare eksik olsa sinüs kırılırdı.
        var first = Track(seconds: 1);
        var second = Track(seconds: 1, startSeconds: 1);
        _engine.Play(first, TimeSpan.Zero, startPaused: false);
        _engine.Prepare(second);

        var sound = Render(1.9);

        AssertNoClick(sound);
        for (var frame = Rate / 10; frame < sound.Length / 2; frame++)
        {
            Assert.Equal(0.5 * Math.Sin(2 * Math.PI * 440 * frame / Rate), sound[frame * 2], 0.001);
        }

        Assert.Equal((EngineEventKind.TrackStarted, second.Token), Take());
    }

    [Fact]
    public void Crossfade_overlaps_tracks_with_constant_power()
    {
        _engine.Apply(AudioSettings.Default with { CrossfadeSeconds = 2 });
        _engine.Play(Track(seconds: 6, frequency: 440), TimeSpan.Zero, startPaused: false);
        var next = Track(seconds: 6, frequency: 660);
        _engine.Prepare(next);

        var sound = Render(8);

        Assert.Equal(EngineEventKind.TrackStarted, Take().Kind);

        // Geçiş 4. ile 6. saniye arasında; ortasında iki ses de eşit duyulur ve toplam güç düşmez.
        Assert.Equal(0, Level(sound, 660, 3, 3.9), 0.01);
        Assert.Equal(Level(sound, 440, 4.95, 5.05), Level(sound, 660, 4.95, 5.05), 0.05);
        Assert.Equal(0, Level(sound, 440, 6.2, 7), 0.01);
        Assert.Equal(Rms(sound, 2, 3), Rms(sound, 4.5, 5.5), 0.03);
        AssertNoClick(sound);

        // Yeni parça 4. saniyede başladığı için toplam 10. saniyede biter.
        Assert.Equal(4, _engine.Snapshot.Position.TotalSeconds, 0.05);
    }

    [Fact]
    public void Manual_skip_uses_crossfade_and_a_tiny_ramp_without_it()
    {
        _engine.Play(Track(seconds: 30, frequency: 440), TimeSpan.Zero, startPaused: false);
        Render(1);
        _engine.Play(Track(seconds: 30, frequency: 660), TimeSpan.Zero, startPaused: false);
        var quick = Render(0.5);
        Assert.Equal(0, Level(quick, 440, 0.2, 0.5), 0.01);
        AssertNoClick(quick);

        _engine.Apply(AudioSettings.Default with { CrossfadeSeconds = 1 });
        _engine.Play(Track(seconds: 30, frequency: 880), TimeSpan.Zero, startPaused: false);
        var slow = Render(1.5);
        Assert.True(Level(slow, 660, 0.3, 0.5) > 0.1);
        Assert.Equal(0, Level(slow, 660, 1.2, 1.5), 0.01);
    }

    [Fact]
    public void Pause_keeps_the_position_and_seek_jumps_exactly()
    {
        _engine.Play(Track(seconds: 60), TimeSpan.FromSeconds(10), startPaused: false);
        Render(1);
        _engine.Pause();
        Render(0.1);
        var paused = _engine.Snapshot.Position;
        Assert.Equal(0, Peak(Render(1), 0, 1));
        Assert.Equal(paused, _engine.Snapshot.Position);
        Assert.Equal(11.03, paused.TotalSeconds, 0.03);

        _engine.Seek(TimeSpan.FromSeconds(42));
        Assert.Equal(42, _engine.Snapshot.Position.TotalSeconds, 0.001);
        _engine.Resume();
        Render(1);

        Assert.Equal(43, _engine.Snapshot.Position.TotalSeconds, 0.02);

        // Dinlenen süre: atlanan 31 saniye ve duraklatma sayılmaz.
        Assert.Equal(2.03, _engine.Snapshot.Listened.TotalSeconds, 0.05);
    }

    [Fact]
    public void Broken_file_is_reported_and_does_not_stop_the_engine()
    {
        var broken = new EngineTrack(Guid.NewGuid(), () => throw new IOException("disk"), 1);
        _engine.Play(broken, TimeSpan.Zero, startPaused: false);
        Render(0.3);
        Assert.Equal((EngineEventKind.Failed, broken.Token), Take());

        _engine.Play(Track(seconds: 2), TimeSpan.Zero, startPaused: false);
        Assert.Equal(0.5, Peak(Render(1), 0.2, 1), 0.01);
    }

    [Fact]
    public void Loud_sum_never_exceeds_full_scale()
    {
        _engine.Apply(AudioSettings.Default with { CrossfadeSeconds = 3 });
        _engine.Play(Track(seconds: 8, amplitude: 1), TimeSpan.Zero, startPaused: false);
        _engine.Prepare(Track(seconds: 8, amplitude: 1));

        Assert.InRange(Peak(Render(10), 0, 10), 0.9, 0.9901);
    }

    [Theory]
    [InlineData(EqualizerPreset.BassBoost, 60, 5000)]
    [InlineData(EqualizerPreset.Vocal, 1000, 60)]
    [InlineData(EqualizerPreset.Classical, 12000, 1000)]
    public void Equalizer_raises_the_expected_band_without_clipping(EqualizerPreset preset, int louder, int quieter)
    {
        _engine.Apply(AudioSettings.Default with { Preset = preset });

        Assert.True(Response(louder) > Response(quieter) * 1.2);
        Assert.InRange(Response(louder), 0.4, 0.51);

        double Response(int frequency)
        {
            _engine.Play(Track(seconds: 5, frequency: frequency), TimeSpan.Zero, startPaused: false);
            return Peak(Render(1), 0.5, 1);
        }
    }

    [Fact]
    public void Changing_the_equalizer_while_playing_does_not_click()
    {
        _engine.Play(Track(seconds: 30, frequency: 100), TimeSpan.Zero, startPaused: false);
        var before = Render(1);
        _engine.Apply(AudioSettings.Default with { Preset = EqualizerPreset.Rock });
        AssertNoClick([.. before[^200..], .. Render(1)]);
    }

    [Theory]
    [InlineData(44100, 2)]
    [InlineData(96000, 2)]
    [InlineData(192000, 2)]
    [InlineData(22050, 1)]
    [InlineData(48000, 6)]
    public void Every_rate_and_channel_layout_keeps_pitch_length_and_level(int sampleRate, int channels)
    {
        _engine.Play(Track(seconds: 2, frequency: 1000, sampleRate: sampleRate, channels: channels), TimeSpan.Zero, startPaused: false);

        var sound = Render(2.5);

        Assert.Equal(0.5, Level(sound, 1000, 0.5, 1.5), 0.02);
        Assert.True(Residual(sound, 1000, 0.5, 1.5) < 0.001, $"Bozulma: {Residual(sound, 1000, 0.5, 1.5)}");
        Assert.Equal(0, Peak(sound, 2.05, 2.5));
        Assert.True(Peak(sound, 1.9, 1.99) > 0.45);
    }

    [Fact]
    public void Frequencies_above_the_output_range_are_removed_instead_of_folding_back()
    {
        // 30 kHz duyulmaz; basit dönüştürücü bunu 18 kHz'lik bir ıslığa çevirirdi.
        _engine.Play(Track(seconds: 2, frequency: 30000, sampleRate: 96000), TimeSpan.Zero, startPaused: false);

        Assert.True(Peak(Render(1), 0.3, 1) < 0.001);
    }

    [Fact]
    public void Device_is_released_when_idle_and_loss_pauses_playback()
    {
        _engine.Play(Track(seconds: 60), TimeSpan.Zero, startPaused: false);
        Render(0.5);
        Assert.True(_output.IsRunning);

        _output.Healthy = false;
        _clock.Now += TimeSpan.FromSeconds(3);
        Assert.Equal([EngineEventKind.DeviceLost], Events());
        Assert.False(_output.IsRunning);
        Assert.Equal(0.5, _engine.Snapshot.Position.TotalSeconds, 0.05);

        _output.Healthy = true;
        _engine.Resume();
        Assert.True(_output.IsRunning);
        _engine.Pause();
        Render(0.1);
        Events();
        _clock.Now += TimeSpan.FromSeconds(4);
        Events();
        Assert.False(_output.IsRunning);
    }

    [Fact]
    public void Starting_without_any_device_is_reported()
    {
        _output.FailsToStart = true;
        _engine.Play(Track(seconds: 5), TimeSpan.Zero, startPaused: false);

        Assert.Equal(EngineEventKind.DeviceLost, Take().Kind);
    }

    /// <summary>Gerçek FLAC, gerçek kitaplık ve varsa gerçek ses aygıtı; ses düzeyi sıfırdır.</summary>
    [Fact]
    public async Task Real_flac_plays_on_the_real_device()
    {
        var folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
        try
        {
            var file = MediaFixture.CreateAudio(folder, "a.flac", "flac", seconds: 20, sampleRate: 96000, channels: 1);
            using var audio = new SoundFlowAudio();
            using (var stream = File.OpenRead(file))
            using (var decoder = audio.Open(stream))
            {
                Assert.Equal((96000, 1, 96000 * 20), (decoder.SampleRate, decoder.Channels, decoder.LengthFrames));
            }

            Assert.Throws<InvalidDataException>(() => audio.Open(new MemoryStream("flac değil"u8.ToArray())));

            using var engine = new PlaybackEngine(audio, audio, TimeProvider.System);
            engine.SetVolume(0, isMuted: true);
            engine.Play(new EngineTrack(Guid.NewGuid(), () => File.OpenRead(file), 1), TimeSpan.FromSeconds(5), startPaused: false);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            if (engine.TryTakeEvent(out var lost) && lost.Kind == EngineEventKind.DeviceLost)
            {
                Assert.Skip("Bu bilgisayarda ses aygıtı yok.");
            }

            Assert.InRange(engine.Snapshot.Position.TotalSeconds, 5.5, 7);
            Assert.Equal(20, engine.Snapshot.Duration.TotalSeconds, 0.01);
            await Task.Delay(1500, TestContext.Current.CancellationToken);
            Assert.False(engine.TryTakeEvent(out _));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Şarkının sonundaki sessizlikte değil, sesin bittiği yerde kısılır; yeni şarkı sessizliğin ardından birden başlamaz.</summary>
    [Fact]
    public void Crossfade_starts_before_the_silent_end_of_the_song()
    {
        var (first, second) = (Track(6, sampleRate: 44100, silentFrom: 4), Track(4, 660));
        _engine.Apply(AudioSettings.Default with { CrossfadeSeconds = 1 });
        _engine.Play(first, TimeSpan.Zero, startPaused: false);
        _engine.Prepare(second);
        var sound = Render(5);

        // Ses 4. saniyede bitiyor: geçiş 3–4 arasındadır ve ortasında ikisi de duyulur.
        Assert.Equal(0.5, Level(sound, 440, 2.5, 2.9), 0.02);
        Assert.InRange(Level(sound, 440, 3.45, 3.55), 0.3, 0.4);
        Assert.InRange(Level(sound, 660, 3.45, 3.55), 0.3, 0.4);
        Assert.Equal(0.5, Level(sound, 660, 4.2, 4.8), 0.02);
        AssertNoClick(sound);

        Assert.True(_engine.TryTakeEvent(out var started));
        Assert.Equal((EngineEventKind.TrackStarted, second.Token), (started.Kind, started.Token));
        Assert.Equal(3, started.PreviousEnd!.Value.TotalSeconds, 0.06);
    }

    /// <summary>Aynı ölçüm gerçek FLAC dosyasında: sonda tam sessizlik yerine çok kısık gürültü vardır.</summary>
    [Fact]
    public void Quiet_end_of_a_real_flac_is_found()
    {
        MediaFixture.RequireFfmpeg();
        var folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
        try
        {
            var file = Path.Combine(folder, "a.flac");
            MediaFixture.Run("-f", "lavfi", "-i", "sine=f=440:r=44100:d=30", "-f", "lavfi", "-i", "anoisesrc=r=44100:d=33:a=0.001",
                "-filter_complex", "[0]apad=whole_dur=33[a];[a][1]amix=normalize=0", "-ac", "2", "-c:a", "flac", file);
            using var audio = new SoundFlowAudio();
            using var voice = new Voice(new EngineTrack(Guid.NewGuid(), () => File.OpenRead(file), 1), TimeSpan.Zero, audio);
            Assert.True(SpinWait.SpinUntil(() => voice.LengthFrames > 0, 5000));
            voice.MeasureEnd();
            Assert.True(SpinWait.SpinUntil(() => !voice.IsMeasuring, 10_000));
            Assert.Equal(33, (double)voice.LengthFrames / Rate, 0.1);
            Assert.Equal(30, (double)voice.AudibleFrames / Rate, 0.1);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Şarkının kısık ama duyulan sonu (burada iki saniye, -48 dB) sessizlik sayılmaz; yalnız ardındaki boşluk atlanır (1.1.2).</summary>
    [Fact]
    public void Fading_end_that_is_still_heard_is_not_skipped()
    {
        MediaFixture.RequireFfmpeg();
        var folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
        try
        {
            var file = Path.Combine(folder, "a.flac");
            MediaFixture.Run("-f", "lavfi", "-i", "sine=f=440:r=44100:d=30", "-af", "volume='if(lt(t,28),4,0.06)':eval=frame,apad=whole_dur=32",
                "-ac", "2", "-c:a", "flac", file);
            using var audio = new SoundFlowAudio();
            using var voice = new Voice(new EngineTrack(Guid.NewGuid(), () => File.OpenRead(file), 1), TimeSpan.Zero, audio);
            Assert.True(SpinWait.SpinUntil(() => voice.LengthFrames > 0, 5000));
            voice.MeasureEnd();
            Assert.True(SpinWait.SpinUntil(() => !voice.IsMeasuring, 10_000));
            Assert.Equal(30, (double)voice.AudibleFrames / Rate, 0.1);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Geçiş kapalıyken hiçbir şey atlanmaz: albümler boşluklarıyla, kesintisiz çalar.</summary>
    [Fact]
    public void Silent_end_is_kept_without_crossfade()
    {
        _engine.Play(Track(3, silentFrom: 1), TimeSpan.Zero, startPaused: false);
        _engine.Prepare(Track(2, 660));
        var sound = Render(4);
        Assert.True(Peak(sound, 1.1, 2.9) < 0.001);
        Assert.Equal(0.5, Level(sound, 660, 3.2, 3.8), 0.02);
    }

    /// <summary>Geçiş bir ses bloğunun ortasına denk gelince giden parça da tam o noktadan sürer.</summary>
    [Fact]
    public void Crossfade_starting_inside_a_block_does_not_click()
    {
        _engine.Apply(AudioSettings.Default with { CrossfadeSeconds = 1 });
        _engine.Play(Track(3.0041), TimeSpan.Zero, startPaused: false);
        _engine.Prepare(Track(3, 660));
        var sound = Render(3.5);
        AssertNoClick(sound);
        Assert.InRange(Level(sound, 440, 2.45, 2.55), 0.3, 0.4);
    }

    /// <summary>Şifreli biçim henüz uygulamaya bağlı değildir; burada oynatıcıyla birlikte çalıştığı denenir.</summary>
    [Fact]
    public void Encrypted_music_decodes_to_the_same_samples_and_damage_is_reported()
    {
        var folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;
        try
        {
            // Gürültü sıkışmaz; dosya birkaç şifreli parçaya yayılır.
            MediaFixture.RequireFfmpeg();
            var file = Path.Combine(folder, "a.flac");
            MediaFixture.Run("-f", "lavfi", "-i", "anoisesrc=r=44100:d=30:a=0.5", "-ac", "2", "-c:a", "flac", file);
            var plain = File.ReadAllBytes(file);
            Assert.True(plain.Length > 3 << 20);

            using var key = MasterKey.Generate();
            var (account, song) = (Guid.NewGuid(), Guid.NewGuid());
            var encrypted = new MemoryStream();
            EncryptedMedia.Encrypt(key, account, song, new MemoryStream(plain), encrypted);

            using var audio = new SoundFlowAudio();
            using var expected = audio.Open(new MemoryStream(plain));
            using var opened = EncryptedMedia.OpenRead(key, account, song, new MemoryStream(encrypted.ToArray()));
            using var actual = audio.Open(opened);
            Assert.Equal(expected.LengthFrames, actual.LengthFrames);
            foreach (var second in (int[])[0, 21, 3, 29, 12])
            {
                Assert.True(expected.Seek(second * 44100) && actual.Seek(second * 44100));
                var (left, right) = (new float[40000], new float[40000]);
                Assert.Equal(20000, expected.Read(left));
                Assert.Equal(20000, actual.Read(right));
                Assert.Equal(left, right);
            }

            var damaged = encrypted.ToArray();
            damaged[(2 << 20) + 500] ^= 1;
            using var reader = EncryptedMedia.OpenRead(key, account, song, new MemoryStream(damaged));
            using var broken = audio.Open(reader);
            var buffer = new float[8192];
            Assert.Throws<IOException>(() =>
            {
                while (broken.Read(buffer) > 0)
                {
                }
            });
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static EngineTrack Track(
        double seconds, double frequency = 440, double amplitude = 0.5, int sampleRate = Rate, int channels = 2, double startSeconds = 0, double silentFrom = 3600, bool leftOnly = false)
    {
        var specification = FormattableString.Invariant($"{seconds}|{frequency}|{amplitude}|{sampleRate}|{channels}|{startSeconds}|{silentFrom}|{(leftOnly ? 1 : 0)}");
        return new EngineTrack(Guid.NewGuid(), () => new MemoryStream(System.Text.Encoding.UTF8.GetBytes(specification)), 1);
    }

    private float[] Render(double seconds)
    {
        const int Block = 480;
        var sound = new float[(int)(seconds * Rate) * 2];
        for (var start = 0; start < sound.Length; start += Block * 2)
        {
            Assert.True(SpinWait.SpinUntil(() => _engine.IsBuffered(Block), 5000), "Çözücü yetişmedi.");
            _engine.Render(sound.AsSpan(start, Math.Min(Block * 2, sound.Length - start)));
        }

        Assert.All(sound, sample => Assert.True(float.IsFinite(sample)));
        return sound;
    }

    private List<EngineEventKind> Events()
    {
        var kinds = new List<EngineEventKind>();
        while (_engine.TryTakeEvent(out var engineEvent))
        {
            kinds.Add(engineEvent.Kind);
        }

        return kinds;
    }

    private (EngineEventKind Kind, Guid Token) Take()
    {
        Assert.True(_engine.TryTakeEvent(out var engineEvent));
        return (engineEvent.Kind, engineEvent.Token);
    }

    private static IEnumerable<float> Left(float[] sound, double from, double to) =>
        Enumerable.Range((int)(from * Rate), (int)((to - from) * Rate)).Select(frame => sound[frame * 2]);

    private static double Peak(float[] sound, double from, double to) => Left(sound, from, to).Max(Math.Abs);

    private static double Rms(float[] sound, double from, double to) =>
        Math.Sqrt(Left(sound, from, to).Average(sample => (double)sample * sample));

    /// <summary>Verilen frekansın genliği.</summary>
    private static double Level(float[] sound, double frequency, double from, double to) => Fit(sound, frequency, from, to).Amplitude;

    /// <summary>Beklenen sinüs çıkarılınca kalan ses: bozulma ve gürültü.</summary>
    private static double Residual(float[] sound, double frequency, double from, double to) => Fit(sound, frequency, from, to).Noise;

    private static (double Amplitude, double Noise) Fit(float[] sound, double frequency, double from, double to)
    {
        var samples = Left(sound, from, to).ToArray();
        double sine = 0, cosine = 0;
        for (var index = 0; index < samples.Length; index++)
        {
            var angle = 2 * Math.PI * frequency * index / Rate;
            sine += samples[index] * Math.Sin(angle) * 2 / samples.Length;
            cosine += samples[index] * Math.Cos(angle) * 2 / samples.Length;
        }

        var rest = Math.Sqrt(samples.Select((sample, index) =>
        {
            var angle = 2 * Math.PI * frequency * index / Rate;
            return Math.Pow(sample - (sine * Math.Sin(angle)) - (cosine * Math.Cos(angle)), 2);
        }).Average());
        return (Math.Sqrt((sine * sine) + (cosine * cosine)), rest);
    }

    /// <summary>Testteki en yüksek sinüsün izin verdiğinden hızlı sıçrama "tık" sesidir.</summary>
    private static void AssertNoClick(float[] sound)
    {
        for (var frame = 1; frame < sound.Length / 2; frame++)
        {
            var jump = Math.Abs(sound[frame * 2] - sound[(frame - 1) * 2]);
            Assert.True(jump < 0.085, $"{frame}. karede {jump:0.000} sıçrama var.");
        }
    }

    private sealed class FakeOutput : IAudioOutput
    {
        public bool IsRunning { get; private set; }

        public bool Healthy { get; set; } = true;

        public bool FailsToStart { get; set; }

        public void Start(IAudioSource source) => IsRunning = FailsToStart ? throw new IOException("aygıt yok") : true;

        public void Stop() => IsRunning = false;

        public bool IsHealthy() => Healthy;

        public void Dispose() => IsRunning = false;
    }

    /// <summary>Akıştaki tarife göre sinüs üretir.</summary>
    private sealed class FakeDecoders : IAudioDecoderFactory
    {
        public IAudioDecoder Open(Stream stream)
        {
            var parts = new StreamReader(stream).ReadToEnd().Split('|')
                .Select(part => double.Parse(part, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            return new Sine(parts[0], parts[1], parts[2], (int)parts[3], (int)parts[4], parts[5], parts[6], parts[7] == 1);
        }

        private sealed class Sine(double seconds, double frequency, double amplitude, int rate, int channels, double start, double silentFrom, bool leftOnly) : IAudioDecoder
        {
            private long _frame;

            public int SampleRate => rate;

            public int Channels => channels;

            public long LengthFrames => (long)(seconds * rate);

            public int Read(Span<float> interleaved)
            {
                var frames = (int)Math.Min(interleaved.Length / channels, LengthFrames - _frame);
                for (var index = 0; index < frames; index++)
                {
                    var value = _frame + index >= silentFrom * rate ? 0 : amplitude * Math.Sin(2 * Math.PI * frequency * (((_frame + index) / (double)rate) + start));
                    interleaved.Slice(index * channels, channels).Fill((float)value);
                    if (leftOnly)
                    {
                        interleaved[(index * channels) + 1] = 0;
                    }
                }

                _frame += frames;
                return frames;
            }

            public bool Seek(long frame)
            {
                _frame = frame;
                return frame <= LengthFrames;
            }

            public void Dispose()
            {
            }
        }
    }
}
