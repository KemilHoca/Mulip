using System.Text.RegularExpressions;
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
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "Mulip.sln")))
        {
            root = root.Parent!;
        }

        var used = Directory.GetFiles(Path.Combine(root.FullName, "src", "Mulip.Desktop", "Views"), "*.axaml")
            .SelectMany(file => TextKey().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();

        Assert.NotEmpty(used);
        Assert.Empty(used.Except(LocalizationService.ReadTexts(UiLanguage.Turkish).Keys));
    }

    [GeneratedRegex(@"DynamicResource Str\.(\w+)")]
    private static partial Regex TextKey();
}
