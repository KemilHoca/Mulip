using System.Text.RegularExpressions;
using Mulip.Application.Accounts;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Videos;
using Mulip.Application.Playback;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;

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
        Assert.Empty(Enum.GetValues<AccountError>().Except([AccountError.None]).Select(error => $"Account_{error}").Except(keys));
        Assert.Empty(Enum.GetValues<CredentialKind>().Select(kind => $"Unlock_{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<IntegrityProblem>().Select(problem => $"Integrity_{problem}").Except(keys));
        Assert.Empty(Enum.GetValues<IntegrityAction>().Select(action => $"Action_{action}").Except(keys));
        Assert.Empty(Enum.GetValues<ImportError>().Select(error => $"ImportError_{error}").Except(keys));
        Assert.Empty(Enum.GetValues<ImportStage>().Select(stage => $"ImportStage_{stage}").Except(keys));
        Assert.Empty(Enum.GetValues<LibraryOperation>().Select(operation => $"Operation_{operation}").Except(keys));
        Assert.Empty(Enum.GetValues<SongSort>().Select(sort => $"Sort_{sort}").Except(keys));
        Assert.Empty(Enum.GetValues<SongLayout>().Select(layout => $"Layout_{layout}").Except(keys));
        Assert.Empty(Enum.GetValues<SongGrouping>().Select(grouping => $"Grouping_{grouping}").Except(keys));
        Assert.Empty(Enum.GetValues<DurationRange>().Select(range => $"Duration_{range}").Except(keys));
        Assert.Empty(Enum.GetValues<AlbumMembership>().Select(membership => $"Membership_{membership}").Except(keys));
        Assert.Empty(Enum.GetValues<TrashKind>().Select(kind => $"Trash_Kind{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<LibraryEntity>().Select(entity => $"Trash_Image{entity}").Except(keys));
        Assert.Empty(Enum.GetValues<SidePanelTab>().Select(tab => $"Panel_{tab}").Except(keys));
        Assert.Empty(Enum.GetValues<VideoImportStatus>().Except([VideoImportStatus.Converting, VideoImportStatus.Done]).Select(status => $"Video_{status}").Except(keys));
        Assert.Empty(Enum.GetValues<AppPage>().Select(page => $"Nav_{page}").Except(keys));
        Assert.Empty(Enum.GetValues<PlaybackProblem>().Select(problem => $"Playback_{problem}").Except(keys));
        Assert.Empty(Enum.GetValues<RepeatMode>().Select(mode => $"Player_Repeat{mode}").Except(keys));
        Assert.Empty(Enum.GetValues<EqualizerPreset>().Select(preset => $"Eq_{preset}").Except(keys));
        Assert.Empty(Enum.GetValues<NormalizationMode>().Select(mode => $"Normalization_{mode}").Except(keys));
        Assert.Empty(Enum.GetValues<IntegrityTrigger>().Select(trigger => $"Trigger_{trigger}").Except(keys));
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

    [GeneratedRegex(@"""((?:Nav|Common|Artist|Library|Song|Form|Message|Confirm|Trash|Problem|Panel|Notice|Welcome|Unlock|Create|Recovery|Account|Settings|Shell|Device|Integrity|Workspace|Import|Player|Sleep|Playback|Tray|Filter|View|Favorite|Menu|Collection|Album|Picker|Lyrics|Video|Canvas|Image|Bulk|Undo)_\w+)""")]
    private static partial Regex CodeKey();

    [GeneratedRegex(@"DynamicResource Str\.(\w+)")]
    private static partial Regex TextKey();
}
