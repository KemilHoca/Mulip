using System.Text.RegularExpressions;
using Mulip.Application.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.UI.Tests;

public sealed partial class LocalizationTests
{
    [Fact]
    public void Both_languages_have_the_same_nonempty_texts()
    {
        var turkish = LocalizationService.ReadTexts(UiLanguage.Turkish);
        var english = LocalizationService.ReadTexts(UiLanguage.English);

        Assert.Equal(turkish.Keys.Order(), english.Keys.Order());
        Assert.DoesNotContain(turkish.Values.Concat(english.Values), string.IsNullOrWhiteSpace);
    }

    [Fact]
    public void Every_text_key_used_in_views_exists()
    {
        var used = Directory.GetFiles(Path.Combine(FindRoot(), "src", "Mulip.Desktop", "Views"), "*.axaml")
            .SelectMany(file => TextKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        Assert.NotEmpty(used);
        Assert.Empty(used.Except(LocalizationService.ReadTexts(UiLanguage.Turkish).Keys));
    }

    [Fact]
    public void Every_error_has_a_message()
    {
        var keys = LocalizationService.ReadTexts(UiLanguage.Turkish).Keys;

        Assert.Empty(Enum.GetValues<SongFieldError>().Select(error => $"Field_{error}").Except(keys));
        Assert.Empty(Enum.GetValues<LibraryError>().Except([LibraryError.None]).Select(error => $"Error_{error}").Except(keys));
    }

    [Fact]
    public void Every_text_key_used_in_code_exists()
    {
        var keys = LocalizationService.ReadTexts(UiLanguage.Turkish).Keys;
        var source = Path.Combine(FindRoot(), "src", "Mulip.Desktop");
        var used = new[] { "Services", "ViewModels" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(source, folder), "*.cs"))
            .SelectMany(file => CodeKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        Assert.NotEmpty(used);
        Assert.Empty(used.Except(keys));
    }

    private static string FindRoot()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Mulip.sln")))
        {
            root = root.Parent!;
        }

        return root.FullName;
    }

    [GeneratedRegex(@"""((?:Nav|Common|Artist|Library|Song|Form|Message|Confirm|Trash|Problem|Panel|Notice)_\w+)""")]
    private static partial Regex CodeKey();

    [GeneratedRegex(@"DynamicResource Str\.(\w+)")]
    private static partial Regex TextKey();
}
