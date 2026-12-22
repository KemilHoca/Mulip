using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Markup.Xaml.Styling;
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
        "FontSize.Badge", "FontSize.Lyric", "FontSize.LyricLarge",
    ];

    /// <summary>Fluent denetimlerinin vurgu renkli fırçaları; kaydırıcı oynarken bunlar da rengi hemen izler.</summary>
    private static readonly string[] FluentAccents =
    [
        "SliderThumbBackground", "SliderThumbBackgroundPointerOver", "SliderThumbBackgroundPressed",
        "SliderTrackValueFill", "SliderTrackValueFillPointerOver", "SliderTrackValueFillPressed",
        "CheckBoxCheckBackgroundFillChecked", "CheckBoxCheckBackgroundStrokeChecked",
        "RadioButtonOuterEllipseCheckedFill", "RadioButtonOuterEllipseCheckedStroke",
        "TabItemHeaderSelectedPipeFill", "TextControlBorderBrushFocused", "SystemControlHighlightAccentBrush",
    ];

    /// <summary>Ekrandaki renk bir ön izleme; kayıtlı renk uygulanınca biter.</summary>
    private bool _isPreviewing;

    private Overrides? _overrides;
    private AppPreferences _current = AppPreferences.Default;
    private object? _applied;
    private Avalonia.Application? _application;

    /// <summary>Menülerin belirme animasyonu; yalnız hareket azaltma kapalıyken uygulamaya eklenir.</summary>
    private readonly StyleInclude _motion = new(new Uri("avares://Mulip.Desktop/"))
    {
        Source = new Uri("avares://Mulip.Desktop/Styles/Motion.axaml"),
    };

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

        var isNewAccent = _current.Accent != preferences.Accent;
        _current = preferences;
        if (isNewAccent)
        {
            AccentChanged?.Invoke(this, EventArgs.Empty);
        }

        application.RequestedThemeVariant = preferences.Theme switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.System => ThemeVariant.Default,
            _ => ThemeVariant.Dark,
        };

        // Başka bir ThemeService örneği (ör. testlerde) eklemiş olabilir; dosya adresinden tanınır, tek kopya kalır.
        var added = application.Styles.OfType<StyleInclude>().Where(style => style.Source == _motion.Source).ToList();
        foreach (var extra in preferences.ReduceMotion ? added : added.Skip(1))
        {
            application.Styles.Remove(extra);
        }

        if (!preferences.ReduceMotion && added.Count == 0)
        {
            application.Styles.Add(_motion);
        }

        ApplyLook(application, preferences);
    }

    /// <summary>
    /// Renk kaydırıcısı oynarken rengi hemen gösterir. Kaynakları değiştirmek bütün ekranı yeniden hesaplattığı için (kaydırıcı
    /// takılır) burada yalnız kullanılan fırçaların rengi değişir. Kaydetmez; pencere simgesi kaydırıcı durunca değişir.
    /// </summary>
    public void PreviewAccent(string accent)
    {
        if (_application is not { } application || _overrides is not { } overrides)
        {
            return;
        }

        _isPreviewing = true;
        var theme = application.ActualThemeVariant;
        var isDark = theme == ThemeVariant.Dark;
        var colors = ColorsOf(accent, isDark, IsHighContrast(_current), _current.TintsSurfaces);
        foreach (var key in isDark ? (ThemeVariant[])[ThemeVariant.Dark] : [ThemeVariant.Light, ThemeVariant.Default])
        {
            var shown = (ResourceDictionary)overrides.ThemeDictionaries[key];
            foreach (var (name, value) in colors)
            {
                Recolor(shown[name], value);
            }
        }

        foreach (var name in FluentAccents)
        {
            if (application.TryGetResource(name, theme, out var brush) && brush is SolidColorBrush solid)
            {
                var shade = name.EndsWith("BackgroundPointerOver", StringComparison.Ordinal) ? "Light1"
                    : name.EndsWith("BackgroundPressed", StringComparison.Ordinal) ? "Dark1" : "";
                solid.SetCurrentValue(SolidColorBrush.ColorProperty, (Color)colors[$"SystemAccentColor{shade}"]!);
            }
        }

        static void Recolor(object? shown, object? wanted)
        {
            if (shown is SolidColorBrush solid && wanted is SolidColorBrush other)
            {
                solid.Color = other.Color;
            }
            else if (shown is GradientBrush gradient && wanted is GradientBrush source)
            {
                for (var i = 0; i < gradient.GradientStops.Count; i++)
                {
                    gradient.GradientStops[i].Color = source.GradientStops[i].Color;
                }
            }
        }
    }

    private bool IsHighContrast(AppPreferences preferences) => preferences.HighContrast == HighContrastMode.On
        || (preferences.HighContrast == HighContrastMode.System && SystemWantsHighContrast());

    private void ApplyLook(Avalonia.Application application, AppPreferences preferences)
    {
        var isHighContrast = IsHighContrast(preferences);
        var look = (preferences.Accent, preferences.Scale, preferences.Density, preferences.TextSize, isHighContrast, preferences.TintsSurfaces,
            preferences.ReduceMotion);
        if (_isPreviewing)
        {
            PreviewAccent(preferences.Accent);
            (_isPreviewing, _applied) = (false, null);
        }

        if (look.Equals(_applied) && _overrides is not null && application.Resources.MergedDictionaries.Contains(_overrides))
        {
            return;
        }

        _applied = look;
        var resources = new Overrides();
        AddColors(resources, preferences.Accent, isHighContrast, preferences.TintsSurfaces);
        AddSizes(application, resources, preferences);

        // Görünüm katmanındaki hareketler (sürükleme, sayfa geçişi) bu değere bakar.
        resources["Motion.Reduced"] = preferences.ReduceMotion;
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

    /// <summary>Seçilen vurgu rengi, <c>#RRGGBB</c>; pencere ve tepsi simgesi bunu izler.</summary>
    public string Accent => _current.Accent;

    public event EventHandler? AccentChanged;

    private sealed class Overrides : ResourceDictionary;

    private static void AddColors(ResourceDictionary resources, string accent, bool isHighContrast, bool tints)
    {
        // Fluent'in kendi fırçaları (kaydırıcı, işaret kutusu, sekme çizgisi) açık temada "Default" adlı bölümden okur; açık temanın
        // renkleri oraya da yazılmazsa bu denetimler yeşil kalır.
        foreach (var (key, isDark) in ((ThemeVariant, bool)[])[(ThemeVariant.Dark, true), (ThemeVariant.Light, false), (ThemeVariant.Default, false)])
        {
            resources.ThemeDictionaries[key] = ColorsOf(accent, isDark, isHighContrast, tints);
        }

        if (isHighContrast)
        {
            resources["Border.Outline"] = new Thickness(1);
        }
    }

    /// <summary>Bir temanın vurgu renginden türeyen bütün renkleri.</summary>
    private static ResourceDictionary ColorsOf(string accent, bool isDark, bool isHighContrast, bool tints)
    {
        var surfaces = SurfacesOf(isDark, isHighContrast, accent, tints);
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
            variant["Brush.Glow"] = Brushes.Transparent;
            variant["Brush.WelcomeGlow"] = Brushes.Transparent;
        }
        else
        {
            AddSurfaces(variant, Color.Parse(accent), isDark, tints);
        }

        return variant;
    }

    /// <summary>Vurgu renginin üzerinde yazı olarak göründüğü zeminler.</summary>
    public static IReadOnlyDictionary<string, Color> SurfacesOf(bool isDark, bool isHighContrast, string accent, bool tints)
    {
        if (isHighContrast)
        {
            return isDark ? Surfaces("#000000", "#000000", "#262626") : Surfaces("#FFFFFF", "#FFFFFF", "#E2E2E2");
        }

        var palette = PaletteOf(Color.Parse(accent), isDark, tints);
        return new Dictionary<string, Color>
        {
            ["Brush.Background"] = palette.Background,
            ["Brush.Surface"] = palette.Surface,
            ["Brush.SurfaceHover"] = palette.Hover,
        };
    }

    private static Dictionary<string, Color> Surfaces(string background, string surface, string hover) => new()
    {
        ["Brush.Background"] = Color.Parse(background),
        ["Brush.Surface"] = Color.Parse(surface),
        ["Brush.SurfaceHover"] = Color.Parse(hover),
    };

    /// <summary>Temanın zemin ve yazı renkleri.</summary>
    private sealed record Palette(
        Color Background, Color Surface, Color Hover, Color Border, Color Button, Color ButtonHover, Color Text, Color Muted);

    /// <summary>
    /// Renk teması açıkken her zemin, nötr bir tonla vurgu renginin karışımıdır; zemin yükseldikçe vurgu payı artar.
    /// Kapalıyken koyu tema simsiyah (Spotify benzeri), açık tema bugünkü gridir (karar: 18.12.2026).
    /// </summary>
    private static Palette PaletteOf(Color accent, bool isDark, bool tints)
    {
        // Koyu temada karışan renk koyulaştırılır: beyaz veya sarı gibi açık bir vurgu zeminleri fazla açmasın.
        var tint = isDark ? AccentPalette.Mix(accent, Colors.Black, 0.4) : accent;
        Color Tint(string neutral, double amount) =>
            tints ? AccentPalette.Mix(Color.Parse(neutral), tint, amount) : Color.Parse(neutral);

        return (isDark, tints) switch
        {
            (true, true) => new(
                Tint("#0C0D0E", 0.10), Tint("#15171A", 0.13), Tint("#1F2226", 0.16), Tint("#2A2E33", 0.20),
                Tint("#272A2F", 0.18), Tint("#30343A", 0.20), Color.Parse("#F3F4F6"), Color.Parse("#A9B2C1")),
            (true, false) => new(
                Color.Parse("#000000"), Color.Parse("#121212"), Color.Parse("#1F1F1F"), Color.Parse("#2A2A2A"),
                Color.Parse("#2A2A2A"), Color.Parse("#333333"), Color.Parse("#FFFFFF"), Color.Parse("#B3B3B3")),
            _ => new(
                Tint("#F3F4F6", 0.06), Tint("#FFFFFF", 0.02), Tint("#ECEEF2", 0.05), Tint("#D6DBE3", 0.10),
                Tint("#E6E9EE", 0.06), Tint("#DDE1E7", 0.06), Color.Parse("#111827"), Color.Parse("#4B5563")),
        };
    }

    /// <summary>Zemin, kenar, düğme ve yazı renklerini ve pencere köşesindeki renk geçişini yazar.</summary>
    private static void AddSurfaces(ResourceDictionary variant, Color accent, bool isDark, bool tints)
    {
        var palette = PaletteOf(accent, isDark, tints);
        Set(palette.Background, "Brush.Background");
        Set(palette.Surface, "Brush.Surface");
        Set(palette.Hover, "Brush.SurfaceHover", "ExpanderHeaderBackgroundPointerOver", "ExpanderHeaderBackgroundPressed");
        Set(palette.Border, "Brush.Border");
        Set(palette.Button, "Brush.Button");
        Set(palette.ButtonHover, "Brush.ButtonHover");
        Set(palette.Text, "Brush.Text");
        Set(palette.Muted, "Brush.TextMuted", "TextControlPlaceholderForeground", "TextControlPlaceholderForegroundPointerOver", "TextControlPlaceholderForegroundFocused");
        variant["SystemRegionColor"] = palette.Background;

        // Sol üst köşeden vurgu rengi, pencerenin ortasına doğru kaybolur.
        variant["Brush.Glow"] = tints
            ? new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0.7, 0.7, RelativeUnit.Relative),
                GradientStops =
                [
                    new GradientStop(Color.FromArgb(isDark ? (byte)0x40 : (byte)0x35, accent.R, accent.G, accent.B), 0),
                    new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1),
                ],
            }
            : Brushes.Transparent;

        // Açılış ekranının üstten gelen ışığı her zaman vurgu rengindedir (özellik turu, 22. madde).
        variant["Brush.WelcomeGlow"] = new RadialGradientBrush
        {
            Center = new RelativePoint(0.5, 0, RelativeUnit.Relative),
            GradientOrigin = new RelativePoint(0.5, 0, RelativeUnit.Relative),
            RadiusX = new RelativeScalar(0.75, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(0.7, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(isDark ? (byte)0x38 : (byte)0x40, accent.R, accent.G, accent.B), 0),
                new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1),
            ],
        };

        void Set(Color color, params string[] keys)
        {
            foreach (var key in keys)
            {
                variant[key] = new SolidColorBrush(color);
            }
        }
    }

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
