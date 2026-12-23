using Mulip.Application.Playback;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Audio;

public static class PlaybackEngineFactory
{
    public static IPlaybackEngine Create(TimeProvider clock, FfmpegRunner ffmpeg)
    {
        var audio = new SoundFlowAudio();
        return new PlaybackEngine(audio, new AudioDecoders(audio, ffmpeg), clock);
    }
}
