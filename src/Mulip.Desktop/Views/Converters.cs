using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

namespace Mulip.Desktop.Views;

/// <summary>Bir RadioButton'ı enum değerine bağlar: değer parametreye eşitse seçilidir.</summary>
public sealed class EnumEqualsConverter : IValueConverter
{
    public static readonly EnumEqualsConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Equals(value, parameter);

    // Seçimi kalkan düğme değer yazmaz; yalnız seçilen düğme yazar.
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : BindingOperations.DoNothing;
}

public static class Converters
{
    public static readonly IMultiValueConverter AreEqual =
        new FuncMultiValueConverter<object?, bool>(values => values.Distinct().Count() == 1);

    /// <summary>Yeri korunarak gizlenen simge.</summary>
    public static readonly IValueConverter VisibleOpacity = new FuncValueConverter<bool, double>(isVisible => isVisible ? 1 : 0);

    /// <summary>Çöp öğesinin türü, seçili dilde.</summary>
    public static readonly IValueConverter TrashKindName = new FuncValueConverter<TrashKind, string?>(kind =>
        Avalonia.Application.Current?.FindResource($"{LocalizationService.ResourcePrefix}Trash_Kind{kind}") as string);

    public static readonly IValueConverter QuickActionIcon = new FuncValueConverter<QuickAction, Geometry?>(action => Icon(action switch
    {
        QuickAction.RandomSong => "Random",
        QuickAction.Continue => "Play",
        QuickAction.PlayFavorites => "Heart",
        QuickAction.Shuffle => "Shuffle",
        QuickAction.SmartMix => "Mix",
        _ => "Playlists",
    }));

    /// <summary>Sayfanın simgesini <c>Tokens.axaml</c> içindeki <c>Icon.SayfaAdı</c> kaydından bulur.</summary>
    public static readonly IValueConverter PageIcon = new FuncValueConverter<AppPage, Geometry?>(page =>
        Icon($"{page}"));

    private static Geometry? Icon(string name) => Avalonia.Application.Current?.FindResource($"Icon.{name}") as Geometry;
}
