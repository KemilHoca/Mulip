using System.Collections.Concurrent;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

public sealed record Country(string Code, string Name);

/// <summary>
/// ISO 3166-1 ülkelerinin Türkçe ve İngilizce adları. .NET adı seçilen dilde vermediği için liste uygulamayla gelir;
/// kaynağı Unicode CLDR'dir (<c>tools/country-names/Generate.cs</c>).
/// </summary>
public static class CountryNames
{
    private static readonly ConcurrentDictionary<UiLanguage, IReadOnlyList<Country>> Cache = [];

    /// <summary>Seçili dilde ada göre sıralı.</summary>
    public static IReadOnlyList<Country> All(UiLanguage language) => Cache.GetOrAdd(language, Load);

    /// <returns>Ülkenin adı; kod tanınmıyorsa kodun kendisi.</returns>
    public static string NameOf(string code, UiLanguage language) =>
        All(language).FirstOrDefault(country => country.Code == code)?.Name ?? code;

    private static IReadOnlyList<Country> Load(UiLanguage language)
    {
        using var reader = new StreamReader(
            typeof(CountryNames).Assembly.GetManifestResourceStream("Countries.tsv")
            ?? throw new FileNotFoundException("Ülke listesi bulunamadı."));
        var countries = new List<Country>();
        while (reader.ReadLine() is { } line)
        {
            var parts = line.Split('\t');
            countries.Add(new Country(parts[0], language == UiLanguage.Turkish ? parts[1] : parts[2]));
        }

        var culture = System.Globalization.CultureInfo.GetCultureInfo(language == UiLanguage.Turkish ? "tr-TR" : "en-US");
        return [.. countries.OrderBy(country => country.Name, StringComparer.Create(culture, ignoreCase: true))];
    }
}
