using System.Buffers.Binary;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// Mulip'in yazdığı parçalı MP4 içindeki AAC sesinin dizini. Dosya yaklaşık birer saniyelik bağımsız parçalardan oluşur;
/// başlık ile istenen parçadan sonrası, tek başına çalınabilen bir akıştır. Bu sayede ileri sarmak için FFmpeg'e dosya yolu
/// vermek gerekmez.
/// </summary>
internal sealed record AacIndex(int SampleRate, int Channels, long LengthFrames, int HeaderSize, IReadOnlyList<AacIndex.Fragment> Fragments)
{
    /// <summary>AAC-LC'de her paket 1024 örnektir.</summary>
    private const int PacketFrames = 1024;

    private const int MaxHeaderSize = 1 << 20;
    private const int MaxFragmentHeaderSize = 1 << 20;

    /// <param name="Offset">Parçanın dosyadaki yeri.</param>
    /// <param name="StartFrame">Buradan başlatılan akışın ilk örneğinin şarkıdaki yeri.</param>
    internal readonly record struct Fragment(long Offset, long StartFrame);

    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    public static AacIndex Read(Stream stream)
    {
        var fragments = new List<Fragment>();
        (int Rate, int Channels, long Priming)? sound = null;
        var (position, length, frames) = (0L, stream.Length, 0L);
        Span<byte> head = stackalloc byte[8];
        while (position + head.Length <= length)
        {
            stream.Position = position;
            stream.ReadExactly(head);
            var size = (long)BinaryPrimitives.ReadUInt32BigEndian(head);
            if (size < head.Length || position + size > length)
            {
                throw Invalid();
            }

            if (head[4..].SequenceEqual("moov"u8))
            {
                sound = ReadSound(ReadBody(stream, size, MaxHeaderSize));
            }
            else if (head[4..].SequenceEqual("moof"u8))
            {
                fragments.Add(new(position, frames));
                frames += PacketFrames * (long)CountPackets(ReadBody(stream, size, MaxFragmentHeaderSize));
            }

            position += size;
        }

        return sound is { } found && fragments.Count > 0 && fragments[0].Offset <= MaxHeaderSize && frames > found.Priming
            ? new(found.Rate, found.Channels, frames - found.Priming, (int)fragments[0].Offset, fragments)
            : throw Invalid();
    }

    /// <summary>Yeni yazılmış dosyada baştaki dolgunun uzunluğunu düzeltir. Yalnız henüz yerine konmamış geçici dosyada kullanılır.</summary>
    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    public static void WritePriming(string path, int frames)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        var header = new byte[Read(stream).HeaderSize];
        stream.Position = 0;
        stream.ReadExactly(header);

        // elst: ad (4), sürüm (4), kayıt sayısı (4), süre (4), başlangıç (4).
        var at = header.AsSpan().IndexOf("elst"u8);
        if (at < 0 || at + 20 > header.Length || header[at + 4] != 0)
        {
            throw Invalid();
        }

        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(at + 16), frames);
        stream.Position = at + 16;
        stream.Write(header, at + 16, 4);
    }

    /// <summary>
    /// Konumdan en az bir paket önce başlayan parça. AAC'de bir paket ancak öncekiyle birlikte doğru çözülür; ilk paket ısınmadır.
    /// </summary>
    public Fragment FragmentFor(long frame)
    {
        var (low, high) = (0, Fragments.Count - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            if (Fragments[middle].StartFrame + PacketFrames <= frame)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return Fragments[low];
    }

    private static byte[] ReadBody(Stream stream, long size, int limit)
    {
        if (size > limit)
        {
            throw Invalid();
        }

        var body = new byte[size - 8];
        stream.ReadExactly(body);
        return body;
    }

    private static (int Rate, int Channels, long Priming) ReadSound(ReadOnlySpan<byte> moov)
    {
        var track = Find(moov, "trak"u8);
        var description = Find(Find(Find(Find(track, "mdia"u8), "minf"u8), "stbl"u8), "stsd"u8);
        if (description.Length < 16 || !description.Slice(12, 4).SequenceEqual("mp4a"u8))
        {
            throw Invalid();
        }

        // stsd: 8 bayt başlık; mp4a: 8 bayt kutu başlığı ve 28 bayt sabit alan. Ses ayarı onun içindeki esds kutusundadır.
        var (rate, channels) = ReadConfig(Find(description[44..], "esds"u8));
        return (rate, channels, ReadPriming(track));
    }

    /// <summary>Kodlayıcının başa eklediği, duyulmaması gereken örnek sayısı.</summary>
    private static long ReadPriming(ReadOnlySpan<byte> track)
    {
        if (!TryFind(track, "edts"u8, out var edits) || !TryFind(edits, "elst"u8, out var list))
        {
            return 0;
        }

        // Sürüm ve kayıt sayısı 8 bayttır; ardından süre ve başlangıç gelir (sürüm 1'de sekizer bayt).
        var start = list[0] == 1 ? BinaryPrimitives.ReadInt64BigEndian(list[16..]) : BinaryPrimitives.ReadInt32BigEndian(list[12..]);
        return BinaryPrimitives.ReadUInt32BigEndian(list[4..]) == 1 && start >= 0 ? start : throw Invalid();
    }

    /// <summary>MPEG-4 ses ayarı: 5 bit tür (2 = LC), 4 bit hız, 4 bit kanal, 1 bit paket uzunluğu.</summary>
    private static (int Rate, int Channels) ReadConfig(ReadOnlySpan<byte> esds)
    {
        // Ayar, 5 etiketli tanımlayıcıdadır; öncesindeki 3 ve 4 etiketlileri de içerir. Uzunluklar 7 bitlik gruplarla yazılır.
        var at = 4;
        Descend(esds, ref at, tag: 3, skip: 3);
        Descend(esds, ref at, tag: 4, skip: 13);
        Descend(esds, ref at, tag: 5, skip: 0);
        var bits = BinaryPrimitives.ReadUInt16BigEndian(esds[at..]);
        ReadOnlySpan<int> rates = [96000, 88200, 64000, 48000, 44100, 32000, 24000, 22050, 16000, 12000, 11025, 8000, 7350];
        var (type, rate, channels, isShort) = (bits >> 11, (bits >> 7) & 0x0F, (bits >> 3) & 0x0F, (bits & 0x04) != 0);
        return type == 2 && rate < rates.Length && channels is >= 1 and <= 7 && !isShort
            ? (rates[rate], channels == 7 ? 8 : channels)
            : throw Invalid();
    }

    private static void Descend(ReadOnlySpan<byte> esds, ref int at, byte tag, int skip)
    {
        if (at >= esds.Length || esds[at++] != tag)
        {
            throw Invalid();
        }

        while (at < esds.Length && (esds[at++] & 0x80) != 0)
        {
        }

        at += skip;
    }

    private static int CountPackets(ReadOnlySpan<byte> moof)
    {
        var count = 0u;
        var track = Find(moof, "traf"u8);
        while (TryNext(ref track, out var name, out var body))
        {
            if (name.SequenceEqual("trun"u8))
            {
                count += BinaryPrimitives.ReadUInt32BigEndian(body[4..]);
            }
        }

        return count <= int.MaxValue / PacketFrames ? (int)count : throw Invalid();
    }

    private static ReadOnlySpan<byte> Find(ReadOnlySpan<byte> boxes, scoped ReadOnlySpan<byte> name) =>
        TryFind(boxes, name, out var body) ? body : throw Invalid();

    private static bool TryFind(ReadOnlySpan<byte> boxes, scoped ReadOnlySpan<byte> name, out ReadOnlySpan<byte> body)
    {
        while (TryNext(ref boxes, out var found, out body))
        {
            if (found.SequenceEqual(name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryNext(scoped ref ReadOnlySpan<byte> boxes, out ReadOnlySpan<byte> name, out ReadOnlySpan<byte> body)
    {
        name = default;
        body = default;
        if (boxes.Length < 8)
        {
            return false;
        }

        var size = BinaryPrimitives.ReadUInt32BigEndian(boxes);
        if (size < 8 || size > boxes.Length)
        {
            throw Invalid();
        }

        name = boxes.Slice(4, 4);
        body = boxes[8..(int)size];
        boxes = boxes[(int)size..];
        return true;
    }

    private static InvalidDataException Invalid() => new("AAC dosyası beklenen biçimde değil.");
}
