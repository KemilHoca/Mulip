using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Avalonia.Input;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Styling;
using Mulip.Application.Preferences;
using Mulip.Core.Preferences;
using Mulip.Desktop.ViewModels;

namespace Mulip.UI.Tests;

public sealed class ShellTests
{
    [AvaloniaFact]
    public async Task Opens_dark_in_system_language_on_library_page()
    {
        using var shell = await ShellFixture.OpenAsync();

        Assert.IsType<LibraryViewModel>(shell.ViewModel.CurrentPage);
        Assert.Equal(ThemeVariant.Dark, shell.Window.ActualThemeVariant);
        Assert.Contains("Kütüphane henüz hazır değil", shell.VisibleTexts());
        Assert.DoesNotContain(shell.ViewModel.Notice, shell.VisibleTexts());
        Assert.Null(shell.Store.Saved);
        shell.Capture("kutuphane-koyu");
    }

    [AvaloniaTheory]
    [InlineData("tr-TR", "Kütüphane")]
    [InlineData("en-US", "Library")]
    [InlineData("de-DE", "Library")]
    public async Task First_launch_follows_system_language(string culture, string expected)
    {
        using var shell = await ShellFixture.OpenAsync(culture);

        Assert.Contains(expected, shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Icons_are_drawn_in_the_text_color_of_their_control()
    {
        using var shell = await ShellFixture.OpenAsync();

        var icons = shell.Window.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Path>()
            .Where(path => path.Classes.Contains("icon") && path.IsEffectivelyVisible)
            .ToList();

        Assert.Equal(4, icons.Count);
        Assert.All(icons, icon =>
        {
            Assert.NotNull(icon.Data);
            Assert.NotNull(icon.Stroke);
            Assert.Equal(TextElement.GetForeground(icon), icon.Stroke);
        });
    }

    [AvaloniaFact]
    public async Task Clicking_menu_item_opens_page()
    {
        using var shell = await ShellFixture.OpenAsync();
        var list = shell.Find<ListBox>("NavigationList");

        Click(shell, list.ContainerFromIndex(1)!);

        Assert.IsType<SettingsViewModel>(shell.ViewModel.CurrentPage);
        Assert.Contains("Tema", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Menu_collapses_to_icons_with_tooltips_and_is_saved()
    {
        using var shell = await ShellFixture.OpenAsync();

        Click(shell, shell.Find<Button>("NavigationToggle"));

        Assert.DoesNotContain("Ayarlar", shell.VisibleTexts());
        Assert.Equal(64, shell.Find<Border>("Navigation").Bounds.Width);
        Assert.Equal("Ayarlar", ToolTip.GetTip(shell.Find<ListBox>("NavigationList").ContainerFromIndex(1)!));
        Assert.False(shell.Store.Saved!.IsNavigationExpanded);

        Click(shell, shell.Find<Button>("NavigationToggle"));

        Assert.Contains("Ayarlar", shell.VisibleTexts());
        Assert.True(shell.Store.Saved!.IsNavigationExpanded);
    }

    [AvaloniaFact]
    public async Task Theme_changes_without_restart_and_is_saved()
    {
        using var shell = await ShellFixture.OpenAsync();
        OpenSettings(shell);
        var dark = ((ISolidColorBrush)shell.Window.Background!).Color;

        Click(shell, shell.Find<RadioButton>("LightTheme"));

        Assert.Equal(ThemeVariant.Light, shell.Window.ActualThemeVariant);
        Assert.NotEqual(dark, ((ISolidColorBrush)shell.Window.Background!).Color);
        Assert.Equal(ThemeMode.Light, shell.Store.Saved!.Theme);
        Assert.False(shell.Find<RadioButton>("DarkTheme").IsChecked);
        shell.Capture("ayarlar-acik");
    }

    [AvaloniaFact]
    public async Task Language_changes_without_restart_and_is_saved()
    {
        using var shell = await ShellFixture.OpenAsync();
        OpenSettings(shell);

        Click(shell, shell.Find<RadioButton>("EnglishLanguage"));

        var texts = shell.VisibleTexts();
        Assert.Contains("Library", texts);
        Assert.Contains("Theme", texts);
        Assert.DoesNotContain("Ayarlar", texts);
        Assert.Equal(UiLanguage.English, shell.Store.Saved!.Language);
        shell.Capture("ayarlar-ingilizce");

        Click(shell, shell.Find<RadioButton>("TurkishLanguage"));

        Assert.Contains("Ayarlar", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Side_panel_toggles_and_hides_in_narrow_window()
    {
        using var shell = await ShellFixture.OpenAsync();
        var toggle = shell.Find<Button>("SidePanelToggle");
        Assert.Contains("Şu An Çalıyor", shell.VisibleTexts());

        Click(shell, toggle);
        Assert.DoesNotContain("Şu An Çalıyor", shell.VisibleTexts());
        Assert.False(shell.Store.Saved!.IsSidePanelOpen);
        Click(shell, toggle);

        shell.Window.Width = 700;
        Assert.DoesNotContain("Şu An Çalıyor", shell.VisibleTexts());
        Assert.False(toggle.IsEffectivelyEnabled);
        shell.Capture("dar-pencere");

        // Dar pencere kullanıcının tercihini değiştirmez; genişleyince panel geri gelir.
        shell.Window.Width = 1240;
        Assert.Contains("Şu An Çalıyor", shell.VisibleTexts());
        Assert.True(shell.Store.Saved!.IsSidePanelOpen);
    }

    [AvaloniaFact]
    public async Task Side_panel_is_resized_by_dragging_within_limits()
    {
        using var shell = await ShellFixture.OpenAsync();
        var panel = shell.Find<Grid>("SidePanel");
        var edge = panel.TranslatePoint(new(3, 100), shell.Window)!.Value;

        shell.Window.MouseDown(edge, MouseButton.Left);
        shell.Window.MouseMove(edge - new Vector(50, 0));
        shell.Window.MouseUp(edge - new Vector(50, 0), MouseButton.Left);
        shell.VisibleTexts();

        Assert.Equal(350, panel.Bounds.Width);
        Assert.Equal(350, shell.Store.Saved!.SidePanelWidth);

        shell.ViewModel.ResizeSidePanel(1000);
        Assert.Equal(AppPreferences.MaxSidePanelWidth, shell.ViewModel.SidePanelWidth);
    }

    [AvaloniaFact]
    public async Task Stored_preferences_are_applied_at_startup()
    {
        using var shell = await ShellFixture.OpenAsync(stored: new(
            new AppPreferences { Theme = ThemeMode.Light, Language = UiLanguage.English, IsNavigationExpanded = false },
            PreferencesLoadStatus.Loaded));

        Assert.Equal(ThemeVariant.Light, shell.Window.ActualThemeVariant);
        Assert.Equal(64, shell.Find<Border>("Navigation").Bounds.Width);
        Assert.Contains("The library is not ready yet", shell.VisibleTexts());
    }

    [AvaloniaFact]
    public async Task Corrupt_preferences_show_a_dismissible_notice()
    {
        using var shell = await ShellFixture.OpenAsync(
            stored: new(AppPreferences.Default, PreferencesLoadStatus.CorruptFilePreserved));
        Assert.Contains(shell.ViewModel.Notice!, shell.VisibleTexts());
        shell.Capture("bildirim");

        shell.ViewModel.DismissNoticeCommand.Execute(null);

        shell.VisibleTexts();
        Assert.False(shell.Find<Border>("NoticeBar").IsVisible);
    }

    private static void OpenSettings(ShellFixture shell)
    {
        shell.ViewModel.SelectedNavigationItem = shell.ViewModel.NavigationItems[1];
        shell.VisibleTexts();
    }

    private static void Click(ShellFixture shell, Control control)
    {
        var center = control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), shell.Window)!.Value;
        shell.Window.MouseDown(center, MouseButton.Left);
        shell.Window.MouseUp(center, MouseButton.Left);
        shell.VisibleTexts();
    }
}
