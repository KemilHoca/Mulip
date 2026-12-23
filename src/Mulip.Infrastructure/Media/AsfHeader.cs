using System.Buffers.Binary;

namespace Mulip.Infrastructure.Media;

/// <summary>WMA (ASF) dosyasının başlığında yazan dosya boyutunu gerçek boyutla eşitler.</summary>
/// <remarks>
/// ATL etiketleri ekleyince dosya büyür ama başlıktaki boyut eski kalır. Kapak büyükse FFmpeg kullanan programlar
/// dosyanın yazılı süresine güvenmez ve süreyi yanlış tahmin eder.
/// </remarks>
internal static class AsfHeader
{
    /// <summary>Başlık nesnesi: kimlik (16), boyut (8), nesne sayısı (4), ayrılmış (2).</summary>
    private const int HeaderSize = 30;

    /// <summary>Dosya bilgisi nesnesinde boyut alanının yeri: kimlik (16), nesne boyutu (8), dosya kimliği (16).</summary>
    private const int FileSizeOffset = 40;

    private static ReadOnlySpan<byte> HeaderId => [0x30, 0x26, 0xB2, 0x75, 0x8E, 0x66, 0xCF, 0x11, 0xA6, 0xD9, 0x00, 0xAA, 0x00, 0x62, 0xCE, 0x6C];

    private static ReadOnlySpan<byte> FilePropertiesId => [0xA1, 0xDC, 0xAB, 0x8C, 0x47, 0xA9, 0xCF, 0x11, 0x8E, 0xE4, 0x00, 0xC0, 0x0C, 0x20, 0x53, 0x65];

    /// <summary>Etiketler yazıldıktan sonra WMA başlığındaki dosya boyutunu düzeltir; sese ve etiketlere dokunmaz.</summary>
    public static void UpdateFileSize(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Span<byte> header = stackalloc byte[HeaderSize];
        file.ReadExactly(header);
        if (!header[..16].SequenceEqual(HeaderId))
        {
            throw new InvalidDataException("WMA dosyası değil.");
        }

        var end = Math.Min(BinaryPrimitives.ReadInt64LittleEndian(header[16..]), file.Length);
        Span<byte> item = stackalloc byte[24];
        for (long at = HeaderSize; at + item.Length <= end;)
        {
            file.Position = at;
            file.ReadExactly(item);
            var size = BinaryPrimitives.ReadInt64LittleEndian(item[16..]);
            if (size < item.Length || size > end - at)
            {
                break;
            }

            if (item[..16].SequenceEqual(FilePropertiesId) && size >= FileSizeOffset + 8)
            {
                Span<byte> length = stackalloc byte[8];
                BinaryPrimitives.WriteInt64LittleEndian(length, file.Length);
                file.Position = at + FileSizeOffset;
                file.Write(length);
                file.Flush(flushToDisk: true);
                return;
            }

            at += size;
        }

        throw new InvalidDataException("WMA başlığında dosya bilgisi yok.");
    }
}
