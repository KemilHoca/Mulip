using System.Text;

namespace Mulip.Application.Export;

/// <summary>Şarkı ve sanatçı adlarından üç işletim sisteminde de geçerli dosya adı üretir.</summary>
public static class ExportNames
{
    private const int MaxLength = 100;

    private static readonly char[] Invalid = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    /// <summary>Windows'un uzantılı hâlini de kabul etmediği aygıt adları.</summary>
    private static readonly HashSet<string> Reserved = new(
        ["CON", "PRN", "AUX", "NUL", .. Enumerable.Range(1, 9).SelectMany(number => new[] { $"COM{number}", $"LPT{number}" })],
        StringComparer.OrdinalIgnoreCase);

    /// <summary>Geçersiz karakterleri çıkarır; Türkçe harfler kalır.</summary>
    public static string Clean(string name, string fallback = "Mulip")
    {
        var cleaned = new StringBuilder();
        foreach (var rune in name.Normalize().EnumerateRunes())
        {
            var isInvalid = Rune.IsControl(rune) || rune == Rune.ReplacementChar || (rune.IsAscii && Invalid.Contains((char)rune.Value));
            if (cleaned.Length + rune.Utf16SequenceLength > MaxLength)
            {
                break;
            }

            cleaned.Append(isInvalid ? " " : rune.ToString());
        }

        var result = string.Join(' ', cleaned.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)).Trim('.', ' ');
        return result.Length == 0 ? fallback : Reserved.Contains(result.Split('.')[0]) ? $"{result}_" : result;
    }

    /// <summary>Aynı klasörde ikinci kez geçen ada <c>(1)</c>, <c>(2)</c> ekler. Büyük ve küçük harf aynı dosya sayılır.</summary>
    public static string Unique(ISet<string> used, string folder, string name, string extension)
    {
        var path = $"{folder}/{name}{extension}";
        for (var number = 1; !used.Add(path.ToUpperInvariant()); number++)
        {
            path = $"{folder}/{name} ({number}){extension}";
        }

        return path;
    }
}
