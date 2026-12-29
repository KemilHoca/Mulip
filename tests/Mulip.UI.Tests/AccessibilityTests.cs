using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;

namespace Mulip.UI.Tests;

/// <summary>Ekran okuyucu adları, kontrast, taşma ve klavyeyle gezinme; bütün sayfalarda.</summary>
public sealed class AccessibilityTests
{
    private static readonly AppPage[] Pages =
    [
        AppPage.Home, AppPage.Search, AppPage.Library, AppPage.Artists, AppPage.Albums, AppPage.Playlists, AppPage.Favorites, AppPage.Videos,
        AppPage.Mix, AppPage.Statistics, AppPage.Import, AppPage.Trash, AppPage.Settings, AppPage.Help, AppPage.About,
    ];

    public static TheoryData<bool, string, bool> Looks
    {
        get
        {
            var data = new TheoryData<bool, string, bool>();
            foreach (var isDark in (bool[])[true, false])
            {
                foreach (var accent in AccentColors.Presets.Select(preset => preset.Color).Concat(["#FFFFFF", "#000000", "#FFFF00", "#111827"]))
                {
                    data.Add(isDark, accent, false);
                    data.Add(isDark, accent, true);
                }
            }

            return data;
        }
    }

    /// <summary>Ekran okuyucu adı olmayan düğmeyi yalnız "düğme" diye okur.</summary>
    [AvaloniaFact]
    public async Task Every_control_has_a_name_for_screen_readers()
    {
        using var shell = await ShellFixture.OpenAsync();
        var unnamed = new SortedSet<string>();
        foreach (var page in Pages)
        {
            await ShowAsync(shell, page);
            Collect($"{page}");
        }

        foreach (var (name, open) in DetailPagesOf(shell))
        {
            open();
            shell.Settle();
            Collect(name);
        }

        await ShowAsync(shell, AppPage.Library);
        shell.VisibleTexts();
        shell.Click(shell.Find<ListBox>("SongList").ContainerFromIndex(0)!);
        shell.Click("UpdateSong");
        Collect("Şarkı formu");
        shell.Dialogs.CloseCurrent();

        await shell.Host.CloseAsync();
        shell.Settle();
        Collect("Karşılama");
        shell.Click("CreateAccount");
        shell.Settle();
        Collect("Yeni hesap");
        Assert.Empty(unnamed);

        void Collect(string place)
        {
            foreach (var control in shell.Window.GetVisualDescendants().OfType<Control>().Where(IsInteractive))
            {
                if (string.IsNullOrWhiteSpace(ControlAutomationPeer.CreatePeerForElement(control).GetName()))
                {
                    unnamed.Add($"{place}: {control.GetType().Name} {control.Name ?? control.FindAncestorOfType<UserControl>()?.GetType().Name}");
                }
            }

            // Adı verilmeyen satırda ekran okuyucu, satırın kod karşılığını okur: "SongRow { Id = ..." veya "Mulip.Desktop...".
            foreach (var control in shell.Window.GetVisualDescendants().OfType<Control>())
            {
                if (ControlAutomationPeer.CreatePeerForElement(control).GetName() is { } name
                    && (name.Contains(" { ", StringComparison.Ordinal) || name.StartsWith("Mulip.", StringComparison.Ordinal)))
                {
                    unnamed.Add($"{place}: {control.GetType().Name} {name[..Math.Min(name.Length, 60)]}");
                }
            }
        }
    }

    /// <summary>WCAG AA: yazı 4,5; büyük yazı ve simge 3. Yüksek kontrastta yazı 7.</summary>
    [AvaloniaTheory]
    [MemberData(nameof(Looks))]
    public void Colours_are_readable_in_every_look(bool isDark, string accent, bool isHighContrast)
    {
        var application = Avalonia.Application.Current!;
        var service = new ThemeService { SystemWantsHighContrast = () => false };

        // Renk teması açıkken ve kapalıyken (simsiyah koyu tema) ayrı ayrı denenir.
        try
        {
            foreach (var tints in (bool[])[true, false])
            {
                service.Apply(application, AppPreferences.Default with
                {
                    Accent = accent,
                    Theme = isDark ? ThemeMode.Dark : ThemeMode.Light,
                    HighContrast = isHighContrast ? HighContrastMode.On : HighContrastMode.Off,
                    TintsSurfaces = tints,
                });
                Check();
            }
        }
        finally
        {
            service.Apply(application, AppPreferences.Default);
        }

        void Check()
        {
            var text = isHighContrast ? 7 : 4.5;
            string[] surfaces = ["Brush.Background", "Brush.Surface", "Brush.SurfaceHover"];
            foreach (var surface in surfaces)
            {
                foreach (var ink in (string[])["Brush.Text", "Brush.TextMuted", "Brush.AccentText", "Brush.Warning", "Brush.Error"])
                {
                    AssertContrast(ink, surface, text);
                }
            }

            foreach (var button in (string[])["Brush.Button", "Brush.ButtonHover"])
            {
                AssertContrast("Brush.Text", button, text);
                AssertContrast("Brush.Error", button, isHighContrast ? text : 4.5);
            }

            AssertContrast("Brush.OnAccent", "Brush.Accent", 4.5);
            AssertContrast("Brush.OnAccent", "Brush.AccentHover", 4.5);
        }

        void AssertContrast(string ink, string surface, double least)
        {
            var contrast = LyricsTone.Contrast(ColorOf(ink), ColorOf(surface));
            Assert.True(contrast >= least, $"{ink} / {surface}: {contrast:0.00} < {least}");
        }

        Color ColorOf(string key)
        {
            Assert.True(application.TryGetResource(key, isDark ? ThemeVariant.Dark : ThemeVariant.Light, out var value), key);
            return ((ISolidColorBrush)value!).Color;
        }
    }

    /// <summary>En büyük yazı ve ölçekte, iki dilde: sarılmayan ve kısaltılmayan hiçbir yazı kesilmez, hiçbir düğme ekran dışında kalmaz.</summary>
    [AvaloniaTheory]
    [InlineData("tr-TR", InterfaceScale.Large, TextSize.ExtraLarge)]
    [InlineData("en-US", InterfaceScale.Large, TextSize.ExtraLarge)]
    [InlineData("tr-TR", InterfaceScale.Normal, TextSize.Normal)]
    [InlineData("en-US", InterfaceScale.Small, TextSize.Small)]
    public async Task No_text_is_cut_off(string culture, InterfaceScale scale, TextSize size)
    {
        var preferences = AppPreferences.Default with
        {
            Scale = scale,
            TextSize = size,
            Language = culture == "tr-TR" ? UiLanguage.Turkish : UiLanguage.English,
        };
        using var shell = await ShellFixture.OpenAsync(culture, new(preferences, PreferencesLoadStatus.Loaded));
        var cut = new SortedSet<string>();
        foreach (var page in Pages)
        {
            await ShowAsync(shell, page);
            foreach (var expander in shell.Window.GetVisualDescendants().OfType<Expander>().ToList())
            {
                expander.IsExpanded = true;
            }

            shell.Settle();
            Collect($"{page}");
            shell.Capture($"tasma-{culture}-{scale}-{page}");
        }

        foreach (var (name, open) in DetailPagesOf(shell))
        {
            open();
            shell.Settle();
            Collect(name);
        }

        Assert.Empty(cut);

        void Collect(string place)
        {
            foreach (var text in shell.Window.GetVisualDescendants().OfType<TextBlock>().Where(text => text.IsEffectivelyVisible && text.Bounds.Width > 0))
            {
                // Sayfa adı kısaltılmaz, tek kelime ortasından bölünmez.
                var content = text.Text ?? "";
                if ((text.Classes.Contains("h1") && text.TextLayout.TextLines.Any(line => line.HasCollapsed))
                    || (content.Length > 0 && !content.Any(char.IsWhiteSpace) && !content.Contains('\\') && text.TextLayout.TextLines.Count > 1))
                {
                    cut.Add($"{place}: bölünen “{content}”");
                }

                // Uzun adlar bilerek "…" ile kısaltılır veya alt satıra geçer.
                if (text.TextTrimming != TextTrimming.None || text.TextWrapping != TextWrapping.NoWrap || string.IsNullOrWhiteSpace(text.Text))
                {
                    continue;
                }

                var needed = text.TextLayout.WidthIncludingTrailingWhitespace;
                var available = text.Bounds.Width - text.Padding.Left - text.Padding.Right;
                if (needed > available + 1.5)
                {
                    cut.Add($"{place}: “{text.Text}” {needed:0} > {available:0}");
                }
            }

            foreach (var button in shell.Window.GetVisualDescendants().OfType<Button>().Where(button => button.IsEffectivelyVisible))
            {
                var isScrollable = button.FindAncestorOfType<ScrollViewer>() is { HorizontalScrollBarVisibility: not ScrollBarVisibility.Disabled };
                if (!isScrollable && button.TranslatePoint(new Point(button.Bounds.Width, 0), shell.Window) is { } right && right.X > shell.Window.Bounds.Width + 1)
                {
                    cut.Add($"{place}: düğme ekran dışında {button.Name ?? button.Content?.ToString()} {right.X:0}");
                }
            }
        }
    }

    /// <summary>Yalnız Tab ile her sayfadaki bütün düğme ve alanlara ulaşılır; odak bir yerde takılmaz.</summary>
    [AvaloniaFact]
    public async Task Every_button_can_be_reached_with_the_keyboard()
    {
        using var shell = await ShellFixture.OpenAsync();
        var missing = new SortedSet<string>();
        foreach (var page in Pages)
        {
            await ShowAsync(shell, page);
            var expected = shell.Window.GetVisualDescendants().OfType<Control>()
                .Where(control => IsInteractive(control) && control.IsEffectivelyEnabled)
                .Where(control => control.FindAncestorOfType<ItemsControl>() is not { } list || list is not (ListBox or TabStrip or Menu))

                // Pencere düğmeleri sistemin başlık çubuğundaki gibi sıraya girmez; klavyede Alt+F4 ve Win+ok tuşları aynı işi yapar.
                .Where(control => control.FindAncestorOfType<WindowButtons>() is null)
                .ToHashSet();
            var reached = new HashSet<IInputElement>();
            for (var i = 0; i < expected.Count + 60; i++)
            {
                shell.Window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                if (shell.Window.FocusManager?.GetFocusedElement() is { } focused && !reached.Add(focused) && reached.Count >= expected.Count)
                {
                    break;
                }
            }

            foreach (var control in expected.Where(control => !reached.Contains(control)
                && !control.GetVisualDescendants().OfType<IInputElement>().Any(reached.Contains)))
            {
                missing.Add($"{page}: {control.GetType().Name} {control.Name ?? ControlAutomationPeer.CreatePeerForElement(control).GetName()}");
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void Shortcuts_are_written_with_the_keys_of_the_system()
    {
        Assert.Equal("Geri al (Cmd+Z), yinele (Cmd+Shift+Z)", ShortcutText.For("Geri al (Ctrl+Z), yinele (Ctrl+Y)", isMac: true));
        Assert.Equal("Ctrl+F", ShortcutText.For("Ctrl+F", isMac: false));
        Assert.Equal("Option+← → Cmd+← → Option+↑ ↓ Control+Tab", ShortcutText.For("Ctrl+← → Alt+← → Alt+↑ ↓ Ctrl+Tab", isMac: true));
    }

    private static async Task ShowAsync(ShellFixture shell, AppPage page)
    {
        shell.ViewModel.SelectedNavigationItem = shell.Page(page);
        shell.Settle();
        await Task.Delay(20, TestContext.Current.CancellationToken);
        shell.Settle();
    }

    private static IEnumerable<(string Name, Action Open)> DetailPagesOf(ShellFixture shell)
    {
        var (actions, library) = (shell.Library.List.Actions, shell.Service.Current);
        var song = library.AlbumTracks[0].SongId;
        yield return ("Sanatçı", () => actions.OpenArtist(song));
        yield return ("Albüm", () => actions.OpenAlbum(song));
        yield return ("Şarkı", () => actions.OpenSong(song));
        yield return ("Geçmiş", () => shell.ViewModel.Statistics.OpenHistoryCommand.Execute(null));
    }

    private static bool IsInteractive(Control control) =>
        control is Button or TextBox or Slider or ComboBox or CheckBox or RadioButton or ToggleSwitch or NumericUpDown
        && control.IsEffectivelyVisible
        && control.Bounds is { Width: > 0, Height: > 0 }

        // Kaydırma çubuğu ve kaydırıcının iç parçaları kendi başına denetim değildir.
        && control.TemplatedParent is not (ScrollBar or Slider or NumericUpDown or TextBox or ComboBox);
}
