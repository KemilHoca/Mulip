using Mulip.Application.Playback;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// Çalan bir parça. Dosya okuma ve çözme kendi iş parçacığında yapılır, sonuç iki saniyelik halkaya yazılır;
/// ses iş parçacığı yalnız hazır örnekleri alır ve diski beklemez. İleri sarmak için yeni bir ses açılır.
/// </summary>
internal sealed class Voice : IDisposable
{
    private const int CapacityFrames = AudioFormatInfo.SampleRate * 2;
    private const int ReadyFrames = AudioFormatInfo.SampleRate / 10;
    private const int BlockFrames = 2048;

    private readonly float[] _ring = new float[CapacityFrames * 2];
    private readonly AutoResetEvent _hasRoom = new(false);
    private readonly IAudioDecoderFactory _decoders;
    private readonly long _startFrame;
    private long _written;
    private long _consumed;
    private long _lengthFrames;
    private volatile bool _isOpened;
    private volatile bool _isDecoded;
    private volatile bool _hasFailed;
    private volatile bool _isDisposed;

    public Voice(EngineTrack track, TimeSpan start, IAudioDecoderFactory decoders)
    {
        Track = track;
        _decoders = decoders;
        _startFrame = AudioFormatInfo.ToFrames(start);
        new Thread(Decode) { IsBackground = true, Name = "Mulip çözücü", Priority = ThreadPriority.AboveNormal }.Start();
    }

    public EngineTrack Track { get; }

    public bool HasFailed => _hasFailed;

    public bool IsOpened => _isOpened;

    /// <summary>Takılmadan başlayacak kadar ses hazır.</summary>
    public bool IsReady => _isOpened && (_isDecoded || Available >= ReadyFrames);

    public bool IsFinished => _isDecoded && Available == 0;

    public long LengthFrames => Interlocked.Read(ref _lengthFrames);

    public long PositionFrames => _startFrame + Interlocked.Read(ref _consumed);

    private long Available => Interlocked.Read(ref _written) - Interlocked.Read(ref _consumed);

    /// <summary>İstenen kare sayısı beklemeden verilebilir mi?</summary>
    public bool HasFrames(int frames) => 
        _isDecoded || (_isOpened && Available >= Math.Max(frames, ReadyFrames));

    /// <returns>Verilen kare sayısı. Beklenenden azsa parça bitmiştir veya veri yetişmemiştir.</returns>
    public int Read(Span<float> stereo)
    {
        var frames = (int)Math.Min(stereo.Length / 2, Available);
        var start = (int)(_consumed % CapacityFrames);
        var first = Math.Min(frames, CapacityFrames - start);
        _ring.AsSpan(start * 2, first * 2).CopyTo(stereo);
        _ring.AsSpan(0, (frames - first) * 2).CopyTo(stereo[(first * 2)..]);
        Interlocked.Add(ref _consumed, frames);
        _hasRoom.Set();
        return frames;
    }

    public void Dispose()
    {
        _isDisposed = true;
        _hasRoom.Set();
    }

    private void Decode()
    {
        Stream? stream = null;
        IAudioDecoder? decoder = null;
        try
        {
            stream = Track.Open();
            decoder = _decoders.Open(stream);
            var resampler = new Resampler(decoder);
            Interlocked.Exchange(ref _lengthFrames, resampler.LengthFrames);
            if (_startFrame > 0 && !resampler.Seek(Math.Min(_startFrame, resampler.LengthFrames)))
            {
                throw new InvalidDataException("İleri sarılamadı.");
            }

            _isOpened = true;
            while (!_isDisposed)
            {
                var start = (int)(_written % CapacityFrames);
                var room = (int)Math.Min(CapacityFrames - Available, CapacityFrames - start);
                if (room < BlockFrames && CapacityFrames - Available < BlockFrames)
                {
                    _hasRoom.WaitOne(50);
                    continue;
                }

                var read = resampler.Read(_ring.AsSpan(start * 2, Math.Min(room, BlockFrames) * 2));
                if (read == 0)
                {
                    _isDecoded = true;
                    break;
                }

                Interlocked.Add(ref _written, read);
            }
        }
        catch (Exception)
        {
            // Bozuk dosya, kopan disk veya çözücü hatası: parça başarısız sayılır, uygulama etkilenmez.
            _hasFailed = true;
            _isDecoded = true;
        }
        finally
        {
            decoder?.Dispose();
            stream?.Dispose();
        }
    }
}
