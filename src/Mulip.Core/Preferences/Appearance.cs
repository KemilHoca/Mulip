namespace Mulip.Core.Preferences;

/// <summary>Bütün arayüzün büyüklüğü.</summary>
public enum InterfaceScale
{
    Small,
    Normal,
    Large,
}

/// <summary>Satırların ve denetimlerin sıklığı.</summary>
public enum InterfaceDensity
{
    Comfortable,
    Standard,
    Compact,
}

/// <summary>Yalnız yazıların büyüklüğü; ölçekten bağımsızdır.</summary>
public enum TextSize
{
    Small,
    Normal,
    Large,
    ExtraLarge,
}

public enum HighContrastMode
{
    /// <summary>İşletim sisteminin yüksek kontrast ayarını izler.</summary>
    System,
    On,
    Off,
}

/// <summary>Vurgu renginin kuralları. Renk <c>#RRGGBB</c> metni olarak saklanır.</summary>
public static class AccentColors
{
    public const string Default = "#00A878";

    /// <summary>Hazır renkler; adları arayüz metinlerindedir.</summary>
    public static IReadOnlyList<(string Name, string Color)> Presets { get; } =
    [
        ("Jade", Default),
        ("Blue", "#338CED"),
        ("Purple", "#8B6CF0"),
        ("Pink", "#E0559A"),
        ("Red", "#E5484D"),
        ("Orange", "#F47230"),
        ("Gold", "#D9A300"),
        ("Grey", "#8A94A6"),
    ];

    /// <summary>Kullanıcının kaydedebileceği en çok renk.</summary>
    public const int MaxSaved = 12;

    /// <summary>Kaydedilen renkler: hazır renkler ve aynı renk ikinci kez alınmaz, sınırdan sonrası atılır.</summary>
    public static IReadOnlyList<string> NormalizeSaved(IEnumerable<string>? colors) =>
        [.. (colors ?? []).Select(Normalize).OfType<string>().Where(color => Presets.All(preset => preset.Color != color)).Distinct().Take(MaxSaved)];

    /// <returns>Büyük harfli <c>#RRGGBB</c>; metin bir renk değilse <c>null</c>.</returns>
    public static string? Normalize(string? text)
    {
        var digits = text?.Trim().TrimStart('#') ?? "";
        return digits.Length == 6 && digits.All(char.IsAsciiHexDigit) ? $"#{digits.ToUpperInvariant()}" : null;
    }
}
