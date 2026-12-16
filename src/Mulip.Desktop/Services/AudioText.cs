using Mulip.Core.Library;

namespace Mulip.Desktop.Services;

/// <summary>Teknik ses bilgisini okunur metne çevirir.</summary>
public static class AudioText
{
    public static string Codec(string codec) => codec switch
    {
        "vorbis" => "OGG Vorbis",
        "opus" => "Opus",
        "wmav1" or "wmav2" or "wmapro" or "wmalossless" => "WMA",
        "aac" => "AAC",
        "alac" => "ALAC",
        _ when codec.StartsWith("pcm_", StringComparison.Ordinal) => "WAV",
        _ => codec.ToUpperInvariant(),
    };

    public static string Describe(AudioInfo audio)
    {
        var parts = new List<string> { Codec(audio.Codec), $"{audio.SampleRate / 1000.0:0.#} kHz" };
        if (audio.BitDepth is { } depth)
        {
            parts.Add($"{depth} bit");
        }
        else if (audio.BitRateKbps is { } rate)
        {
            parts.Add($"{rate} kbit/s");
        }

        parts.Add(Size(audio.SizeBytes));
        return string.Join(", ", parts);
    }

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.0} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.0} MB",
        _ => $"{bytes / 1024.0:0} KB",
    };
}
