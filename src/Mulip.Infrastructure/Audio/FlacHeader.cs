using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Mulip.Infrastructure.Audio;

/// <summary>
/// FLAC'ın STREAMINFO bölümü. FFmpeg boruya yazarken başa dönemediği için sesin uzunluğunu ve özetini boş bırakır; ses bir kez
/// çözülünce ikisi de bilinir ve yerine yazılır.
/// </summary>
internal static class FlacHeader
{
    /// <summary>"fLaC" (4), bölüm başlığı (4), STREAMINFO (34).</summary>
    public const int Size = 42;

    /// <summary>Örnek hızı (20 bit), kanal (3), bit derinliği (5) ve örnek sayısı (36) birlikte 8 bayttır; ardından MD5 gelir.</summary>
    private const int PackedOffset = 18;

    private const long MaxFrames = (1L << 36) - 1;

    /// <returns>Kanal sayısı ve bit derinliği.</returns>
    /// <exception cref="InvalidDataException">FLAC değil.</exception>
    public static (int Channels, int BitDepth) Read(ReadOnlySpan<byte> header)
    {
        if (header.Length < Size || !header.StartsWith("fLaC"u8) || (header[4] & 0x7F) != 0)
        {
            throw new InvalidDataException("Dosya beklenen FLAC biçiminde değil.");
        }

        var packed = BinaryPrimitives.ReadUInt64BigEndian(header[PackedOffset..]);
        return ((int)((packed >> 41) & 0x7) + 1, (int)((packed >> 36) & 0x1F) + 1);
    }

    /// <returns>Yazılacak yer ve baytlar.</returns>
    public static (long Offset, byte[] Bytes) Complete(ReadOnlySpan<byte> header, long frames, ReadOnlySpan<byte> md5)
    {
        var bytes = header.Slice(PackedOffset, 8 + MD5.HashSizeInBytes).ToArray();
        var packed = BinaryPrimitives.ReadUInt64BigEndian(bytes);
        BinaryPrimitives.WriteUInt64BigEndian(bytes, (packed & ~(ulong)MaxFrames) | (ulong)Math.Min(frames, MaxFrames));
        md5.CopyTo(bytes.AsSpan(8));
        return (PackedOffset, bytes);
    }
}
