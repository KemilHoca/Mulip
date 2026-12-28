using System.Diagnostics;
using System.Runtime.InteropServices;
using Mulip.Application.Import;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// AAC'yi ayrı süreçteki FFmpeg ile çözer; ses kitaplığı AAC açamaz. Dosyayı Mulip okur ve FFmpeg'e borudan verir: FFmpeg dosyayı
/// açmadığı için çalan şarkı da silinebilir ve kaynağın diskteki bir dosya olması gerekmez.
/// </summary>
internal sealed class AacDecoder : IAudioDecoder
{
    private readonly FfmpegRunner _ffmpeg;
    private readonly Stream _stream;
    private readonly AacIndex _index;
    private Process? _process;
    private PipeFeeder? _feeder;
    private long _position;

    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    public AacDecoder(FfmpegRunner ffmpeg, Stream stream)
    {
        (_ffmpeg, _stream) = (ffmpeg, stream);
        try
        {
            _index = AacIndex.Read(stream);
        }
        catch (Exception exception) when (exception is ArgumentException or EndOfStreamException)
        {
            throw new InvalidDataException("AAC dosyası bozuk.", exception);
        }
    }

    public int SampleRate => _index.SampleRate;

    public int Channels => _index.Channels;

    public long LengthFrames => _index.LengthFrames;

    private int FrameSize => sizeof(float) * Channels;

    public int Read(Span<float> interleaved)
    {
        if (interleaved.Length < Channels || _position >= LengthFrames)
        {
            return 0;
        }

        if (_process is null)
        {
            Start(_position);
        }

        var read = ReadFrames(MemoryMarshal.AsBytes(interleaved[..(interleaved.Length / Channels * Channels)]));
        if (read == 0)
        {
            // Son paket kısa olabilir; bundan fazlası eksikse ses bitmemiş, FFmpeg durmuştur.
            if (_feeder?.Failure is not null || LengthFrames - _position > SampleRate / 2)
            {
                throw new IOException("Müzik dosyası okunamadı.", _feeder?.Failure);
            }

            _position = LengthFrames;
        }

        _position += read;
        return read;
    }

    public bool Seek(long frame)
    {
        if (frame < 0 || frame > LengthFrames)
        {
            return false;
        }

        Stop();
        _position = frame;
        return true;
    }

    public void Dispose() => Stop();

    private void Start(long frame)
    {
        var fragment = _index.FragmentFor(frame);
        try
        {
            _process = _ffmpeg.Start(
            [
                "-hide_banner", "-v", "error",
                "-protocol_whitelist", "pipe", "-format_whitelist", "mov,mp4,m4a", "-f", "mp4", "-i", "pipe:0",
                "-map", "0:a:0", "-ar", $"{SampleRate}", "-ac", $"{Channels}", "-f", "f32le", "pipe:1",
            ], keepsInput: true);
        }
        catch (MediaException exception)
        {
            throw new IOException("Müzik dosyası çözülemedi.", exception);
        }

        _feeder = new PipeFeeder(
            new SplicedStream(_stream, [(0, _index.HeaderSize), (fragment.Offset, _stream.Length - fragment.Offset)], ownsSource: false),
            _process.StandardInput.BaseStream, "Mulip AAC okuma");
        Skip(frame - fragment.StartFrame);
    }

    /// <summary>Parçanın başı ile istenen yer arasındaki sesi atar.</summary>
    private void Skip(long frames)
    {
        var buffer = new byte[4096 * FrameSize];
        while (frames > 0 && ReadFrames(buffer.AsSpan(0, (int)Math.Min(frames, 4096) * FrameSize)) is > 0 and var read)
        {
            frames -= read;
        }
    }

    private int ReadFrames(Span<byte> target) =>
        _process!.StandardOutput.BaseStream.ReadAtLeast(target, target.Length, throwOnEndOfStream: false) / FrameSize;

    /// <summary>Akışı bırakır; okuyan iş parçacığı bitmeden akışa yeniden dokunulmaz.</summary>
    private void Stop()
    {
        if (_process is { } process)
        {
            _process = null;
            _feeder?.Stop(() => _ffmpeg.Kill(process));
            _feeder = null;
            _ffmpeg.Release(process);
        }
    }
}
