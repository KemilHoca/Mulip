using System.Globalization;
using System.Text;

namespace Mulip.Application.Library;

/// <summary>Aramayı büyük/küçük harf ve Türkçe karakter farkına duyarsız yapar: <c>sarki</c> → <c>Şarkı</c>.</summary>
public static class SearchText
{
    public static string Fold(string text)
    {
        var folded = new StringBuilder(text.Length);
        foreach (var character in text.Trim().Normalize(NormalizationForm.FormD))
        {
            // FormD, "ş" harfini "s" ve işaretine ayırır; işaret atılır. "ı" ayrışmadığı için elle eşlenir.
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                folded.Append(character == 'ı' ? 'i' : char.ToLowerInvariant(character));
            }
        }

        return folded.ToString();
    }
}
