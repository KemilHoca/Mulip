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
    private Thread? _feeder;
    private long _position;
    private volatile Exception? _failure;
    private volatile bool _isStopping;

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
            if (_failure is not null || LengthFrames - _position > SampleRate / 2)
            {
                throw new IOException("Müzik dosyası okunamadı.", _failure);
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
        _failure = null;
        _isStopping = false;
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

        var input = _process.StandardInput.BaseStream;
        _feeder = new Thread(() => Feed(input, fragment.Offset)) { IsBackground = true, Name = "Mulip AAC okuma" };
        _feeder.Start();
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

    private void Feed(Stream input, long offset)
    {
        var buffer = new byte[64 * 1024];
        try
        {
            using (input)
            {
                if (Copy(input, buffer, 0, _index.HeaderSize))
                {
                    Copy(input, buffer, offset, _stream.Length - offset);
                }
            }
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or UnauthorizedAccessException)
        {
            // Süreç kapanınca boru kopar; bu beklenen bir durumdur. Sürecin kendi hatası, ses eksik kalınca anlaşılır.
        }
    }

    /// <returns>Dosya okunamadıysa veya durdurulduysa <c>false</c>.</returns>
    private bool Copy(Stream input, byte[] buffer, long offset, long count)
    {
        while (count > 0 && !_isStopping)
        {
            int read;
            try
            {
                _stream.Position = offset;
                read = _stream.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                _failure = exception;
                return false;
            }

            if (read == 0)
            {
                _failure = new EndOfStreamException();
                return false;
            }

            input.Write(buffer, 0, read);
            (offset, count) = (offset + read, count - read);
        }

        return !_isStopping;
    }

    /// <summary>Akışı bırakır; okuyan iş parçacığı bitmeden akışa yeniden dokunulmaz.</summary>
    private void Stop()
    {
        _isStopping = true;
        if (_process is { } process)
        {
            _process = null;
            _ffmpeg.Kill(process);
            _feeder?.Join();
            _feeder = null;
            _ffmpeg.Release(process);
        }
    }
}
