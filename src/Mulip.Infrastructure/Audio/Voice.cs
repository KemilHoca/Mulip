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

    /// <summary>Yumuşak geçiş için şarkının sonunda taranan bölüm.</summary>
    private const int TailSeconds = 20;

    /// <summary>Sondaki sessizliğin en çok bu kadarı atlanır; sıradaki parça 10 saniye önce hazırlandığı için daha uzunu yetişmez.</summary>
    private const int MaxSilenceSeconds = 8;

    /// <summary>
    /// Yalnız gerçekten duyulmayan son (-60 dB ve altı) sessizlik sayılır. 1.1.1'e kadar ölçü şarkının kendi yüksekliğine göreydi;
    /// yavaşça sönen son notalar da atlanıyor ve şarkı erken kesiliyordu (1.1.2).
    /// </summary>
    private const double SilenceLevel = 0.001;

    /// <summary>Baştan sona çok kısık kaydın sonu sessizlik sanılmasın: son, bölümün en yüksek yerinden en az bu kadar (35 dB) kısıktır.</summary>
    private const double SilenceRatio = 0.0178;

    private readonly float[] _ring = new float[CapacityFrames * 2];
    private readonly AutoResetEvent _hasRoom = new(false);
    private readonly IAudioDecoderFactory _decoders;
    private readonly long _startFrame;
    private long _written;
    private long _consumed;
    private long _lengthFrames;
    private long _audibleFrames = -1;
    private volatile bool _isMeasuring;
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

    /// <summary>Sesin gerçekten bittiği yer. <see cref="MeasureEnd"/> bitene kadar parçanın tam uzunluğudur.</summary>
    public long AudibleFrames => Interlocked.Read(ref _audibleFrames) is >= 0 and var frames ? Math.Min(frames, LengthFrames) : LengthFrames;

    public bool IsMeasuring => _isMeasuring;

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

    /// <summary>
    /// Parçanın sonundaki sessizliği ayrı iş parçacığında ölçer. Şarkıların çoğu bir iki saniyelik sessizlikle biter; yumuşak
    /// geçiş dosyanın değil sesin sonuna göre başlamazsa yalnız sessizlik kısılır ve yeni şarkı birden başlamış gibi duyulur.
    /// </summary>
    public void MeasureEnd()
    {
        if (_isMeasuring || Interlocked.Read(ref _audibleFrames) >= 0)
        {
            return;
        }

        _isMeasuring = true;
        new Thread(FindAudibleEnd) { IsBackground = true, Name = "Mulip parça sonu", Priority = ThreadPriority.BelowNormal }.Start();
    }

    private void FindAudibleEnd()
    {
        try
        {
            using var stream = Track.Open();
            using var decoder = _decoders.Open(stream);
            var (rate, channels, length) = (decoder.SampleRate, decoder.Channels, decoder.LengthFrames);
            var start = Math.Max(0, length - ((long)TailSeconds * rate));
            if (start > 0 && !decoder.Seek(start))
            {
                return;
            }

            // 50 ms'lik parçaların ortalama gücü; tek bir çıtırtı "ses var" sayılmaz.
            var window = new float[Math.Max(1, rate / 20) * channels];
            var levels = new List<double>();
            while (!_isDisposed)
            {
                var read = 0;
                while (read < window.Length && decoder.Read(window.AsSpan(read)) is > 0 and var frames)
                {
                    read += frames * channels;
                }

                if (read == 0)
                {
                    break;
                }

                var sum = 0.0;
                foreach (var sample in window.AsSpan(0, read))
                {
                    sum += sample * sample;
                }

                levels.Add(Math.Sqrt(sum / read));
                if (read < window.Length)
                {
                    break;
                }
            }

            if (_isDisposed || levels.Count == 0)
            {
                return;
            }

            var limit = Math.Min(SilenceLevel, levels.Max() * SilenceRatio);
            var last = levels.FindLastIndex(level => level > limit);
            var end = last == levels.Count - 1 || last < 0 ? length : start + ((last + 1L) * (window.Length / channels));
            end = Math.Max(end, length - ((long)MaxSilenceSeconds * rate));
            Interlocked.Exchange(ref _audibleFrames, (long)((double)end * AudioFormatInfo.SampleRate / rate));
        }
        catch (Exception)
        {
            // Ölçülemezse geçiş dosyanın sonuna göre yapılır; parçanın kendisi bozuksa bunu çalan ses bildirir.
        }
        finally
        {
            _isMeasuring = false;
        }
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
