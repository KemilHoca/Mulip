using Mulip.Application.Playback;

namespace Mulip.Infrastructure.Audio;

public static class PlaybackEngineFactory
{
    public static IPlaybackEngine Create(TimeProvider clock)
    {
        var audio = new SoundFlowAudio();
        return new PlaybackEngine(audio, audio, clock);
    }
}
