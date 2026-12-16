using System.Text.Json;
using Mulip.Application.Demo;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Demo;

/// <summary>Derlemeye gömülü örnek melodiler. Kaynakları: <c>tools/demo-music/Generate.cs</c>.</summary>
public sealed class EmbeddedDemoMedia : IDemoMedia
{
    public IReadOnlyList<DemoTrack> Tracks { get; } = Load();

    public Stream OpenAudio(DemoTrack track) => Open($"{track.Name}.flac");

    public Stream OpenArtwork(DemoTrack track) => Open($"{track.Name}.jpg");

    private static IReadOnlyList<DemoTrack> Load()
    {
        using var stream = Open("manifest.json");
        return JsonSerializer.Deserialize<IReadOnlyList<DemoTrack>>(stream, MulipJson.Options)!;
    }

    private static Stream Open(string file) =>
        typeof(EmbeddedDemoMedia).Assembly.GetManifestResourceStream($"DemoMedia.{file}")
        ?? throw new FileNotFoundException("Örnek melodi bulunamadı.", file);
}
