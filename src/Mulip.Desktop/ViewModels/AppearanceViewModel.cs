using System.Runtime.CompilerServices;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public sealed record AccentSwatch(string Color, string Name, IBrush Brush, IBrush Mark)
{
    /// <summary>Hazır vurgu renkleri; Ayarlar'da ve açılış ekranında aynı liste kullanılır.</summary>
    public static IReadOnlyList<AccentSwatch> Presets(LocalizationService localization) =>
    [
        .. AccentColors.Presets.Select(preset =>
        {
            var color = Avalonia.Media.Color.Parse(preset.Color);
            return new AccentSwatch(
                preset.Color, localization[$"Accent_{preset.Name}"], new SolidColorBrush(color),
                new SolidColorBrush(AccentPalette.For(color, isDark: true, []).OnAccent));
        }),
    ];

    // Fırçalar her okumada yeniden üretilir; seçim renkle eşleşir.
    public bool Equals(AccentSwatch? other) => other is not null && (Color, Name) == (other.Color, other.Name);

    public override int GetHashCode() => HashCode.Combine(Color, Name);
}

/// <summary>Ayarlar'daki görünüm seçenekleri. Her değişiklik hemen uygulanır.</summary>
public sealed partial class AppearanceViewModel : ObservableObject, IDisposable
{
    /// <summary>Kaydırıcı sürüklenirken her adım ayrı ayrı kaydedilmesin.</summary>
    private readonly DispatcherTimer _apply = new() { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly PreferencesService _preferences;
    private readonly LocalizationService _localization;
    private string _shownAccent;
    private double _hue;
    private double _saturation;
    private double _lightness;

    public AppearanceViewModel(PreferencesService preferences, LocalizationService localization)
    {
        (_preferences, _localization) = (preferences, localization);
        _shownAccent = preferences.Current.Accent;
        ReadSliders();
        _apply.Tick += (_, _) =>
        {
            _apply.Stop();
            SetAccent(ToHex(SliderColor));
        };
        _localization.LanguageChanged += OnLanguageChanged;
        _preferences.Changed += OnPreferencesChanged;
    }

    public void Dispose()
    {
        _apply.Stop();
        _localization.LanguageChanged -= OnLanguageChanged;
        _preferences.Changed -= OnPreferencesChanged;
    }

    public IReadOnlyList<AccentSwatch> Swatches => AccentSwatch.Presets(_localization);

    /// <summary>Özel renk seçiliyse boştur.</summary>
    public AccentSwatch? Swatch
    {
        get => Swatches.FirstOrDefault(swatch => swatch.Color == Accent);
        set
        {
            if (value is not null && value.Color != Accent)
            {
                SetAccent(value.Color);
                ReadSliders();
            }
        }
    }

    public string Accent => _preferences.Current.Accent;

    public bool IsDefaultAccent => Accent == AccentColors.Default;

    public IBrush Preview => new SolidColorBrush(_apply.IsEnabled ? SliderColor : Color.Parse(Accent));

    /// <summary>Renk kodu; yazım yanlışsa yanında açıklaması görünür ve renk değişmez.</summary>
    [ObservableProperty]
    public partial string CodeText { get; set; } = "";

    [ObservableProperty]
    public partial string? CodeError { get; private set; }

    public double Hue
    {
        get => _hue;
        set => Slide(ref _hue, value);
    }

    public double Saturation
    {
        get => _saturation;
        set => Slide(ref _saturation, value);
    }

    public double Lightness
    {
        get => _lightness;
        set => Slide(ref _lightness, value);
    }

    /// <summary>Renk teması: zeminler vurgu rengine çalar; kapalıyken koyu tema simsiyahtır.</summary>
    public bool TintsSurfaces
    {
        get => _preferences.Current.TintsSurfaces;
        set
        {
            if (value != TintsSurfaces)
            {
                _ = _preferences.UpdateAsync(current => current with { TintsSurfaces = value });
                OnPropertyChanged();
            }
        }
    }

    public IReadOnlyList<Choice<InterfaceScale>> Scales => ChoicesOf<InterfaceScale>("Scale");

    public Choice<InterfaceScale>? Scale
    {
        get => Scales.First(choice => choice.Value == _preferences.Current.Scale);
        set => Set(value, current => current.Scale, (current, next) => current with { Scale = next });
    }

    public IReadOnlyList<Choice<InterfaceDensity>> Densities => ChoicesOf<InterfaceDensity>("Density");

    public Choice<InterfaceDensity>? Density
    {
        get => Densities.First(choice => choice.Value == _preferences.Current.Density);
        set => Set(value, current => current.Density, (current, next) => current with { Density = next });
    }

    public IReadOnlyList<Choice<TextSize>> TextSizes => ChoicesOf<TextSize>("TextSize");

    public Choice<TextSize>? TextSize
    {
        get => TextSizes.First(choice => choice.Value == _preferences.Current.TextSize);
        set => Set(value, current => current.TextSize, (current, next) => current with { TextSize = next });
    }

    public IReadOnlyList<Choice<HighContrastMode>> Contrasts => ChoicesOf<HighContrastMode>("Contrast");

    public Choice<HighContrastMode>? Contrast
    {
        get => Contrasts.First(choice => choice.Value == _preferences.Current.HighContrast);
        set => Set(value, current => current.HighContrast, (current, next) => current with { HighContrast = next });
    }

    [RelayCommand]
    private void ResetAccent()
    {
        SetAccent(AccentColors.Default);
        ReadSliders();
    }

    private Color SliderColor => new HslColor(1, _hue, _saturation / 100, _lightness / 100).ToRgb();

    partial void OnCodeTextChanged(string value)
    {
        if (AccentColors.Normalize(value) is { } color)
        {
            CodeError = null;
            if (color != Accent && !_apply.IsEnabled)
            {
                SetAccent(color);
                ReadSliders(keepsCode: true);
            }
        }
        else
        {
            CodeError = _localization["Accent_InvalidCode"];
        }
    }

    private void Slide(ref double field, double value, [CallerMemberName] string name = "")
    {
        if (Math.Abs(field - value) < 0.01)
        {
            return;
        }

        field = value;
        OnPropertyChanged(name);
        _apply.Stop();
        _apply.Start();
        OnPropertyChanged(nameof(Preview));
    }

    private void SetAccent(string color)
    {
        _shownAccent = color;
        _ = _preferences.UpdateAsync(current => current with { Accent = color });
        RefreshAccent();
        if (AccentColors.Normalize(CodeText) != color)
        {
            CodeText = color;
        }
    }

    private void ReadSliders(bool keepsCode = false)
    {
        var color = Color.Parse(Accent).ToHsl();
        (_hue, _saturation, _lightness) = (color.H, color.S * 100, color.L * 100);
        if (!keepsCode)
        {
            CodeText = Accent;
        }

        OnPropertyChanged(nameof(Hue));
        OnPropertyChanged(nameof(Saturation));
        OnPropertyChanged(nameof(Lightness));
    }

    private void RefreshAccent()
    {
        OnPropertyChanged(nameof(Accent));
        OnPropertyChanged(nameof(Swatch));
        OnPropertyChanged(nameof(IsDefaultAccent));
        OnPropertyChanged(nameof(Preview));
    }

    private IReadOnlyList<Choice<T>> ChoicesOf<T>(string prefix)
        where T : struct, Enum =>
        [.. Enum.GetValues<T>().Select(value => new Choice<T>(value, _localization[$"{prefix}_{value}"]))];

    private void Set<T>(
        Choice<T>? choice, Func<AppPreferences, T> read, Func<AppPreferences, T, AppPreferences> write, [CallerMemberName] string name = "")
    {
        if (choice is not null && !Equals(choice.Value, read(_preferences.Current)))
        {
            _ = _preferences.UpdateAsync(current => write(current, choice.Value));
            OnPropertyChanged(name);
        }
    }

    private static string ToHex(Color color) => $"#{color.R:X2}{color.G:X2}{color.B:X2}";

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_shownAccent != Accent)
        {
            _shownAccent = Accent;
            ReadSliders();
            RefreshAccent();
        }
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
