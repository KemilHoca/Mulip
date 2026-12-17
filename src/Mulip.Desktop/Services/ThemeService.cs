using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Styling;
using Mulip.Core.Preferences;

namespace Mulip.Desktop.Services;

/// <summary>
/// Görünüm tercihlerini uygular. Varsayılan değerler <c>Styles/Tokens.axaml</c> dosyasındadır; burada yalnız onlardan farklı
/// olanlar ayrı bir kaynak sözlüğüne yazılır. Ekranlar değişkenlere bağlı olduğu için yeniden başlatma gerekmez.
/// </summary>
public sealed class ThemeService
{
    /// <summary>Yazı boyutu ayarıyla birlikte değişen değişkenler ve standart değerleri.</summary>
    private static readonly string[] FontSizes =
    [
        "FontSize.Display", "FontSize.H1", "FontSize.H2", "FontSize.Subtitle", "FontSize.H3", "FontSize.Body", "FontSize.Caption",
        "FontSize.Badge", "FontSize.Lyric", "FontSize.LyricNear", "FontSize.LyricActive", "FontSize.LyricLarge",
        "FontSize.LyricLargeNear", "FontSize.LyricLargeActive",
    ];

    private Overrides? _overrides;
    private AppPreferences _current = AppPreferences.Default;
    private object? _applied;
    private Avalonia.Application? _application;

    /// <summary>İşletim sistemi yüksek kontrast istiyor; testler değiştirebilsin diye ayrı tutulur.</summary>
    public Func<bool> SystemWantsHighContrast { get; set; } = () =>
        Avalonia.Application.Current?.PlatformSettings?.GetColorValues().ContrastPreference == ColorContrastPreference.High;

    public static double ScaleOf(InterfaceScale scale) => scale switch
    {
        InterfaceScale.Small => 0.9,
        InterfaceScale.Large => 1.2,
        _ => 1,
    };

    public static double FactorOf(TextSize size) => size switch
    {
        TextSize.Small => 0.9,
        TextSize.Large => 1.15,
        TextSize.ExtraLarge => 1.3,
        _ => 1,
    };

    public void Apply(Avalonia.Application application, AppPreferences preferences)
    {
        if (_application != application)
        {
            _application = application;
            if (application.PlatformSettings is { } settings)
            {
                settings.ColorValuesChanged += (_, _) => Apply(application, _current);
            }
        }

        _current = preferences;
        application.RequestedThemeVariant = preferences.Theme switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.System => ThemeVariant.Default,
            _ => ThemeVariant.Dark,
        };

        var isHighContrast = preferences.HighContrast == HighContrastMode.On
            || (preferences.HighContrast == HighContrastMode.System && SystemWantsHighContrast());
        var look = (preferences.Accent, preferences.Scale, preferences.Density, preferences.TextSize, isHighContrast);
        if (look.Equals(_applied) && _overrides is not null && application.Resources.MergedDictionaries.Contains(_overrides))
        {
            return;
        }

        _applied = look;
        var resources = new Overrides();
        AddColors(resources, preferences.Accent, isHighContrast);
        AddSizes(application, resources, preferences);
        var dictionaries = application.Resources.MergedDictionaries;
        if (dictionaries.OfType<Overrides>().FirstOrDefault() is { } previous)
        {
            dictionaries[dictionaries.IndexOf(previous)] = resources;
        }
        else
        {
            dictionaries.Add(resources);
        }

        _overrides = resources;
    }

    private sealed class Overrides : ResourceDictionary;

    private static void AddColors(ResourceDictionary resources, string accent, bool isHighContrast)
    {
        if (accent == AccentColors.Default && !isHighContrast)
        {
            return;
        }

        foreach (var isDark in (bool[])[true, false])
        {
            var surfaces = SurfacesOf(isDark, isHighContrast);
            var shades = AccentPalette.For(Color.Parse(accent), isDark, [.. surfaces.Values], isHighContrast ? 7 : 4.5);
            var variant = new ResourceDictionary
            {
                ["Brush.Accent"] = new SolidColorBrush(shades.Accent),
                ["Brush.AccentHover"] = new SolidColorBrush(shades.Hover),
                ["Brush.AccentText"] = new SolidColorBrush(shades.Text),
                ["Brush.OnAccent"] = new SolidColorBrush(shades.OnAccent),
                ["SystemAccentColor"] = shades.Accent,
                ["SystemAccentColorLight1"] = AccentPalette.Mix(shades.Accent, Colors.White, 0.12),
                ["SystemAccentColorLight2"] = AccentPalette.Mix(shades.Accent, Colors.White, 0.3),
                ["SystemAccentColorLight3"] = AccentPalette.Mix(shades.Accent, Colors.White, 0.5),
                ["SystemAccentColorDark1"] = AccentPalette.Mix(shades.Accent, Colors.Black, 0.15),
                ["SystemAccentColorDark2"] = AccentPalette.Mix(shades.Accent, Colors.Black, 0.28),
                ["SystemAccentColorDark3"] = AccentPalette.Mix(shades.Accent, Colors.Black, 0.45),
            };
            if (isHighContrast)
            {
                AddHighContrast(variant, surfaces, isDark);
            }

            resources.ThemeDictionaries[isDark ? ThemeVariant.Dark : ThemeVariant.Light] = variant;
        }

        if (isHighContrast)
        {
            resources["Border.Outline"] = new Thickness(1);
        }
    }

    /// <summary>Vurgu renginin üzerinde yazı olarak göründüğü zeminler.</summary>
    public static IReadOnlyDictionary<string, Color> SurfacesOf(bool isDark, bool isHighContrast) =>
        (isHighContrast, isDark) switch
        {
            (true, true) => Surfaces("#000000", "#000000", "#262626"),
            (true, false) => Surfaces("#FFFFFF", "#FFFFFF", "#E2E2E2"),
            (false, true) => Surfaces("#111827", "#182132", "#232E42"),
            _ => Surfaces("#F3F4F6", "#FFFFFF", "#E8EBF0"),
        };

    private static Dictionary<string, Color> Surfaces(string background, string surface, string hover) => new()
    {
        ["Brush.Background"] = Color.Parse(background),
        ["Brush.Surface"] = Color.Parse(surface),
        ["Brush.SurfaceHover"] = Color.Parse(hover),
    };

    private static void AddHighContrast(ResourceDictionary variant, IReadOnlyDictionary<string, Color> surfaces, bool isDark)
    {
        foreach (var (key, color) in surfaces)
        {
            variant[key] = new SolidColorBrush(color);
        }

        var (text, muted) = isDark ? ("#FFFFFF", "#E8E8E8") : ("#000000", "#1F1F1F");
        Set(text, "Brush.Text", "Brush.Border");
        Set(muted, "Brush.TextMuted", "TabItemHeaderForegroundUnselected", "TabStripItemForegroundUnselected", "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused");
        Set(isDark ? "#1C1C1C" : "#F0F0F0", "Brush.Button");
        Set(isDark ? "#3A3A3A" : "#D0D0D0", "Brush.ButtonHover", "ExpanderHeaderBackgroundPointerOver", "ExpanderHeaderBackgroundPressed");
        Set(isDark ? "#FFD166" : "#5C3B00", "Brush.Warning");
        Set(isDark ? "#FFC2C2" : "#7A0000", "Brush.Error");
        Set(isDark ? "#E6000000" : "#CC000000", "Brush.Scrim");

        void Set(string color, params string[] keys)
        {
            foreach (var key in keys)
            {
                variant[key] = new SolidColorBrush(Color.Parse(color));
            }
        }
    }

    private static void AddSizes(Avalonia.Application application, ResourceDictionary resources, AppPreferences preferences)
    {
        var text = FactorOf(preferences.TextSize);
        var scale = ScaleOf(preferences.Scale);
        if (text != 1)
        {
            foreach (var key in FontSizes)
            {
                resources[key] = Math.Round(StandardOf(application, key) * text, 1);
            }
        }

        // Fluent denetimleri (metin kutusu, liste, ipucu) yazı boyutunu bu adlarla okur.
        resources["ControlContentThemeFontSize"] = Math.Round(14 * text, 1);

        // Açılır menüler pencerenin dışında çizilir; ölçek onlara yazı boyutu olarak yansır.
        resources["FontSize.Popup"] = Math.Round(14 * text * scale, 1);
        resources["ToolTipContentThemeFontSize"] = Math.Round(12 * text * scale, 1);
        if (scale != 1)
        {
            resources["Interface.Scale"] = new ScaleTransform(scale, scale);
            resources["Window.MinWidth"] = 640 * scale;
            resources["Window.MinHeight"] = 520 * scale;
        }

        var (control, navigation, artwork, compact, card, small, medium, large, panel) = preferences.Density switch
        {
            InterfaceDensity.Comfortable => (46, 40, 44, 36, 112, 10, 14, 28, 24),
            InterfaceDensity.Compact => (34, 30, 28, 25, 92, 6, 9, 16, 14),
            _ => (40, 34, 36, 30, 104, 8, 12, 24, 20),
        };
        resources["Density.ControlHeight"] = (double)control;
        resources["Density.RowArtwork"] = (double)artwork;

        // Büyük yazı, alçak satıra sığmaz.
        resources["Density.NavigationHeight"] = Math.Max(navigation, Math.Ceiling(14 * text * 1.6));
        resources["Density.CompactRow"] = Math.Max(compact, Math.Ceiling(14 * text * 1.6));
        resources["Tile.CardHeight"] = card + Math.Max(0, (text - 1) * 60);
        resources["Tile.SongHeight"] = 212 + Math.Max(0, (text - 1) * 90);
        resources["Space.S"] = (double)small;
        resources["Space.M"] = (double)medium;
        resources["Space.L"] = (double)large;
        resources["Padding.Panel"] = new Thickness(panel);
    }

    /// <summary>Değişkenin Tokens.axaml içindeki değeri; önceki ayarın yazdığı değer değil.</summary>
    private static double StandardOf(Avalonia.Application application, string key) =>
        application.Resources.MergedDictionaries[0].TryGetResource(key, null, out var value) ? (double)value! : 14;
}
