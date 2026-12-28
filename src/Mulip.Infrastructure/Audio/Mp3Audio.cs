using System.Buffers.Binary;
using Mulip.Application.Import;
using Mulip.Infrastructure.Media;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// MP3 dosyasının etiketsiz ses bölümü. Uzunluk başlığı (Xing) ses karelerinin ilkidir ve kalır; bu yüzden boruya yazan FFmpeg'in
/// yapamadığı kopya, dosyadan olduğu gibi alınabilir.
/// </summary>
internal static class Mp3Audio
{
    private const int Id3v2HeaderSize = 10;
    private const int Id3v1Size = 128;
    private const int ApeFooterSize = 32;
    private const int MaxFrameSize = 1441;

    /// <summary>MP3 çözücüsünün kendi gecikmesi.</summary>
    private const int DecoderDelay = 529;

    /// <summary>Başta bozuk bayt varsa ilk kare en çok bu kadar aranır.</summary>
    private const int MaxGap = 64 * 1024;

    /// <param name="source">İleri sarılabilir akış; dönen akışla birlikte kapanır.</param>
    /// <returns>Dosya çıplak MP3 değilse (ör. video içindeki ses) <c>null</c>.</returns>
    public static Stream? TryOpen(Stream source)
    {
        var start = SkipId3v2(source);
        var end = SkipTrailingTags(source, start);
        if (end - start < Mp3Header.Length || FindFrame(source, start, end) is not { } first)
        {
            return null;
        }

        return new SplicedStream(source, [(first, end - first)], ownsSource: true);
    }

    /// <summary>
    /// FFmpeg borudan okuduğu MP3'ün başındaki dolguyu atar ama sonundakini bırakır; dosyadan okurken ikisini de atar. Aradaki fark bu
    /// süzgeçle giderilir.
    /// </summary>
    /// <returns>Ses süzgeçlerinin başına eklenecek, virgülle biten süzgeç; gerekmiyorsa boş.</returns>
    /// <exception cref="IOException">İçerik okunamadı.</exception>
    public static string TailFilter(MediaInput input)
    {
        if (input.Path is not null)
        {
            return "";
        }

        using var stream = input.Open();
        return ReadLength(stream) is { } samples ? $"atrim=end_sample={samples}," : "";
    }

    /// <returns>Dolgular çıkınca kalan örnek sayısı; dosyada yazmıyorsa <c>null</c>.</returns>
    private static long? ReadLength(Stream stream)
    {
        var frame = new byte[MaxFrameSize];
        var count = stream.ReadAtLeast(frame, frame.Length, throwOnEndOfStream: false);
        if (Mp3Header.Read(frame.AsSpan(0, count)) is not { } header)
        {
            return null;
        }

        // Etiket: işaretler, kare sayısı, dosya boyu, konum tablosu, kalite; ardından kodlayıcının adı (9) ve dolgular.
        var tag = frame.AsSpan(0, count)[Math.Min(count, Mp3Header.Length + header.SideSize)..];
        if (tag.Length < 156 || !(tag.StartsWith("Xing"u8) || tag.StartsWith("Info"u8)) || (tag[7] & 1) == 0)
        {
            return null;
        }

        var encoder = tag[(12 + ((tag[7] & 2) != 0 ? 4 : 0) + ((tag[7] & 4) != 0 ? 100 : 0) + ((tag[7] & 8) != 0 ? 4 : 0))..];
        if (!(encoder.StartsWith("LAME"u8) || encoder.StartsWith("Lavf"u8) || encoder.StartsWith("Lavc"u8)))
        {
            return null;
        }

        var (start, end) = ((encoder[21] << 4) | (encoder[22] >> 4), ((encoder[22] & 0x0F) << 8) | encoder[23]);
        var samples = ((long)BinaryPrimitives.ReadUInt32BigEndian(tag[8..]) * header.Frames) - start - Math.Max(end, DecoderDelay);
        return samples > 0 ? samples : null;
    }

    private static long SkipId3v2(Stream source)
    {
        var position = 0L;
        Span<byte> header = stackalloc byte[Id3v2HeaderSize];
        while (TryRead(source, position, header) && header.StartsWith("ID3"u8))
        {
            // Boy 7 bitlik dört bayttır; 0x10 işareti sonda 10 baytlık bir kapanış daha olduğunu söyler.
            var size = (header[6] << 21) | (header[7] << 14) | (header[8] << 7) | header[9];
            position += Id3v2HeaderSize + size + ((header[5] & 0x10) != 0 ? Id3v2HeaderSize : 0);
        }

        return position;
    }

    private static long SkipTrailingTags(Stream source, long start)
    {
        var end = source.Length;
        Span<byte> footer = stackalloc byte[ApeFooterSize];
        while (true)
        {
            if (end - start >= Id3v1Size && TryRead(source, end - Id3v1Size, footer) && footer.StartsWith("TAG"u8))
            {
                end -= Id3v1Size;
            }
            else if (end - start >= ApeFooterSize && TryRead(source, end - ApeFooterSize, footer) && footer.StartsWith("APETAGEX"u8))
            {
                // Boy, kapanışı içerir, baştaki 32 baytlık başlığı içermez.
                var size = BinaryPrimitives.ReadUInt32LittleEndian(footer[12..]) + ((footer[23] & 0x80) != 0 ? ApeFooterSize : 0L);
                if (size < ApeFooterSize || size > end - start)
                {
                    return end;
                }

                end -= size;
            }
            else
            {
                return end;
            }
        }
    }

    /// <summary>Arka arkaya iki geçerli kare aranır; tek başına bir eşitleme işareti rastlantı olabilir.</summary>
    private static long? FindFrame(Stream source, long start, long end)
    {
        var buffer = new byte[MaxGap + Mp3Header.Length];
        source.Position = start;
        var count = source.ReadAtLeast(buffer, (int)Math.Min(buffer.Length, end - start), throwOnEndOfStream: false);
        Span<byte> next = stackalloc byte[Mp3Header.Length];
        for (var i = 0; i + Mp3Header.Length <= count; i++)
        {
            if (Mp3Header.Read(buffer.AsSpan(i)) is { } header
                && (start + i + header.Size + Mp3Header.Length > end
                    || (TryRead(source, start + i + header.Size, next) && Mp3Header.Read(next) is { } other && other.Frames == header.Frames)))
            {
                return start + i;
            }
        }

        return null;
    }

    private static bool TryRead(Stream source, long position, Span<byte> target)
    {
        source.Position = position;
        return source.ReadAtLeast(target, target.Length, throwOnEndOfStream: false) == target.Length;
    }
}
