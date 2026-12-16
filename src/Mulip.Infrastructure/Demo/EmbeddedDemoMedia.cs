using System.Text.Json;
using Mulip.Application.Demo;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Demo;

/// <summary>Derlemeye gömülü örnek melodiler ve videolar. Kaynakları: <c>tools/demo-music</c> ve <c>tools/demo-video</c>.</summary>
public sealed class EmbeddedDemoMedia : IDemoMedia
{
    public IReadOnlyList<DemoTrack> Tracks { get; } = Load<DemoTrack>("manifest.json");

    public IReadOnlyList<DemoVideo> Videos { get; } = Load<DemoVideo>("videos.json");

    public Stream OpenAudio(DemoTrack track) => Open($"{track.Name}.flac");

    public Stream OpenArtwork(DemoTrack track) => Open($"{track.Name}.jpg");

    public Stream OpenVideo(DemoVideo video) => Open($"{video.Name}.mp4");

    public Stream OpenPoster(DemoVideo video) => Open($"{video.Name}.jpg");

    private static IReadOnlyList<T> Load<T>(string file)
    {
        using var stream = Open(file);
        return JsonSerializer.Deserialize<IReadOnlyList<T>>(stream, MulipJson.Options)!;
    }

    private static Stream Open(string file) =>
        typeof(EmbeddedDemoMedia).Assembly.GetManifestResourceStream($"DemoMedia.{file}")
        ?? throw new FileNotFoundException("Örnek melodi bulunamadı.", file);
}
