using System.Diagnostics;
using Mulip.Application.Import;
using Mulip.Application.Videos;
using Mulip.Infrastructure.Audio;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Videos;

/// <summary>
/// Görüntüyü sese göre gösterir: saat, ses aygıtına verilen örnek sayısıdır. Ses yoksa veya aygıt açılamazsa
/// bilgisayarın saati kullanılır.
/// </summary>
internal sealed class VideoPlayer : IVideoPlayer, IAudioSource
{
    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan IdleLimit = TimeSpan.FromSeconds(3);

    private readonly FfmpegRunner _ffmpeg;
    private readonly VideoRequest _request;
    private readonly IAudioOutput? _output;
    private readonly Lock _lock = new();
    private readonly SemaphoreSlim _outputLock = new(1, 1);
    private FrameReader? _frames;
    private SoundReader? _sound;

    /// <summary>Okuyucunun başladığı konum ve oradan beri geçen süre.</summary>
    private TimeSpan _start;
    private TimeSpan _elapsed;
    private long _lastMark = Stopwatch.GetTimestamp();

    /// <summary>Son ses bloğunun süresi; iki blok arasında saat bununla sınırlı ilerletilir.</summary>
    private TimeSpan _block;

    /// <summary>Ses okuyucusundan alınan kare sayısı; duraklatırken kısılan bölüm de sayılır, böylece görüntü kaymaz.</summary>
    private long _taken;
    private bool _wantsPlay;
    private bool _isRunning;
    private bool _hasFailed;
    private bool _hasEnded;
    private bool _isOutputRunning;
    private bool _outputFailed;
    private bool _isDisposed;
    private float _volume = 1;
    private float _level;
    private int _generation;
    private long _pausedSince;
    private long _lastHealthCheck = Stopwatch.GetTimestamp();

    public VideoPlayer(FfmpegRunner ffmpeg, VideoRequest request, int width, int height, IAudioOutput? output)
    {
        _ffmpeg = ffmpeg;
        _request = request;
        _output = request.Info.HasAudio && !request.IsLoop ? output : null;
        FrameWidth = width;
        FrameHeight = height;
        Open(TimeSpan.Zero);
    }

    public int FrameWidth { get; }

    public int FrameHeight { get; }

    public VideoPlayerState State
    {
        get
        {
            lock (_lock)
            {
                Advance();
                return _hasFailed ? VideoPlayerState.Failed
                    : _hasEnded ? VideoPlayerState.Ended
                    : !_wantsPlay ? VideoPlayerState.Paused
                    : _isRunning ? VideoPlayerState.Playing
                    : VideoPlayerState.Loading;
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_lock)
            {
                Advance();
                var position = Now();
                return _request.IsLoop || position < _request.Info.Duration ? position : _request.Info.Duration;
            }
        }
    }

    private bool UsesAudioClock => _sound is not null && _isOutputRunning;

    public void Play()
    {
        lock (_lock)
        {
            if (_isDisposed || _hasFailed)
            {
                return;
            }

            if (_hasEnded)
            {
                Open(TimeSpan.Zero);
            }

            _wantsPlay = true;
        }

        StartOutput();
    }

    public void Pause()
    {
        lock (_lock)
        {
            if (_wantsPlay)
            {
                Advance();
                _elapsed = Now() - _start;
                _wantsPlay = false;
                _isRunning = false;
                _pausedSince = Stopwatch.GetTimestamp();
            }
        }
    }

    public void Seek(TimeSpan position)
    {
        lock (_lock)
        {
            if (_isDisposed || _request.IsLoop)
            {
                return;
            }

            // Tam sona atlanınca gösterilecek kare kalmaz.
            var last = _request.Info.Duration - TimeSpan.FromSeconds(1.5 / _request.Info.FrameRate);
            Open(position < TimeSpan.Zero || last < TimeSpan.Zero ? TimeSpan.Zero : position > last ? last : position);
        }
    }

    public void SetVolume(int volume, bool isMuted)
    {
        lock (_lock)
        {
            var value = Math.Clamp(volume, 0, 100) / 100f;
            _volume = isMuted ? 0 : value * value;
        }
    }

    public bool Update()
    {
        bool stopsOutput;
        bool checksOutput;
        lock (_lock)
        {
            Advance();
            stopsOutput = _isOutputRunning && !_wantsPlay && Stopwatch.GetElapsedTime(_pausedSince) > IdleLimit;
            checksOutput = _isOutputRunning && _wantsPlay && Stopwatch.GetElapsedTime(_lastHealthCheck) > HealthInterval;
            if (checksOutput)
            {
                _lastHealthCheck = Stopwatch.GetTimestamp();
            }

            if (stopsOutput)
            {
                _isOutputRunning = false;
            }
        }

        if (stopsOutput)
        {
            _output!.Stop();
        }
        else if (checksOutput && !_output!.IsHealthy())
        {
            Pause();
            lock (_lock)
            {
                _isOutputRunning = false;
            }

            _output.Stop();
            return false;
        }

        return true;
    }

    public bool TryCopyFrame(Span<byte> target, int stride, ref long shown)
    {
        FrameReader? frames;
        TimeSpan position;
        int generation;
        lock (_lock)
        {
            Advance();
            (frames, position, generation) = (_frames, Now(), _generation);
        }

        // Kare kopyalanırken ses iş parçacığı bekletilmez. Atlamadan sonra sayaç yeniden başladığı için
        // ekrandaki sıraya okuyucunun numarası da eklenir.
        var local = shown >> 40 == generation ? shown & ((1L << 40) - 1) : 0;
        if (frames?.TryCopy(position, target, stride, FrameWidth, FrameHeight, ref local) != true)
        {
            return false;
        }

        shown = ((long)generation << 40) | local;
        return true;
    }

    public void Render(Span<float> stereo)
    {
        lock (_lock)
        {
            if (_sound is null || (!_wantsPlay && _level == 0))
            {
                stereo.Clear();
                _level = 0;
                return;
            }

            Advance();
            if (!_isRunning && _level == 0)
            {
                stereo.Clear();
                return;
            }

            var frames = _sound.Take(stereo);
            var goal = _isRunning ? _volume : 0;
            var step = 1f / (AudioFormatInfo.SampleRate * 0.015f);
            for (var i = 0; i < stereo.Length; i += 2)
            {
                _level = _level < goal ? Math.Min(goal, _level + step) : Math.Max(goal, _level - step);
                stereo[i] *= _level;
                stereo[i + 1] *= _level;
            }

            _taken += frames;
            if (_isRunning)
            {
                _elapsed = AudioFormatInfo.ToTime(_taken - frames);
                _block = AudioFormatInfo.ToTime(frames);
                _lastMark = Stopwatch.GetTimestamp();
            }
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
            _wantsPlay = _isRunning = false;
            CloseReaders();
        }

        _outputLock.Wait();
        try
        {
            _output?.Dispose();
        }
        finally
        {
            _outputLock.Release();
        }
    }

    /// <summary>Kilit altında çağrılır: süreçleri yeni konumdan başlatır.</summary>
    private void Open(TimeSpan start)
    {
        CloseReaders();
        _start = start;
        _elapsed = _block = TimeSpan.Zero;
        _taken = 0;
        _isRunning = _hasEnded = false;
        _level = 0;
        _generation++;
        try
        {
            _frames = new FrameReader(_ffmpeg, _request, start, FrameWidth, FrameHeight);
            _sound = _output is null ? null : new SoundReader(_ffmpeg, _request, start);
        }
        catch (Exception exception) when (exception is MediaException or IOException or OperationCanceledException)
        {
            CloseReaders();
            _hasFailed = true;
        }
    }

    private void CloseReaders()
    {
        _frames?.Dispose();
        _sound?.Dispose();
        (_frames, _sound) = (null, null);
    }

    /// <summary>Hazır olunca başlatır, sona gelince bitirir. Ses yokken saati de ilerletir.</summary>
    private void Advance()
    {
        if (_frames is null || _hasEnded)
        {
            return;
        }

        if (_frames.HasFailed)
        {
            _hasFailed = true;
            _isRunning = false;
            return;
        }

        if (!_isRunning)
        {
            // Ses aygıtı açılana kadar beklenir; yoksa görüntü sesten önce başlardı.
            if (!_wantsPlay || !_frames.IsReady || _sound is { IsReady: false }
                || (_sound is not null && !_isOutputRunning && !_outputFailed))
            {
                return;
            }

            _isRunning = true;
            _block = TimeSpan.Zero;
            if (UsesAudioClock)
            {
                _elapsed = AudioFormatInfo.ToTime(_taken);
            }

            _lastMark = Stopwatch.GetTimestamp();
            return;
        }

        if (!UsesAudioClock)
        {
            _elapsed += Stopwatch.GetElapsedTime(_lastMark);
            _lastMark = Stopwatch.GetTimestamp();
        }

        if (!_request.IsLoop && Now() >= _request.Info.Duration)
        {
            (_hasEnded, _isRunning, _wantsPlay) = (true, false, false);
            _pausedSince = Stopwatch.GetTimestamp();
        }
    }

    private TimeSpan Now()
    {
        var position = _start + _elapsed;
        if (!_isRunning || !UsesAudioClock)
        {
            return position;
        }

        var sinceBlock = Stopwatch.GetElapsedTime(_lastMark);
        return position + (sinceBlock < _block ? sinceBlock : _block);
    }

    private void StartOutput()
    {
        if (_output is null)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            await _outputLock.WaitAsync().ConfigureAwait(false);
            try
            {
                lock (_lock)
                {
                    if (_isDisposed || _isOutputRunning)
                    {
                        return;
                    }
                }

                _output.Start(this);
                lock (_lock)
                {
                    _isOutputRunning = true;
                    if (_outputFailed)
                    {
                        // Bu arada video sessiz ilerledi; ses aynı yerden yeniden açılır.
                        _outputFailed = false;
                        Open(Now());
                    }

                    _lastHealthCheck = Stopwatch.GetTimestamp();
                }
            }
            catch (IOException)
            {
                lock (_lock)
                {
                    // Ses aygıtı yoksa video sessiz oynar.
                    _outputFailed = true;
                }
            }
            finally
            {
                _outputLock.Release();
            }
        });
    }
}

public sealed class VideoPlayerFactory(FfmpegRunner ffmpeg) : IVideoPlayerFactory
{
    public IVideoPlayer Open(VideoRequest request, int maxWidth, int maxHeight)
    {
        var (width, height) = request.Info.FitInto(maxWidth, maxHeight);
        return new VideoPlayer(ffmpeg, request, width, height, request.IsLoop ? null : new SoundFlowAudio());
    }
}
