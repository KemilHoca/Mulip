using System.Collections.Concurrent;
using Mulip.Application.Playback;
using Mulip.Core.Playback;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// Parçaları karıştırıp tek ses çıkışına verir. Crossfade, boşluksuz geçiş, ses dengeleme, EQ ve ses düzeyi
/// burada hesaplanır; böylece iki parçanın sesi birbirinden bağımsız ayarlanabilir.
/// </summary>
internal sealed class PlaybackEngine(IAudioOutput output, IAudioDecoderFactory decoders, TimeProvider clock)
    : IPlaybackEngine, IAudioSource
{
    private const int DeclickFrames = AudioFormatInfo.SampleRate * 15 / 1000;
    private const int PauseFrames = AudioFormatInfo.SampleRate * 30 / 1000;
    private static readonly TimeSpan IdleLimit = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(2);

    private readonly Lock _lock = new();
    private readonly ConcurrentQueue<EngineEvent> _events = new();
    private readonly List<ActiveVoice> _leaving = [];
    private readonly Limiter _limiter = new();
    private float[] _voiceBuffer = [];
    private float[] _blendBuffer = [];
    private ActiveVoice? _current;
    private Voice? _next;
    private Equalizer? _equalizer;
    private Equalizer? _previousEqualizer;
    private bool _changesEqualizer;
    private EqualizerGains _gains = EqualizerGains.Flat;
    private int _crossfadeFrames;
    private bool _isMono;

    /// <summary>0 stereo, 1 mono; ayar değişince tıkırtı olmasın diye aradaki değerlerden geçer.</summary>
    private float _monoLevel;
    private float _volume = 1;
    private float _renderedVolume = 1;
    private double _fade = 1;
    private double _playLevel;
    private bool _isPaused = true;
    private bool _isOutputRunning;
    private long _listened;
    private DateTimeOffset? _silentSince;
    private DateTimeOffset _lastHealthCheck;

    public EngineSnapshot Snapshot
    {
        get
        {
            lock (_lock)
            {
                if (_current is not { Voice: var voice })
                {
                    return new(null, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, IsLoading: false);
                }

                var position = voice.IsOpened ? Math.Min(voice.PositionFrames, voice.LengthFrames) : voice.PositionFrames;
                return new(
                    voice.Track.Token,
                    AudioFormatInfo.ToTime(position),
                    AudioFormatInfo.ToTime(voice.LengthFrames),
                    AudioFormatInfo.ToTime(_listened),
                    !voice.IsOpened && !voice.HasFailed);
            }
        }
    }

    public void Play(EngineTrack track, TimeSpan start, bool startPaused)
    {
        lock (_lock)
        {
            var isAudible = _current is not null && !_isPaused;
            CancelNext();
            Replace(new Voice(track, start, decoders), isAudible ? Math.Max(_crossfadeFrames, DeclickFrames) : DeclickFrames);
            _listened = 0;
            _isPaused = startPaused;
        }

        if (!startPaused)
        {
            StartOutput();
        }
    }

    public void Prepare(EngineTrack? next)
    {
        lock (_lock)
        {
            if (_next?.Track.Token == next?.Token)
            {
                return;
            }

            CancelNext();
            _next = next is null ? null : new Voice(next, TimeSpan.Zero, decoders);
            MeasureEnd();
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            _isPaused = true;
        }
    }

    public void Resume()
    {
        lock (_lock)
        {
            if (_current is null)
            {
                return;
            }

            _isPaused = false;
        }

        StartOutput();
    }

    public void Stop()
    {
        lock (_lock)
        {
            CancelNext();
            Leave(DeclickFrames);
            _current = null;

            _listened = 0;
        }
    }

    public void Seek(TimeSpan position)
    {
        lock (_lock)
        {
            if (_current is { Voice.Track: var track })
            {
                Replace(new Voice(track, position < TimeSpan.Zero ? TimeSpan.Zero : position, decoders), DeclickFrames);
                MeasureEnd();
            }
        }
    }

    public void SetVolume(int volume, bool isMuted)
    {
        // Kulak logaritmik duyar; küp eğrisi kaydırıcının her yerinde benzer fark hissettirir.
        var level = Math.Clamp(volume, 0, 100) / 100f;
        lock (_lock)
        {
            _volume = isMuted ? 0 : level * level * level;
        }
    }

    public void SetFade(double level)
    {
        lock (_lock)
        {
            _fade = Math.Clamp(level, 0, 1);
        }
    }

    public void Apply(AudioSettings settings)
    {
        lock (_lock)
        {
            _crossfadeFrames = settings.CrossfadeSeconds * AudioFormatInfo.SampleRate;
            _isMono = settings.IsMono;
            if (settings.ActiveGains() is var gains && gains != _gains)
            {
                _gains = gains;
                _previousEqualizer = _equalizer;
                _equalizer = gains.IsFlat() ? null : new Equalizer(gains);
                _changesEqualizer = true;
            }
        }
    }

    public bool TryTakeEvent(out EngineEvent engineEvent)
    {
        CheckOutput();
        return _events.TryDequeue(out engineEvent!);
    }

    public void Dispose()
    {
        output.Dispose();
        lock (_lock)
        {
            CancelNext();
            foreach (var voice in _leaving)
            {
                voice.Voice.Dispose();
            }

            _current?.Voice.Dispose();
            _leaving.Clear();
            _current = null;
        }
    }

    /// <summary>Testler sesi gerçek zamandan hızlı üretirken çözücünün yetişmesini bununla bekler.</summary>
    internal bool IsBuffered(int frames)
    {
        lock (_lock)
        {
            return _current?.Voice is not { IsMeasuring: true } && _current?.Voice.HasFrames(frames) != false
                && _next?.HasFrames(frames) != false
                && _leaving.TrueForAll(voice => voice.Voice.HasFrames(frames));
        }
    }

    /// <summary>
    /// Ses kartı her yeni ses parçası istediğinde çağrılır: çalan, sıradaki ve kısılarak çıkan parçaları karıştırıp tampona yazar.
    /// Bu yöntem ses iş parçacığında çalışır; burada dosya açılmaz ve bekleme yapılmaz, yoksa ses kesilir.
    /// </summary>
    public void Render(Span<float> stereo)
    {
        stereo.Clear();
        lock (_lock)
        {
            if (_voiceBuffer.Length < stereo.Length)
            {
                _voiceBuffer = new float[stereo.Length];
                _blendBuffer = new float[stereo.Length];
            }

            if (_isPaused && _playLevel <= 0)
            {
                // Duraklatılınca parçalar ilerlemez; giden sesler bekletilmez.
                RemoveSilent(all: true);
                return;
            }

            MixCurrent(stereo);
            MixLeaving(stereo);
            ApplyMono(stereo);
            ApplyEqualizer(stereo);
            ApplyLevel(stereo);
            _limiter.Process(stereo);
        }
    }

    /// <summary>Çalan parçayı yazar; bitiş veya geçiş anı bloğun ortasına gelirse tam o karede sıradakine geçer.</summary>
    private void MixCurrent(Span<float> stereo)
    {
        while (stereo.Length > 0 && _current is { } current)
        {
            var voice = current.Voice;
            if (voice.HasFailed)
            {
                _events.Enqueue(new(EngineEventKind.Failed, voice.Track.Token));
                voice.Dispose();
                _current = null;
                return;
            }

            if (!voice.IsReady && current.IsWaiting)
            {
                return;
            }

            current.IsWaiting = false;
            var frames = stereo.Length / 2;
            var fade = CrossfadeLength(voice);
            if (fade > 0)
            {
                var untilFade = voice.AudibleFrames - voice.PositionFrames - fade;
                if (untilFade <= 0)
                {
                    StartNext(fade, stereo);
                    continue;
                }

                frames = (int)Math.Min(frames, untilFade);
            }

            var block = stereo[..(frames * 2)];
            var read = current.MixInto(block, _voiceBuffer);
            _listened += read;
            stereo = stereo[(read * 2)..];
            if (read == frames)
            {
                continue;
            }

            if (!voice.IsFinished)
            {
                // Veri yetişmedi (yavaş disk): sessizlik verilir, konum ilerlemez.
                return;
            }

            if (_next is { IsReady: true, HasFailed: false })
            {
                StartNext(fade: 0, stereo);
                continue;
            }

            _events.Enqueue(new(EngineEventKind.Ended, voice.Track.Token));
            voice.Dispose();
            _current = null;
        }
    }

    /// <summary>Geçiş süresi; sıradaki hazır değilse 0. Kısa parçalarda parçanın yarısını aşmaz.</summary>
    private long CrossfadeLength(Voice voice) => _next is { IsReady: true, HasFailed: false } next
        ? Math.Min(_crossfadeFrames, Math.Min(voice.AudibleFrames, next.LengthFrames) / 2)
        : 0;

    /// <summary>Yumuşak geçiş yapılacaksa çalan parçanın sonundaki sessizlik önceden ölçülür.</summary>
    private void MeasureEnd()
    {
        if (_next is not null && _crossfadeFrames > 0)
        {
            _current?.Voice.MeasureEnd();
        }
    }

    /// <param name="rest">Bloğun henüz yazılmamış kısmı; giden parça da tam bu noktadan sürer.</param>
    private void StartNext(long fade, Span<float> rest)
    {
        var leaving = _current!;
        var left = AudioFormatInfo.ToTime(leaving.Voice.PositionFrames);
        if (fade > 0)
        {
            leaving.FadeTo(0, fade);
            leaving.MixInto(rest, _voiceBuffer);
            leaving.IsMixed = true;
            _leaving.Add(leaving);
        }
        else
        {
            leaving.Voice.Dispose();
        }

        // Boşluksuz geçişte yeni parça tam düzeyde başlar; albümler kesintisiz duyulur.
        _current = new ActiveVoice(_next!, fade > 0 ? 0 : 1) { IsWaiting = false };
        _current.FadeTo(1, fade);
        _next = null;
        _listened = 0;
        _events.Enqueue(new(EngineEventKind.TrackStarted, _current.Voice.Track.Token) { PreviousEnd = left });
    }

    private void Replace(Voice voice, long fade)
    {
        Leave(fade);
        _current = new ActiveVoice(voice, 0);
        _current.FadeTo(1, fade);
    }

    /// <summary>Çalan parçayı kısarak bırakır; duyulmuyorsa hemen kapatır.</summary>
    private void Leave(long fade)
    {
        if (_current is not { } leaving)
        {
            return;
        }

        if (_playLevel <= 0)
        {
            leaving.Voice.Dispose();
            return;
        }

        leaving.FadeTo(0, fade);
        _leaving.Add(leaving);
    }

    private void MixLeaving(Span<float> stereo)
    {
        foreach (var voice in _leaving)
        {
            if (voice.IsMixed)
            {
                voice.IsMixed = false;
                continue;
            }

            voice.MixInto(stereo, _voiceBuffer);
        }

        RemoveSilent(all: false);
    }

    private void RemoveSilent(bool all)
    {
        for (var index = _leaving.Count - 1; index >= 0; index--)
        {
            if (all || _leaving[index].IsSilent || _leaving[index].Voice.IsFinished)
            {
                _leaving[index].Voice.Dispose();
                _leaving.RemoveAt(index);
            }
        }
    }

    private void CancelNext()
    {
        _next?.Dispose();
        _next = null;
    }

    /// <summary>EQ değişince eski ve yeni ayar bir blok boyunca karıştırılır; tıkırtı duyulmaz.</summary>
    private void ApplyEqualizer(Span<float> stereo)
    {
        if (!_changesEqualizer)
        {
            _equalizer?.Process(stereo);
            return;
        }

        var old = _blendBuffer.AsSpan(0, stereo.Length);
        stereo.CopyTo(old);
        _previousEqualizer?.Process(old);
        _equalizer?.Process(stereo);
        for (var index = 0; index < stereo.Length; index++)
        {
            var blend = (float)(index / 2) / (stereo.Length / 2);
            stereo[index] = old[index] + ((stereo[index] - old[index]) * blend);
        }

        _previousEqualizer = null;
        _changesEqualizer = false;
    }

    /// <summary>Mono seçiliyse iki kanala da ortalamalarını yazar.</summary>
    private void ApplyMono(Span<float> stereo)
    {
        var target = _isMono ? 1f : 0f;
        if (_monoLevel == target && !_isMono)
        {
            return;
        }

        const float Step = 1f / DeclickFrames;
        for (var index = 0; index + 1 < stereo.Length; index += 2)
        {
            _monoLevel = target > _monoLevel ? Math.Min(target, _monoLevel + Step) : Math.Max(target, _monoLevel - Step);
            var middle = (stereo[index] + stereo[index + 1]) / 2;
            stereo[index] += (middle - stereo[index]) * _monoLevel;
            stereo[index + 1] += (middle - stereo[index + 1]) * _monoLevel;
        }
    }

    /// <summary>Ses düzeyini ve duraklatma kısmasını kare kare yumuşatır.</summary>
    private void ApplyLevel(Span<float> stereo)
    {
        var frames = stereo.Length / 2;
        var target = (float)(_volume * _fade);
        var volumeStep = (target - _renderedVolume) / frames;
        var playTarget = _isPaused ? 0 : 1;
        for (var frame = 0; frame < frames; frame++)
        {
            _renderedVolume += volumeStep;
            _playLevel = playTarget > _playLevel
                ? Math.Min(playTarget, _playLevel + (1.0 / PauseFrames))
                : Math.Max(playTarget, _playLevel - (1.0 / PauseFrames));
            var level = _renderedVolume * (float)_playLevel;
            stereo[frame * 2] *= level;
            stereo[(frame * 2) + 1] *= level;
        }

        _renderedVolume = target;
    }

    private void StartOutput()
    {
        _silentSince = null;
        if (_isOutputRunning)
        {
            return;
        }

        try
        {
            output.Start(this);
            _isOutputRunning = true;
            _lastHealthCheck = clock.GetUtcNow();
        }
        catch (IOException)
        {
            ReportDeviceLost();
        }
    }

    /// <summary>Sessizlikte aygıtı serbest bırakır; çalarken aygıtın hâlâ var olduğunu denetler.</summary>
    private void CheckOutput()
    {
        if (!_isOutputRunning)
        {
            return;
        }

        var now = clock.GetUtcNow();
        bool isSilent;
        lock (_lock)
        {
            isSilent = (_isPaused || _current is null) && _leaving.Count == 0;
        }

        if (isSilent)
        {
            _silentSince ??= now;
            if (now - _silentSince >= IdleLimit)
            {
                output.Stop();
                _isOutputRunning = false;
            }

            return;
        }

        _silentSince = null;
        if (now - _lastHealthCheck >= HealthInterval)
        {
            _lastHealthCheck = now;
            if (!output.IsHealthy())
            {
                output.Stop();
                _isOutputRunning = false;
                ReportDeviceLost();
            }
        }
    }

    private void ReportDeviceLost()
    {
        lock (_lock)
        {
            _isPaused = true;
            _playLevel = 0;
            RemoveSilent(all: true);
            _events.Enqueue(new(EngineEventKind.DeviceLost, _current?.Voice.Track.Token ?? Guid.Empty));
        }
    }

    /// <summary>Karışımdaki bir parça ve kısılma durumu.</summary>
    private sealed class ActiveVoice(Voice voice, double level)
    {
        private double _level = level;
        private double _target = level;
        private double _step;

        public Voice Voice { get; } = voice;

        /// <summary>İlk ses hazır olana kadar açılma eğrisi başlamaz.</summary>
        public bool IsWaiting { get; set; } = true;

        /// <summary>Geçiş bu bloğun ortasında başladı ve parçanın payı yazıldı; aynı bloğa ikinci kez eklenmez.</summary>
        public bool IsMixed { get; set; }

        public bool IsSilent => _level <= 0 && _target <= 0;

        public void FadeTo(double target, long frames)
        {
            _target = target;
            if (frames <= 0)
            {
                _level = target;
            }

            _step = frames > 0 ? (target - _level) / frames : 0;
        }

        public int MixInto(Span<float> stereo, float[] buffer)
        {
            var source = buffer.AsSpan(0, stereo.Length);
            var frames = Voice.Read(source);
            var gain = Voice.Track.Gain;
            for (var frame = 0; frame < frames; frame++)
            {
                // Eşit güç eğrisi: geçişin ortasında ses çukurlaşmaz.
                var amount = (float)(gain * (_level >= 1 ? 1 : Math.Sin(_level * Math.PI / 2)));
                stereo[frame * 2] += source[frame * 2] * amount;
                stereo[(frame * 2) + 1] += source[(frame * 2) + 1] * amount;
                if (_level != _target)
                {
                    _level = _step > 0 ? Math.Min(_target, _level + _step) : Math.Max(_target, _level + _step);
                }
            }

            return frames;
        }
    }

    /// <summary>Üst üste binen sesler hoparlörün sınırını aşarsa kısa süre kısar; normal seste hiçbir şeyi değiştirmez.</summary>
    private sealed class Limiter
    {
        private const float Ceiling = 0.99f;
        private static readonly float Release = 1f / (AudioFormatInfo.SampleRate * 0.1f);

        private float _gain = 1;

        public void Process(Span<float> stereo)
        {
            for (var index = 0; index + 1 < stereo.Length; index += 2)
            {
                var peak = Math.Max(Math.Abs(stereo[index]), Math.Abs(stereo[index + 1]));
                _gain = Math.Min(1, _gain + Release);
                if (peak * _gain > Ceiling)
                {
                    _gain = Ceiling / peak;
                }

                stereo[index] *= _gain;
                stereo[index + 1] *= _gain;
            }
        }
    }
}
