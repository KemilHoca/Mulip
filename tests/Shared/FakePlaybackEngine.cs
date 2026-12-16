using Mulip.Application.Playback;
using Mulip.Core.Playback;

namespace Mulip.Tests.Shared;

/// <summary>Ses çıkarmayan motor. Zaman yalnız <see cref="Advance"/> ile ilerler.</summary>
internal sealed class FakePlaybackEngine : IPlaybackEngine
{
    private readonly Queue<EngineEvent> _events = new();
    private TimeSpan _position;
    private TimeSpan _listened;

    public EngineTrack? Current { get; private set; }

    public EngineTrack? Prepared { get; private set; }

    public bool IsPaused { get; private set; }

    public bool IsLoading { get; set; }

    public TimeSpan TrackLength { get; set; } = TimeSpan.FromMinutes(3);

    public int Volume { get; private set; }

    public bool IsMuted { get; private set; }

    public double Fade { get; private set; } = 1;

    public AudioSettings Settings { get; private set; } = AudioSettings.Default;

    public int PlayCount { get; private set; }

    public EngineSnapshot Snapshot => Current is null
        ? new(null, TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, false)
        : new(Current.Token, _position, IsLoading ? TimeSpan.Zero : TrackLength, _listened, IsLoading);

    public void Play(EngineTrack track, TimeSpan start, bool startPaused)
    {
        (Current, Prepared, _position, _listened, IsPaused) = (track, null, start, TimeSpan.Zero, startPaused);
        PlayCount++;
    }

    public void Prepare(EngineTrack? next) => Prepared = next;

    public void Pause() => IsPaused = true;

    public void Resume() => IsPaused = false;

    public void Stop() => (Current, Prepared, _position, _listened) = (null, null, TimeSpan.Zero, TimeSpan.Zero);

    public void Seek(TimeSpan position) => _position = position;

    public void SetVolume(int volume, bool isMuted) => (Volume, IsMuted) = (volume, isMuted);

    public void SetFade(double level) => Fade = level;

    public void Apply(AudioSettings settings) => Settings = settings;

    public bool TryTakeEvent(out EngineEvent engineEvent) => _events.TryDequeue(out engineEvent!);

    public void Dispose()
    {
    }

    public void Advance(TimeSpan time)
    {
        if (Current is null || IsPaused)
        {
            return;
        }

        _position += time;
        _listened += time;
        if (_position < TrackLength)
        {
            return;
        }

        if (Prepared is { } next)
        {
            (Current, Prepared, _position, _listened) = (next, null, _position - TrackLength, TimeSpan.Zero);
            _events.Enqueue(new(EngineEventKind.TrackStarted, next.Token));
        }
        else
        {
            _events.Enqueue(new(EngineEventKind.Ended, Current.Token));
            Current = null;
        }
    }

    public void Fail()
    {
        _events.Enqueue(new(EngineEventKind.Failed, Current!.Token));
        Current = null;
    }

    public void LoseDevice()
    {
        IsPaused = true;
        _events.Enqueue(new(EngineEventKind.DeviceLost, Current?.Token ?? Guid.Empty));
    }
}
