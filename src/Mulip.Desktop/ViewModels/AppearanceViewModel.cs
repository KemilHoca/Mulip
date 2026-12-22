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
        .. AccentColors.Presets.Select(preset => Of(preset.Color, localization[$"Accent_{preset.Name}"])),
    ];

    public static AccentSwatch Of(string code, string name)
    {
        var color = Avalonia.Media.Color.Parse(code);
        return new(code, name, new SolidColorBrush(color), new SolidColorBrush(AccentPalette.For(color, isDark: true, []).OnAccent));
    }

    // Fırçalar her okumada yeniden üretilir; seçim renkle eşleşir.
    public bool Equals(AccentSwatch? other) => other is not null && (Color, Name) == (other.Color, other.Name);

    public override int GetHashCode() => HashCode.Combine(Color, Name);
}

/// <summary>Ayarlar'daki görünüm seçenekleri. Her değişiklik hemen uygulanır.</summary>
public sealed partial class AppearanceViewModel : ObservableObject, IDisposable
{
    /// <summary>Kaydırıcı oynarken renk hemen görünür; her adım ayrı ayrı kaydedilmesin diye kayıt, kaydırıcı durunca yapılır.</summary>
    private readonly DispatcherTimer _apply = new() { Interval = TimeSpan.FromMilliseconds(300) };
    private readonly ThemeService _theme;
    private readonly PreferencesService _preferences;

    /// <summary>Açılış ekranının tercihleri: ana renk ve bütün hesaplarda ortak olan kayıtlı renkler buradadır.</summary>
    private readonly PreferencesService _shared;
    private readonly LocalizationService _localization;
    private string _shownAccent;
    private string _shownMain;
    private IReadOnlyList<string> _shownSaved;
    private double _hue;
    private double _saturation;
    private double _lightness;

    public AppearanceViewModel(PreferencesService preferences, WelcomePreferences welcome, LocalizationService localization, ThemeService theme)
    {
        (_preferences, _shared, _localization, _theme) = (preferences, welcome.Service, localization, theme);
        _shownAccent = preferences.Current.Accent;
        _shownMain = _shared.Current.Accent;
        _shownSaved = _shared.Current.SavedAccents;
        ReadSliders();
        _apply.Tick += (_, _) =>
        {
            _apply.Stop();
            SetAccent(ToHex(SliderColor));
        };
        _localization.LanguageChanged += OnLanguageChanged;
        _preferences.Changed += OnPreferencesChanged;
        _shared.Changed += OnSharedChanged;
    }

    public void Dispose()
    {
        _apply.Stop();
        _localization.LanguageChanged -= OnLanguageChanged;
        _preferences.Changed -= OnPreferencesChanged;
        _shared.Changed -= OnSharedChanged;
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

    /// <summary>Kaydedilen özel renkler; bu bilgisayardaki bütün hesaplarda ve açılış ekranında ortaktır. Adları renk kodudur.</summary>
    public IReadOnlyList<AccentSwatch> SavedSwatches => [.. _shared.Current.SavedAccents.Select(color => AccentSwatch.Of(color, color))];

    public bool HasSavedSwatches => _shared.Current.SavedAccents.Count > 0;

    /// <summary>Kullanılan renk kaydedilenlerden biri değilse boştur.</summary>
    public AccentSwatch? SavedSwatch
    {
        get => SavedSwatches.FirstOrDefault(swatch => swatch.Color == Accent);
        set
        {
            if (value is not null && value.Color != Accent)
            {
                SetAccent(value.Color);
                ReadSliders();
            }
        }
    }

    /// <summary>Hazır renklerin dışında bir renk kullanılıyor.</summary>
    public bool IsCustomAccent => Swatch is null;

    /// <summary>Kaydet düğmesinin altındaki açıklama; düğme kapalıysa nedenini söyler.</summary>
    public string SaveNote => _localization[
        IsSavedAccent ? "Accent_AlreadySaved" : _shared.Current.SavedAccents.Count >= AccentColors.MaxSaved ? "Accent_SavedFull" : "Accent_Hint"];

    private bool IsSavedAccent => _shared.Current.SavedAccents.Contains(EditedAccent);

    /// <summary>Kaydırıcı yeni bırakıldıysa daha uygulanmamış olan rengi de sayar.</summary>
    private string EditedAccent => _apply.IsEnabled ? ToHex(SliderColor) : Accent;

    public string Accent => _preferences.Current.Accent;

    public bool IsDefaultAccent => Accent == AccentColors.Default;

    /// <summary>Açılış ekranında seçilen ana renk.</summary>
    public IBrush MainBrush => new SolidColorBrush(Color.Parse(_shared.Current.Accent));

    /// <summary>Ana renk varsayılandan farklıysa ve hesap başka renkteyse tek tuşla alınabilir; varsayılan için ayrı düğme vardır.</summary>
    public bool CanUseMainAccent => _shared.Current.Accent != AccentColors.Default && _shared.Current.Accent != Accent;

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

    [RelayCommand(CanExecute = nameof(CanSaveAccent))]
    private void SaveAccent()
    {
        var color = EditedAccent;
        if (_apply.IsEnabled)
        {
            _apply.Stop();
            SetAccent(color);
        }

        _ = _shared.UpdateAsync(current => current with { SavedAccents = [.. current.SavedAccents, color] });
    }

    private bool CanSaveAccent() => !IsSavedAccent && _shared.Current.SavedAccents.Count < AccentColors.MaxSaved
        && AccentColors.Presets.All(preset => preset.Color != EditedAccent);

    /// <summary>Kaydı siler; renk o an kullanılıyorsa uygulamanın rengi değişmez.</summary>
    [RelayCommand]
    private void DeleteAccent(AccentSwatch? swatch) =>
        _ = _shared.UpdateAsync(current => current with { SavedAccents = [.. current.SavedAccents.Where(color => color != swatch?.Color)] });

    /// <summary>Hesabın rengini açılış ekranında seçilen ana renge çevirir.</summary>
    [RelayCommand]
    private void UseMainAccent()
    {
        SetAccent(_shared.Current.Accent);
        ReadSliders();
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
        _theme.PreviewAccent(ToHex(SliderColor));
        OnPropertyChanged(nameof(Preview));
        RefreshSaved();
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
        RefreshMain();
        OnPropertyChanged(nameof(Preview));
        OnPropertyChanged(nameof(IsCustomAccent));
        OnPropertyChanged(nameof(SavedSwatch));
        RefreshSaved();
    }

    private void RefreshSaved()
    {
        OnPropertyChanged(nameof(SaveNote));
        SaveAccentCommand.NotifyCanExecuteChanged();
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

    private void OnSharedChanged(object? sender, EventArgs e)
    {
        if (!ReferenceEquals(_shownSaved, _shared.Current.SavedAccents))
        {
            _shownSaved = _shared.Current.SavedAccents;
            OnPropertyChanged(nameof(SavedSwatches));
            OnPropertyChanged(nameof(HasSavedSwatches));
            OnPropertyChanged(nameof(SavedSwatch));
            RefreshSaved();
        }

        if (_shownMain != _shared.Current.Accent)
        {
            _shownMain = _shared.Current.Accent;
            RefreshMain();
        }
    }

    private void RefreshMain()
    {
        OnPropertyChanged(nameof(MainBrush));
        OnPropertyChanged(nameof(CanUseMainAccent));
    }

    private void OnLanguageChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}
