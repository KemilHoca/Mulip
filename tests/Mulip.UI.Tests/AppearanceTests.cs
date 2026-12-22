using Avalonia;
using Avalonia.Media;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Ekran açmadan denenebilen görünüm kuralları: kontrast ve pencere yeri.</summary>
public sealed class AppearanceTests
{
    public static TheoryData<string> Colors =>
        [.. AccentColors.Presets.Select(preset => preset.Color), "#000000", "#FFFFFF", "#111827", "#FFFF00", "#0000FF", "#7F7F7F"];

    [Theory]
    [MemberData(nameof(Colors))]
    public void Every_accent_stays_readable_in_every_theme(string accent)
    {
        foreach (var (isDark, isHighContrast, tints) in
            from isDark in (bool[])[true, false]
            from isHighContrast in (bool[])[true, false]
            from tints in (bool[])[true, false]
            select (isDark, isHighContrast, tints))
        {
            {
                var surfaces = ThemeService.SurfacesOf(isDark, isHighContrast, accent, tints).Values.ToList();
                var needed = isHighContrast ? 7 : 4.5;
                var shades = AccentPalette.For(Color.Parse(accent), isDark, surfaces, needed);

                Assert.All(surfaces, surface => Assert.True(LyricsTone.Contrast(shades.Text, surface) >= needed, $"{accent} yazı {shades.Text}"));
                Assert.True(LyricsTone.Contrast(shades.OnAccent, shades.Accent) >= 4.5, $"{accent} düğme {shades}");
                Assert.True(LyricsTone.Contrast(shades.OnAccent, shades.Hover) >= 4.5, $"{accent} üzerine gelince {shades}");
                Assert.All(surfaces, surface => Assert.True(LyricsTone.Contrast(shades.Accent, surface) >= 2.4, $"{accent} zemin {shades.Accent}"));
            }
        }
    }

    [Theory]
    [InlineData("00a878", "#00A878")]
    [InlineData(" #12Ab34 ", "#12AB34")]
    [InlineData("#12345", null)]
    [InlineData("kırmızı", null)]
    [InlineData(null, null)]
    public void Colour_codes_are_normalized(string? text, string? expected) => Assert.Equal(expected, AccentColors.Normalize(text));

    private static readonly ScreenArea Main = new(new PixelRect(0, 0, 1920, 1040), 1, IsPrimary: true);
    private static readonly ScreenArea Second = new(new PixelRect(1920, 0, 2560, 1400), 1.25, IsPrimary: false);

    [Fact]
    public void Window_returns_to_its_own_screen()
    {
        var placement = new WindowPlacement(2200, 100, 1200, 800, IsMaximized: true);
        Assert.Equal(placement, placement.FitTo([Main, Second]));
    }

    [Fact]
    public void Window_of_a_missing_screen_opens_centred_on_the_primary_one()
    {
        var fitted = new WindowPlacement(2200, 100, 1200, 800, IsMaximized: true).FitTo([Main]);
        Assert.Equal(new WindowPlacement(360, 120, 1200, 800, IsMaximized: true), fitted);
    }

    [Theory]
    [InlineData(-5000, 10)]
    [InlineData(1900, 10)]
    [InlineData(100, 1030)]
    [InlineData(100, -300)]
    public void Window_whose_title_cannot_be_reached_is_moved_back(int x, int y)
    {
        var fitted = new WindowPlacement(x, y, 1000, 700, IsMaximized: false).FitTo([Main]);
        Assert.Equal((460, 170), (fitted.X, fitted.Y));
    }

    [Fact]
    public void Maximized_size_saved_as_normal_opens_maximized_with_a_usable_normal_size()
    {
        var screen = new ScreenArea(new PixelRect(0, 0, 2560, 1368), 1.5, IsPrimary: true);
        var fitted = new WindowPlacement(-11, -11, 2560 / 1.5, 912, IsMaximized: false).FitTo([screen]);
        Assert.True(fitted.IsMaximized);
        Assert.True(fitted is { X: > 0, Y: > 0, Width: <= 1240, Height: <= 780 }, $"{fitted}");
    }

    [Fact]
    public void Window_larger_than_the_screen_is_shrunk()
    {
        var small = new ScreenArea(new PixelRect(0, 0, 1366, 728), 1.5, IsPrimary: true);
        var fitted = new WindowPlacement(0, 0, 1800, 1200, IsMaximized: false).FitTo([small]);
        Assert.True(fitted.Width * 1.5 <= 1366 && fitted.Height * 1.5 <= 728, $"{fitted}");
    }
}
