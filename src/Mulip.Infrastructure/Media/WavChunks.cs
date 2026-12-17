using System.Buffers.Binary;
using System.Text;

namespace Mulip.Infrastructure.Media;

/// <summary>
/// WAV dosyasındaki bölümlerin (chunk) sırasını Windows Gezgini'nin okuyacağı biçime getirir.
/// </summary>
/// <remarks>
/// Gezgin, başlık ve sanatçı gibi bilgileri yalnız ses verisinden (<c>data</c>) sonra gelen <c>LIST/INFO</c> bölümünden
/// okur ve bu metni sistemin eski kod sayfasıyla (Türkçe Windows'ta 1254) çözer. ATL bölümü sesten önce ve UTF-8 ile
/// yazar; bu yüzden Gezgin hiçbir bilgi göstermiyordu. Zengin etiketler (kapak, sözler) <c>id3 </c> bölümünde kalır;
/// Mulip ve çoğu oynatıcı önce onu okur. Kapağı Gezgin WAV'da hiç göstermez.
/// </remarks>
internal static class WavChunks
{
    private const int HeaderSize = 12;

    /// <summary>Bilgi ve etiket bölümlerini sona taşır; Windows'ta bilgi metnini sistem kod sayfasına çevirir.</summary>
    public static void MoveTagsAfterAudio(string path)
    {
        var temporary = $"{path}.chunks";
        try
        {
            using (var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
            {
                var chunks = Read(input);
                var tags = chunks.Where(chunk => chunk.Id is "LIST" or "id3 " or "ID3 ").ToList();
                if (tags.Count == 0)
                {
                    return;
                }

                using var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 20);
                output.Write("RIFF"u8);
                output.Write(new byte[4]);
                output.Write("WAVE"u8);
                foreach (var chunk in chunks.Except(tags).Concat(tags))
                {
                    if (chunk.Id == "LIST" && ReadBytes(input, chunk) is var list && IsInfo(list))
                    {
                        WriteChunk(output, "LIST", ToSystemCodePage(list));
                    }
                    else
                    {
                        CopyChunk(input, output, chunk);
                    }
                }

                // RIFF boyutu: dosyanın ilk 8 baytı dışında kalan her şey.
                Span<byte> size = stackalloc byte[4];
                BinaryPrimitives.WriteUInt32LittleEndian(size, checked((uint)(output.Length - 8)));
                output.Position = 4;
                output.Write(size);
                output.Flush(flushToDisk: true);
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static List<Chunk> Read(FileStream input)
    {
        Span<byte> header = stackalloc byte[HeaderSize];
        input.ReadExactly(header);
        if (!header[..4].SequenceEqual("RIFF"u8) || !header[8..12].SequenceEqual("WAVE"u8))
        {
            throw new InvalidDataException("WAV dosyası değil.");
        }

        var chunks = new List<Chunk>();
        Span<byte> chunkHeader = stackalloc byte[8];
        while (input.Position + 8 <= input.Length)
        {
            input.ReadExactly(chunkHeader);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(chunkHeader[4..]);
            var start = input.Position;
            if (start + size > input.Length)
            {
                throw new InvalidDataException("WAV bölümü dosyanın sonunu aşıyor.");
            }

            chunks.Add(new Chunk(Encoding.ASCII.GetString(chunkHeader[..4]), start, size));

            // Tek sayıda bayt içeren bölümün ardından bir dolgu baytı gelir.
            input.Position = start + size + (size & 1);
        }

        return chunks;
    }

    private static bool IsInfo(byte[] list) => list.Length >= 4 && list.AsSpan(0, 4).SequenceEqual("INFO"u8);

    private static byte[] ReadBytes(FileStream input, Chunk chunk)
    {
        var bytes = new byte[chunk.Size];
        input.Position = chunk.Start;
        input.ReadExactly(bytes);
        return bytes;
    }

    private static void CopyChunk(FileStream input, FileStream output, Chunk chunk)
    {
        WriteHeader(output, chunk.Id, chunk.Size);
        input.Position = chunk.Start;
        var buffer = new byte[1 << 20];
        for (var left = (long)chunk.Size; left > 0;)
        {
            var read = input.Read(buffer, 0, (int)Math.Min(buffer.Length, left));
            if (read == 0)
            {
                throw new EndOfStreamException();
            }

            output.Write(buffer, 0, read);
            left -= read;
        }

        WritePadding(output, chunk.Size);
    }

    private static void WriteChunk(FileStream output, string id, byte[] content)
    {
        WriteHeader(output, id, (uint)content.Length);
        output.Write(content);
        WritePadding(output, (uint)content.Length);
    }

    private static void WriteHeader(FileStream output, string id, uint size)
    {
        Span<byte> header = stackalloc byte[8];
        Encoding.ASCII.GetBytes(id, header);
        BinaryPrimitives.WriteUInt32LittleEndian(header[4..], size);
        output.Write(header);
    }

    private static void WritePadding(FileStream output, uint size)
    {
        if ((size & 1) == 1)
        {
            output.WriteByte(0);
        }
    }

    /// <summary>
    /// UTF-8 yazılmış bilgi metinlerini Windows'un sistem kod sayfasına çevirir. Bu kod sayfasında karşılığı olmayan harf
    /// "?" olur; tam metin <c>id3 </c> bölümünde durur. Windows dışındaki sistemlerde UTF-8 olduğu gibi kalır.
    /// </summary>
    private static byte[] ToSystemCodePage(byte[] list)
    {
        if (!OperatingSystem.IsWindows() || SystemEncoding() is not { } encoding)
        {
            return list;
        }

        using var result = new MemoryStream();
        result.Write("INFO"u8);
        Span<byte> header = stackalloc byte[8];
        for (var at = 4; at + 8 <= list.Length;)
        {
            var id = Encoding.ASCII.GetString(list, at, 4);
            var size = (int)BinaryPrimitives.ReadUInt32LittleEndian(list.AsSpan(at + 4));
            var value = Encoding.UTF8.GetString(list, at + 8, Math.Min(size, list.Length - at - 8)).TrimEnd('\0');
            var bytes = encoding.GetBytes(value + "\0");
            Encoding.ASCII.GetBytes(id, header);
            BinaryPrimitives.WriteUInt32LittleEndian(header[4..], (uint)bytes.Length);
            result.Write(header);
            result.Write(bytes);
            if ((bytes.Length & 1) == 1)
            {
                result.WriteByte(0);
            }

            at += 8 + size + (size & 1);
        }

        return result.ToArray();
    }

    /// <summary>Windows'un etkin ANSI kod sayfası (0 numarası onu verir); bilinmiyorsa boş.</summary>
    private static Encoding? SystemEncoding()
    {
        var provider = CodePagesEncodingProvider.Instance;
        return provider.GetEncoding(0) is { } encoding && encoding.CodePage != Encoding.UTF8.CodePage
            ? provider.GetEncoding(encoding.CodePage, new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback)
            : null;
    }

    /// <param name="Start">Bölüm içeriğinin dosyadaki başlangıcı (başlığın hemen arkası).</param>
    private sealed record Chunk(string Id, long Start, uint Size);
}
