using System.Buffers.Binary;
using Mulip.Infrastructure.Media;
using static Mulip.Infrastructure.Media.Mp4Box;

namespace Mulip.Infrastructure.Videos;

/// <summary>
/// Şifreli hesaptaki parçalı MP4'ün dizini. Her parça bir anahtar kareyle başlar; başlık ile istenen parçadan sonrası tek başına
/// oynatılabilen bir akıştır. Dizin dosyanın sonundadır (mfra), bu yüzden bütün dosya çözülmeden okunur.
/// </summary>
/// <param name="HeaderSize">İlk parçadan önceki bölüm (ftyp ve moov).</param>
/// <param name="End">Son parçanın bittiği yer.</param>
internal sealed record FragmentedVideo(long HeaderSize, long End, uint TimeScale, IReadOnlyList<FragmentedVideo.Fragment> Fragments)
{
    /// <summary>Bu kadarı parçaların en çok kaç bayt başlık taşıyabileceğini sınırlar; bozuk boyut belleği dolduramaz.</summary>
    private const int MaxBoxSize = 16 << 20;

    /// <summary>Sesin ısınması ve sıralaması değişen kareler için istenen yerden bu kadar önce başlanır.</summary>
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(0.2);

    /// <param name="Time">Görüntünün <see cref="TimeScale"/> birimiyle başladığı an.</param>
    internal readonly record struct Fragment(long Offset, long Time);

    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    /// <exception cref="IOException">Dosya okunamadı.</exception>
    public static FragmentedVideo Read(Stream stream) => Parse(() => ReadCore(stream));

    private static FragmentedVideo ReadCore(Stream stream)
    {
        var (headerSize, moov) = ReadHeader(stream);
        var (track, timeScale) = FindVideoTrack(moov);

        // Son 16 bayt: mfro kutusu ve içinde mfra'nın toplam boyu.
        Span<byte> tail = stackalloc byte[16];
        if (stream.Length < headerSize + tail.Length)
        {
            throw Invalid();
        }

        stream.Position = stream.Length - tail.Length;
        stream.ReadExactly(tail);
        long size = BinaryPrimitives.ReadUInt32BigEndian(tail[12..]);
        if (!tail[4..8].SequenceEqual("mfro"u8) || size is < 16 or > MaxBoxSize || size > stream.Length - headerSize)
        {
            throw Invalid();
        }

        var end = stream.Length - size;
        var fragments = ReadFragments(ReadBox(stream, end, "mfra"u8), track, headerSize, end);
        return fragments.Count > 0 && fragments[0].Offset == headerSize ? new(headerSize, end, timeScale, fragments) : throw Invalid();
    }

    /// <summary>İstenen anı içeren veya ondan önce başlayan parçanın yeri.</summary>
    public long OffsetFor(TimeSpan position)
    {
        var wanted = (long)((position - Margin).TotalSeconds * TimeScale);
        var (low, high) = (0, Fragments.Count - 1);
        while (low < high)
        {
            var middle = (low + high + 1) / 2;
            (low, high) = Fragments[middle].Time <= wanted ? (middle, high) : (low, middle - 1);
        }

        return Fragments[low].Offset;
    }

    /// <summary>Görüntünün gerçek uzunluğu: son parçanın başlangıcı ve içindeki karelerin süreleri.</summary>
    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    public long ReadLength(Stream stream) => Parse(() => ReadLengthCore(stream));

    private long ReadLengthCore(Stream stream)
    {
        var (_, moov) = ReadHeader(stream);
        var track = FindVideoTrack(moov).Id;
        return ReadTiming(ReadBox(stream, Fragments[^1].Offset, "moof"u8), track, DefaultDurationOf(moov, track)) is { } last
            ? last.Start + last.Duration
            : throw Invalid();
    }

    public static byte[] ReadBox(Stream stream, long offset, ReadOnlySpan<byte> name)
    {
        Span<byte> head = stackalloc byte[8];
        stream.Position = offset;
        stream.ReadExactly(head);
        var size = BinaryPrimitives.ReadUInt32BigEndian(head);
        if (size < head.Length || size > MaxBoxSize || size > stream.Length - offset || !head[4..].SequenceEqual(name))
        {
            throw Invalid();
        }

        var body = new byte[size - head.Length];
        stream.ReadExactly(body);
        return body;
    }

    private static (long Size, byte[] Moov) ReadHeader(Stream stream)
    {
        Span<byte> head = stackalloc byte[8];
        var position = 0L;
        while (position + head.Length <= stream.Length)
        {
            stream.Position = position;
            stream.ReadExactly(head);
            var size = BinaryPrimitives.ReadUInt32BigEndian(head);
            if (head[4..].SequenceEqual("moov"u8))
            {
                return (position + size, ReadBox(stream, position, "moov"u8));
            }

            // moov'dan önce yalnız küçük kutular bulunur.
            if (size < head.Length || size > MaxBoxSize)
            {
                break;
            }

            position += size;
        }

        throw Invalid();
    }

    private static (uint Id, uint TimeScale) FindVideoTrack(ReadOnlySpan<byte> moov)
    {
        while (TryNext(ref moov, out var name, out var body))
        {
            if (!name.SequenceEqual("trak"u8))
            {
                continue;
            }

            // tkhd ve mdhd: sürüm 1'de tarihler sekizer bayttır.
            var media = Find(body, "mdia"u8);
            var track = Find(body, "tkhd"u8);
            var header = Find(media, "mdhd"u8);
            if (Find(media, "hdlr"u8).Slice(8, 4).SequenceEqual("vide"u8))
            {
                var scale = BinaryPrimitives.ReadUInt32BigEndian(header[(header[0] == 1 ? 20 : 12)..]);
                return scale > 0 ? (BinaryPrimitives.ReadUInt32BigEndian(track[(track[0] == 1 ? 20 : 12)..]), scale) : throw Invalid();
            }
        }

        throw Invalid();
    }

    private static List<Fragment> ReadFragments(ReadOnlySpan<byte> mfra, uint track, long start, long end)
    {
        var fragments = new List<Fragment>();
        while (TryNext(ref mfra, out var name, out var body))
        {
            // tfra: sürüm (4), iz (4), alan boyları (4), kayıt sayısı (4); sonra kayıtlar.
            if (!name.SequenceEqual("tfra"u8) || BinaryPrimitives.ReadUInt32BigEndian(body[4..]) != track)
            {
                continue;
            }

            var isWide = body[0] == 1;
            var lengths = body[11];
            var entrySize = (isWide ? 16 : 8) + ((lengths >> 4) & 3) + ((lengths >> 2) & 3) + (lengths & 3) + 3;
            var count = BinaryPrimitives.ReadUInt32BigEndian(body[12..]);
            var entries = body[16..];
            if ((long)count * entrySize > entries.Length)
            {
                throw Invalid();
            }

            for (var i = 0; i < count; i++)
            {
                var entry = entries[(i * entrySize)..];
                var fragment = isWide
                    ? new Fragment(BinaryPrimitives.ReadInt64BigEndian(entry[8..]), BinaryPrimitives.ReadInt64BigEndian(entry))
                    : new Fragment(BinaryPrimitives.ReadUInt32BigEndian(entry[4..]), BinaryPrimitives.ReadUInt32BigEndian(entry));
                if (fragment.Offset < start || fragment.Offset >= end || (fragments.Count > 0 && fragment.Offset <= fragments[^1].Offset))
                {
                    throw Invalid();
                }

                fragments.Add(fragment);
            }
        }

        return fragments;
    }

    private static uint DefaultDurationOf(ReadOnlySpan<byte> moov, uint track)
    {
        if (TryFind(moov, "mvex"u8, out var extends))
        {
            while (TryNext(ref extends, out var name, out var body))
            {
                if (name.SequenceEqual("trex"u8) && BinaryPrimitives.ReadUInt32BigEndian(body[4..]) == track)
                {
                    return BinaryPrimitives.ReadUInt32BigEndian(body[12..]);
                }
            }
        }

        return 0;
    }

    /// <summary>Parçadaki görüntünün başlangıcı ve toplam süresi.</summary>
    private static (long Start, long Duration)? ReadTiming(ReadOnlySpan<byte> moof, uint track, uint defaultDuration)
    {
        while (TryNext(ref moof, out var name, out var traf))
        {
            if (!name.SequenceEqual("traf"u8))
            {
                continue;
            }

            // tfhd: işaretler (4), iz (4), sonra işaretlere göre konum (8), tanım sırası (4) ve varsayılan süre (4).
            var header = Find(traf, "tfhd"u8);
            if (BinaryPrimitives.ReadUInt32BigEndian(header[4..]) != track)
            {
                continue;
            }

            var flags = BinaryPrimitives.ReadUInt32BigEndian(header);
            if ((flags & 0x8) != 0)
            {
                defaultDuration = BinaryPrimitives.ReadUInt32BigEndian(header[(8 + ((flags & 0x1) != 0 ? 8 : 0) + ((flags & 0x2) != 0 ? 4 : 0))..]);
            }

            var decodeTime = Find(traf, "tfdt"u8);
            var start = decodeTime[0] == 1 ? BinaryPrimitives.ReadInt64BigEndian(decodeTime[4..]) : BinaryPrimitives.ReadUInt32BigEndian(decodeTime[4..]);
            var duration = 0L;
            while (TryNext(ref traf, out var child, out var run))
            {
                if (child.SequenceEqual("trun"u8))
                {
                    duration += DurationOf(run, defaultDuration);
                }
            }

            return (start, duration);
        }

        return null;
    }

    private static long DurationOf(ReadOnlySpan<byte> run, uint defaultDuration)
    {
        var flags = BinaryPrimitives.ReadUInt32BigEndian(run);
        var count = BinaryPrimitives.ReadUInt32BigEndian(run[4..]);
        if ((flags & 0x100) == 0)
        {
            return (long)count * defaultDuration;
        }

        // Her kare için sırayla süre, boy, işaret ve sıra farkı; yalnız işaretlenenler yazılır.
        var at = 8 + ((flags & 0x1) != 0 ? 4 : 0) + ((flags & 0x4) != 0 ? 4 : 0);
        var step = 4 + ((flags & 0x200) != 0 ? 4 : 0) + ((flags & 0x400) != 0 ? 4 : 0) + ((flags & 0x800) != 0 ? 4 : 0);
        if (at + ((long)count * step) > run.Length)
        {
            throw Invalid();
        }

        var duration = 0L;
        for (var i = 0; i < count; i++)
        {
            duration += BinaryPrimitives.ReadUInt32BigEndian(run[(at + (i * step))..]);
        }

        return duration;
    }
}

/// <summary>
/// Canvas'ı bitmeyen tek bir video gibi verir. FFmpeg borudan başa saramaz; bu yüzden parçalar yinelenir ve her turda zamanları
/// kaydırılır.
/// </summary>
internal sealed class LoopingVideoStream : ForwardStream
{
    /// <summary>Canvas en çok birkaç saniyedir; başlıkları bunun çok altındadır.</summary>
    private const long MaxHeaders = 32L << 20;

    private readonly Stream _source;
    private readonly List<(byte[] Moof, IReadOnlyList<(int At, bool IsWide)> Times, long DataOffset, long DataLength)> _parts = [];
    private readonly long _length;
    private byte[] _current;
    private int _read;
    private int _part = -1;
    private long _dataRead;
    private long _shift;

    /// <param name="source">İleri sarılabilir parçalı MP4; bu akışla birlikte kapanır.</param>
    public LoopingVideoStream(Stream source)
    {
        _source = source;
        var video = FragmentedVideo.Read(source);
        _length = video.ReadLength(source);
        _current = new byte[video.HeaderSize];
        source.Position = 0;
        source.ReadExactly(_current);
        var headers = 0L;
        for (var i = 0; i < video.Fragments.Count; i++)
        {
            var offset = video.Fragments[i].Offset;
            var body = FragmentedVideo.ReadBox(source, offset, "moof"u8);
            var moof = new byte[body.Length + 8];
            BinaryPrimitives.WriteInt32BigEndian(moof, moof.Length);
            "moof"u8.CopyTo(moof.AsSpan(4));
            body.CopyTo(moof, 8);
            var next = i + 1 < video.Fragments.Count ? video.Fragments[i + 1].Offset : video.End;
            headers += moof.Length;
            if (headers > MaxHeaders || offset + moof.Length > next)
            {
                throw Invalid();
            }

            _parts.Add((moof, FindTimes(moof), offset + moof.Length, next - offset - moof.Length));
        }

        if (_length <= 0)
        {
            throw Invalid();
        }
    }

    public override int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty)
        {
            return 0;
        }

        if (_read < _current.Length)
        {
            var count = Math.Min(buffer.Length, _current.Length - _read);
            _current.AsSpan(_read, count).CopyTo(buffer);
            _read += count;
            return count;
        }

        if (_part >= 0 && _dataRead < _parts[_part].DataLength)
        {
            var part = _parts[_part];
            _source.Position = part.DataOffset + _dataRead;
            var count = _source.Read(buffer[..(int)Math.Min(buffer.Length, part.DataLength - _dataRead)]);
            _dataRead += count;
            return count > 0 ? count : throw new EndOfStreamException();
        }

        if (++_part == _parts.Count)
        {
            _part = 0;
            _shift += _length;
        }

        _current = Shift(_parts[_part].Moof, _parts[_part].Times);
        (_read, _dataRead) = (0, 0);
        return Read(buffer);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _source.Dispose();
        }

        base.Dispose(disposing);
    }

    private byte[] Shift(byte[] moof, IReadOnlyList<(int At, bool IsWide)> times)
    {
        var shifted = moof.ToArray();
        foreach (var (at, isWide) in times)
        {
            var target = shifted.AsSpan(at);
            if (isWide)
            {
                BinaryPrimitives.WriteInt64BigEndian(target, BinaryPrimitives.ReadInt64BigEndian(target) + _shift);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(target, (uint)(BinaryPrimitives.ReadUInt32BigEndian(target) + _shift));
            }
        }

        return shifted;
    }

    /// <summary>Kutuların yerleri boylarıyla izlenir; "tfdt" baytları başka bir verinin içinde de geçebilir.</summary>
    private static List<(int At, bool IsWide)> FindTimes(byte[] moof)
    {
        var times = new List<(int, bool)>();
        Walk(8, moof.Length, isInTrack: false);
        return times;

        // traf içinde traf bulunmaz; iç içe binlerce kutu yığını taşırırdı.
        void Walk(int from, int to, bool isInTrack)
        {
            while (from + 8 <= to)
            {
                var size = BinaryPrimitives.ReadInt32BigEndian(moof.AsSpan(from));
                if (size < 8 || size > to - from)
                {
                    throw Invalid();
                }

                var name = moof.AsSpan(from + 4, 4);
                if (!isInTrack && name.SequenceEqual("traf"u8))
                {
                    Walk(from + 8, from + size, isInTrack: true);
                }
                else if (isInTrack && name.SequenceEqual("tfdt"u8))
                {
                    // Sürüm (4) ve ardından 4 veya 8 baytlık zaman.
                    var isWide = size > 8 && moof[from + 8] == 1;
                    if (size < (isWide ? 20 : 16))
                    {
                        throw Invalid();
                    }

                    times.Add((from + 12, isWide));
                }

                from += size;
            }
        }
    }
}
