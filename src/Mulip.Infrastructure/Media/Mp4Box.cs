using System.Buffers.Binary;

namespace Mulip.Infrastructure.Media;

/// <summary>MP4 kutularını gezer: her kutu boyuyla (4 bayt) ve adıyla (4 bayt) başlar, içinde başka kutular olabilir.</summary>
internal static class Mp4Box
{
    public static ReadOnlySpan<byte> Find(ReadOnlySpan<byte> boxes, scoped ReadOnlySpan<byte> name) =>
        TryFind(boxes, name, out var body) ? body : throw Invalid();

    public static bool TryFind(ReadOnlySpan<byte> boxes, scoped ReadOnlySpan<byte> name, out ReadOnlySpan<byte> body)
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

    public static bool TryNext(scoped ref ReadOnlySpan<byte> boxes, out ReadOnlySpan<byte> name, out ReadOnlySpan<byte> body)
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

    /// <summary>Beklenenden kısa kutular da "dosya bozuk" sayılır; hazırlanmış bir dosya uygulamayı kapatamaz.</summary>
    /// <exception cref="InvalidDataException">Dosya beklenen biçimde değil.</exception>
    public static T Parse<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is ArgumentOutOfRangeException or IndexOutOfRangeException or OverflowException)
        {
            throw new InvalidDataException("MP4 dosyası beklenen biçimde değil.", exception);
        }
    }

    public static InvalidDataException Invalid() => new("MP4 dosyası beklenen biçimde değil.");
}
