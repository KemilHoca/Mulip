using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Audio;

/// <summary>Mulip'in müzik kopyasını biçimine göre açar: FLAC ve MP3 ses kitaplığıyla, AAC FFmpeg ile.</summary>
internal sealed class AudioDecoders(IAudioDecoderFactory native, FfmpegRunner ffmpeg) : IAudioDecoderFactory
{
    public IAudioDecoder Open(Stream stream)
    {
        Span<byte> head = stackalloc byte[8];
        stream.Position = 0;
        var isMp4 = stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) == head.Length && head[4..].SequenceEqual("ftyp"u8);
        stream.Position = 0;
        return isMp4 ? new AacDecoder(ffmpeg, stream) : native.Open(stream);
    }
}
