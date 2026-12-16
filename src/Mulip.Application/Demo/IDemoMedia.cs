namespace Mulip.Application.Demo;

/// <summary>Uygulamayla gelen örnek melodi. Mulip'in kendi kodu üretir; telifli içerik yoktur.</summary>
public sealed record DemoTrack(string Name, long Frames, string Sha256, double TrackGain, double TrackPeak);

public interface IDemoMedia
{
    IReadOnlyList<DemoTrack> Tracks { get; }

    Stream OpenAudio(DemoTrack track);

    Stream OpenArtwork(DemoTrack track);

    IReadOnlyList<DemoVideo> Videos { get; }

    Stream OpenVideo(DemoVideo video);

    Stream OpenPoster(DemoVideo video);
}
