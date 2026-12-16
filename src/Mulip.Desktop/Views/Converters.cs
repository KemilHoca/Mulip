using System.Globalization;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Mulip.Desktop.Services;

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

    /// <summary>Sayfanın simgesini <c>Tokens.axaml</c> içindeki <c>Icon.SayfaAdı</c> kaydından bulur.</summary>
    public static readonly IValueConverter PageIcon = new FuncValueConverter<AppPage, Geometry?>(page =>
        Avalonia.Application.Current?.FindResource($"Icon.{page}") as Geometry);
}
