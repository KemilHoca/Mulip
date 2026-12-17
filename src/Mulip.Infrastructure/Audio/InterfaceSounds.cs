using Mulip.Application.Diagnostics;
using Mulip.Application.Notifications;

namespace Mulip.Infrastructure.Audio;

/// <summary>Mulip'in kendi ürettiği kısa tonlar. Hazır ses dosyası kullanılmaz.</summary>
public sealed class InterfaceSounds : IInterfaceSounds, IDisposable
{
    /// <summary>Tampondaki son parça duyulmadan çıkış kapanmasın.</summary>
    private static readonly TimeSpan Tail = TimeSpan.FromMilliseconds(150);

    private readonly SemaphoreSlim _playing = new(1, 1);
    private readonly IAudioOutput _output;

    public InterfaceSounds()
        : this(new SoundFlowAudio())
    {
    }

    internal InterfaceSounds(IAudioOutput output) => _output = output;

    public void Play(NoticeLevel level, int volume) => _ = PlayAsync(level, volume);

    public void Dispose()
    {
        // Süren kısa ses bitmeden aygıt bırakılmaz.
        _playing.Wait(TimeSpan.FromSeconds(1));
        _output.Dispose();
    }

    internal Task PlayAsync(NoticeLevel level, int volume) => volume <= 0 ? Task.CompletedTask : Task.Run(async () =>
    {
        // Art arda gelen bildirimler üst üste binmez; yenisi atlanır.
        if (!await _playing.WaitAsync(0).ConfigureAwait(false))
        {
            return;
        }

        try
        {
            var samples = Render(level, volume / 100f);
            _output.Start(new Clip(samples));
            await Task.Delay(AudioFormatInfo.ToTime(samples.Length / AudioFormatInfo.Channels) + Tail).ConfigureAwait(false);
            _output.Stop();
        }
        catch (IOException exception)
        {
            Errors.Report("interface-sound", exception);
        }
        finally
        {
            _playing.Release();
        }
    });

    /// <summary>Bilgi tek yumuşak ton, uyarı iki eşit ton, hata alçalan iki tondur; düzeyler sesle de ayırt edilir.</summary>
    internal static float[] Render(NoticeLevel level, float volume)
    {
        (double Frequency, double Start)[] notes = level switch
        {
            NoticeLevel.Info => [(880, 0)],
            NoticeLevel.Warning => [(660, 0), (660, 0.16)],
            _ => [(523.25, 0), (349.23, 0.16)],
        };
        const double noteLength = 0.22;
        var frames = (int)((notes[^1].Start + noteLength) * AudioFormatInfo.SampleRate);
        var samples = new float[frames * AudioFormatInfo.Channels];
        foreach (var (frequency, start) in notes)
        {
            var first = (int)(start * AudioFormatInfo.SampleRate);
            for (var frame = first; frame < frames; frame++)
            {
                var time = (double)(frame - first) / AudioFormatInfo.SampleRate;
                if (time >= noteLength)
                {
                    break;
                }

                // Kısa giriş ve sönüm, tık sesini önler.
                var envelope = Math.Min(1, time / 0.008) * Math.Pow(1 - (time / noteLength), 2);
                var value = (float)(Math.Sin(2 * Math.PI * frequency * time) * envelope * 0.35 * volume);
                for (var channel = 0; channel < AudioFormatInfo.Channels; channel++)
                {
                    samples[(frame * AudioFormatInfo.Channels) + channel] += value;
                }
            }
        }

        return samples;
    }

    private sealed class Clip(float[] samples) : IAudioSource
    {
        private int _position;

        public void Render(Span<float> stereo)
        {
            var count = Math.Min(stereo.Length, samples.Length - _position);
            samples.AsSpan(_position, count).CopyTo(stereo);
            stereo[count..].Clear();
            _position += count;
        }
    }
}
