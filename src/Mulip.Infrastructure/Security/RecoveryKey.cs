using System.Security.Cryptography;

namespace Mulip.Infrastructure.Security;

/// <summary>
/// 256 bitlik rastgele kurtarma anahtarının okunur yazımı: dörderli 14 grup. Son grup yazım hatasını
/// yakalayan sağlama değeridir. Karışan harfler (O/0, I/L/1) okunurken düzeltilir.
/// </summary>
internal static class RecoveryKey
{
    public const int Size = 32;

    private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    private const int DataLength = 52;
    private const int ChecksumLength = 4;

    public static string Format(ReadOnlySpan<byte> key)
    {
        var text = Encode(key, DataLength) + Checksum(key);
        return string.Join('-', text.Chunk(4).Select(group => new string(group)));
    }

    /// <returns>Anahtar baytları; yazım hatası varsa <c>null</c>.</returns>
    public static byte[]? TryParse(string text)
    {
        var key = new byte[Size];
        var buffer = 0;
        var bitCount = 0;
        var position = 0;
        var checksum = "";

        foreach (var typed in text)
        {
            if (char.IsWhiteSpace(typed) || typed == '-')
            {
                continue;
            }

            var character = char.ToUpperInvariant(typed) switch { 'O' => '0', 'I' or 'L' => '1', var other => other };
            var value = Alphabet.IndexOf(character);
            if (value < 0 || position >= DataLength + ChecksumLength)
            {
                return null;
            }

            if (position++ >= DataLength)
            {
                checksum += character;
                continue;
            }

            buffer = (buffer << 5) | value;
            bitCount += 5;
            if (bitCount >= 8)
            {
                bitCount -= 8;
                key[(position * 5 / 8) - 1] = (byte)(buffer >> bitCount);
                buffer &= (1 << bitCount) - 1;
            }
        }

        // 52 karakter 260 bittir; artan 4 bit sıfır olmalıdır.
        return position == DataLength + ChecksumLength && buffer == 0 && checksum == Checksum(key) ? key : null;
    }

    private static string Checksum(ReadOnlySpan<byte> key) => Encode(SHA256.HashData(key).AsSpan(0, 3), ChecksumLength);

    private static string Encode(ReadOnlySpan<byte> bytes, int length)
    {
        var text = new char[length];
        for (var index = 0; index < length; index++)
        {
            var value = 0;
            for (var bit = index * 5; bit < (index * 5) + 5; bit++)
            {
                var isSet = bit / 8 < bytes.Length && ((bytes[bit / 8] >> (7 - (bit % 8))) & 1) == 1;
                value = (value << 1) | (isSet ? 1 : 0);
            }

            text[index] = Alphabet[value];
        }

        return new string(text);
    }
}
