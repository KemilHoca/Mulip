using System.Diagnostics;
using System.Runtime.InteropServices;
using Mulip.Application.Videos;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Videos;

/// <summary>Videonun sesini 48 kHz stereo olarak ayrı süreçte çözer ve yaklaşık bir saniyesini önden tutar.</summary>
internal sealed class SoundReader : IDisposable
{
    private const int Capacity = AudioFormatInfo.SampleRate * AudioFormatInfo.Channels;
    private const int ReadyLevel = Capacity / 8;

    private readonly FfmpegRunner _ffmpeg;
    private readonly Process _process;
    private readonly PipeFeeder? _feeder;
    private readonly object _lock = new();
    private readonly float[] _ring = new float[Capacity];
    private int _head;
    private int _count;
    private bool _isDisposed;
    private bool _hasEnded;

    public SoundReader(FfmpegRunner ffmpeg, VideoRequest request, TimeSpan start)
    {
        _ffmpeg = ffmpeg;
        var input = VideoInput.Open(request.Source, start, "mov,mp4,m4a");
        try
        {
            _process = ffmpeg.Start(
            [
                "-hide_banner", "-v", "error", .. input.Arguments,
                "-map", "0:a:0", "-vn",
                // Ses görüntüden geç başlıyorsa başına sessizlik konur; ikisi aynı sıfırdan sayılır.
                "-af", $"{input.AudioFilter}aresample=async=1:first_pts=0",
                "-f", "f32le", "-ar", "48000", "-ac", "2", "pipe:1",
            ], keepsInput: input.Feed is not null);
        }
        catch
        {
            input.Feed?.Dispose();
            throw;
        }

        if (input.Feed is { } feed)
        {
            _feeder = new PipeFeeder(feed, _process.StandardInput.BaseStream, "Mulip video sesi okuma");
        }

        new Thread(Read) { IsBackground = true, Name = "Mulip video sesi" }.Start();
    }

    public bool IsReady
    {
        get
        {
            lock (_lock)
            {
                return _count >= ReadyLevel || _hasEnded;
            }
        }
    }

    /// <summary>Ses iş parçacığında çağrılır; beklemez.</summary>
    /// <returns>Saatin ilerleyebileceği kare sayısı. Ses bittiyse sessizlikle birlikte tamamı.</returns>
    public int Take(Span<float> target)
    {
        lock (_lock)
        {
            var samples = Math.Min(target.Length, _count);
            var first = Math.Min(samples, Capacity - _head);
            _ring.AsSpan(_head, first).CopyTo(target);
            _ring.AsSpan(0, samples - first).CopyTo(target[first..]);
            _head = (_head + samples) % Capacity;
            _count -= samples;
            target[samples..].Clear();
            Monitor.Pulse(_lock);
            return (_hasEnded ? target.Length : samples) / AudioFormatInfo.Channels;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            Monitor.PulseAll(_lock);
        }

        _feeder?.Stop(() => _ffmpeg.Kill(_process));
        _ffmpeg.Release(_process);
    }

    private void Read()
    {
        var buffer = new float[8192];
        try
        {
            var stream = _process.StandardOutput.BaseStream;
            while (true)
            {
                var bytes = MemoryMarshal.AsBytes(buffer.AsSpan());
                var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false) / (sizeof(float) * AudioFormatInfo.Channels);
                if (read == 0 || !Add(buffer.AsSpan(0, read * AudioFormatInfo.Channels)))
                {
                    break;
                }
            }
        }
        catch (Exception exception) when (exception is IOException or InvalidOperationException)
        {
            // Süreç durduruldu; kalan bölüm sessizdir.
        }

        lock (_lock)
        {
            _hasEnded = true;
        }
    }

    private bool Add(ReadOnlySpan<float> samples)
    {
        lock (_lock)
        {
            while (Capacity - _count < samples.Length && !_isDisposed)
            {
                Monitor.Wait(_lock);
            }

            if (_isDisposed)
            {
                return false;
            }

            var tail = (_head + _count) % Capacity;
            var first = Math.Min(samples.Length, Capacity - tail);
            samples[..first].CopyTo(_ring.AsSpan(tail));
            samples[first..].CopyTo(_ring);
            _count += samples.Length;
            return true;
        }
    }
}
