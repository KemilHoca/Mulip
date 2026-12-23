namespace Mulip.Infrastructure.Audio;

/// <summary>MP3'teki ses karelerinin yerleri. Uzunluk etiketi taşıyan ilk kare ses değildir ve listeye girmez.</summary>
/// <param name="FrameSize">Karedeki örnek sayısı (kanal başına).</param>
/// <param name="Priming">Kodlayıcının başa eklediği, çalınmayan örnek sayısı.</param>
internal sealed record Mp3Index(IReadOnlyList<long> Offsets, int FrameSize, int Priming)
{
    /// <summary>MP3 çözücüsünün kendi gecikmesi; etiketteki değere eklenir.</summary>
    private const int DecoderDelay = 529;

    /// <exception cref="InvalidDataException">Dosyada MP3 karesi yok.</exception>
    public static Mp3Index Read(Stream stream)
    {
        var offsets = new List<long>();
        var (position, length, frameSize, priming) = (0L, stream.Length, 0, 0);
        var buffer = new byte[64 * 1024];
        var (start, count) = (0L, 0);
        while (position + Mp3Header.Length <= length)
        {
            if (position < start || position + Mp3Header.Length > start + count)
            {
                stream.Position = start = position;
                count = stream.ReadAtLeast(buffer, Mp3Header.Length, throwOnEndOfStream: false);
                if (count < Mp3Header.Length)
                {
                    break;
                }
            }

            // Bozuk bölüm bayt bayt atlanır; sonraki geçerli kareden devam edilir.
            if (Mp3Header.Read(buffer.AsSpan((int)(position - start))) is not { } header || (frameSize > 0 && header.Frames != frameSize))
            {
                position++;
                continue;
            }

            if (offsets.Count == 0 && frameSize == 0 && ReadTag(stream, position, header) is { } delay)
            {
                priming = delay;
                count = 0;
            }
            else
            {
                offsets.Add(position);
            }

            frameSize = header.Frames;
            position += header.Size;
        }

        return offsets.Count > 0 ? new(offsets, frameSize, priming) : throw new InvalidDataException("Dosyada MP3 karesi yok.");
    }

    /// <returns>İlk kare uzunluk etiketiyse baştaki dolgu; ses karesiyse <c>null</c>.</returns>
    private static int? ReadTag(Stream stream, long position, Mp3Header header)
    {
        var frame = new byte[header.Size];
        stream.Position = position;
        stream.ReadAtLeast(frame, frame.Length, throwOnEndOfStream: false);
        var tag = frame.AsSpan(Math.Min(frame.Length, Mp3Header.Length + header.SideSize));
        if (tag.Length < 8 || !(tag.StartsWith("Xing"u8) || tag.StartsWith("Info"u8)))
        {
            return null;
        }

        // İşaretler: kare sayısı (4 bayt), dosya boyu (4), konum tablosu (100), kalite (4). Ardından kodlayıcının etiketi gelir.
        var flags = tag[7];
        var at = 8 + ((flags & 1) != 0 ? 4 : 0) + ((flags & 2) != 0 ? 4 : 0) + ((flags & 4) != 0 ? 100 : 0) + ((flags & 8) != 0 ? 4 : 0);
        return tag.Length >= at + 24 && tag[at] != 0 ? ((tag[at + 21] << 4) | (tag[at + 22] >> 4)) + DecoderDelay : 0;
    }
}
