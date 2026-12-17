using System.Collections;
using System.Globalization;
using System.Resources;
using Avalonia.Controls;
using Mulip.Core.Library;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

/// <summary>
/// Metinleri <c>Resources/Strings*.resx</c> dosyalarından okur. XAML tarafı metne
/// <c>{DynamicResource Str.Anahtar}</c> ile bağlanır; dil değişince metinler anında yenilenir.
/// </summary>
public sealed class LocalizationService(CultureInfo systemCulture)
{
    public const string ResourcePrefix = "Str.";

    private static readonly ResourceManager Strings =
        new("Mulip.Desktop.Resources.Strings", typeof(LocalizationService).Assembly);

    private readonly ResourceDictionary _resources = new();
    private Dictionary<string, string> _texts = [];
    private UiLanguage? _language;

    public UiLanguage Language => _language ?? SystemLanguage;

    /// <summary>Gün ve ay adları arayüz diliyle aynı olsun diye: sistem başka dildeyse seçili dilin kültürü.</summary>
    public CultureInfo Culture => CultureInfo.CurrentCulture.TwoLetterISOLanguageName == (Language == UiLanguage.Turkish ? "tr" : "en")
        ? CultureInfo.CurrentCulture
        : CultureInfo.GetCultureInfo(Language == UiLanguage.Turkish ? "tr-TR" : "en-GB");

    public event EventHandler? LanguageChanged;

    private UiLanguage SystemLanguage { get; } =
        systemCulture.TwoLetterISOLanguageName == "tr" ? UiLanguage.Turkish : UiLanguage.English;

    public string this[string key] => _texts[key];

    public string Format(string key, params object[] arguments) =>
        string.Format(Culture, _texts[key], arguments);

    /// <summary>Sanatçının ekranda görünecek adı; korumalı profil seçili dilde yazılır.</summary>
    public string NameOf(Artist artist) => artist.Id == Artist.Unknown.Id ? _texts["Artist_Unknown"] : artist.Name;

    /// <summary>İngilizce karşılığı girilmemiş tür, İngilizce arayüzde de Türkçe gösterilir.</summary>
    public string NameOf(Genre genre) => Language == UiLanguage.English ? genre.EnglishName ?? genre.Name : genre.Name;

    /// <summary>Okunabilir süre: "2 sa 5 dk", "45 dk", "30 sn".</summary>
    public string Duration(TimeSpan time)
    {
        var minutes = (long)Math.Round(time.TotalMinutes);
        return time.TotalSeconds < 60 ? Format("Time_Seconds", (int)time.TotalSeconds)
            : minutes < 60 ? Format("Time_Minutes", minutes)
            : minutes % 60 == 0 ? Format("Time_Hours", minutes / 60)
            : Format("Time_HoursMinutes", minutes / 60, minutes % 60);
    }

    /// <summary>Saat gibi süre: 3:05 veya 1:02:03.</summary>
    public string Clock(TimeSpan time) => time.TotalHours >= 1 ? $"{(int)time.TotalHours}:{time:mm\\:ss}" : $"{time:m\\:ss}";

    public void AttachTo(Avalonia.Application application)
    {
        if (!application.Resources.MergedDictionaries.Contains(_resources))
        {
            application.Resources.MergedDictionaries.Add(_resources);
        }
    }

    /// <param name="preferred">Boşsa işletim sisteminin dili kullanılır.</param>
    public void Apply(UiLanguage? preferred)
    {
        var language = preferred ?? SystemLanguage;
        if (_language == language)
        {
            return;
        }

        _language = language;
        _texts = ReadTexts(language);
        foreach (var (key, text) in _texts)
        {
            _resources[ResourcePrefix + key] = text;
        }

        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    public static Dictionary<string, string> ReadTexts(UiLanguage language)
    {
        // Türkçe ana (neutral) kaynaktır; İngilizce ayrı uydu derlemesinden gelir.
        var culture = language == UiLanguage.English ? CultureInfo.GetCultureInfo("en") : CultureInfo.InvariantCulture;
        var set = Strings.GetResourceSet(culture, createIfNotExists: true, tryParents: false)
            ?? throw new MissingManifestResourceException($"Dil kaynağı bulunamadı: {language}");

        return set.Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => ShortcutText.For((string)entry.Value!));
    }
}
