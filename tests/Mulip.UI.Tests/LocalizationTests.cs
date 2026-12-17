using System.Text.RegularExpressions;
using Mulip.Application.Accounts;
using Mulip.Application.Backup;
using Mulip.Application.Export;
using Mulip.Application.Import;
using Mulip.Application.Integrity;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Mix;
using Mulip.Application.Notifications;
using Mulip.Application.Search;
using Mulip.Application.Videos;
using Mulip.Application.Playback;
using Mulip.Core.Library;
using Mulip.Core.Listening;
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
        Assert.Empty(OperationKinds.All.Select(kind => $"Operation_{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<BackupError>().Except([BackupError.None]).Select(error => $"Backup_Error{error}").Except(keys));
        Assert.Empty(Enum.GetValues<MergeCategory>().Select(category => $"Merge_{category}").Except(keys));
        Assert.Empty(Enum.GetValues<MusicFormat>().Select(format => $"MusicExport_{format}").Except(keys));
        Assert.Empty(Enum.GetValues<ExportField>().Select(field => $"MusicExport_Field{field}").Except(keys));
        Assert.Empty(Enum.GetValues<MusicExportError>().Except([MusicExportError.None]).Select(error => $"MusicExport_{error}").Except(keys));
        Assert.Empty(Enum.GetValues<MergeConflictReason>().Select(reason => $"Merge_Reason{reason}").Except(keys));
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
        Assert.Empty(Enum.GetValues<TrashSort>().Select(sort => $"Trash_Sort{sort}").Except(keys));
        Assert.Empty(Enum.GetValues<NormalizationMode>().Select(mode => $"Normalization_{mode}").Except(keys));
        Assert.Empty(Enum.GetValues<SearchKind>().Select(kind => $"Search_Kind{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<HistoryRange>().Select(range => $"History_Range{range}").Except(keys));
        Assert.Empty(Enum.GetValues<StatisticsPeriod>().Select(period => $"Stats_Period{period}").Except(keys));
        Assert.Empty(Enum.GetValues<StatisticsStep>().Select(step => $"Stats_Step{step}").Except(keys));
        Assert.Empty(Enum.GetValues<StatisticsSubject>().Select(subject => $"Stats_Subject{subject}").Except(keys));
        Assert.Empty(Enum.GetValues<StatisticsMetric>().Select(metric => $"Stats_Metric{metric}").Except(keys));
        Assert.Empty(Enum.GetValues<ChartKind>().Select(kind => $"Chart_{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<GoalPeriod>().Select(period => $"Goal_Period{period}").Except(keys));
        Assert.Empty(Enum.GetValues<GoalMetric>().SelectMany(metric => new[] { $"Goal_Metric{metric}", $"Goal_Target{metric}" }).Except(keys));
        Assert.Empty(Enum.GetValues<ShuffleMode>().Select(mode => $"Player_Shuffle{mode}").Except(keys));
        Assert.Empty(Enum.GetValues<MixReasonKind>().Select(kind => $"Mix_Reason{kind}").Except(keys));
        Assert.Empty(Enum.GetValues<HomeSection>().Select(section => $"Home_{section}").Except(keys));
        Assert.Empty(Enum.GetValues<QuickAction>().Select(action => $"Home_Quick{action}").Except(keys));
        Assert.Empty(Enum.GetValues<BackdropStrength>().Select(strength => $"Home_Backdrop{strength}").Except(keys));
        Assert.Empty(Enum.GetValues<ExportContent>().SelectMany(content => new[] { $"Export_{content}", $"Export_File{content}" }).Except(keys));
        Assert.Empty(Enum.GetValues<InterfaceScale>().Select(scale => $"Scale_{scale}").Except(keys));
        Assert.Empty(Enum.GetValues<InterfaceDensity>().Select(density => $"Density_{density}").Except(keys));
        Assert.Empty(Enum.GetValues<TextSize>().Select(size => $"TextSize_{size}").Except(keys));
        Assert.Empty(Enum.GetValues<HighContrastMode>().Select(mode => $"Contrast_{mode}").Except(keys));
        Assert.Empty(AccentColors.Presets.Select(preset => $"Accent_{preset.Name}").Except(keys));
        Assert.Empty(Enum.GetValues<NoticeLevel>().Select(level => $"Notices_{level}").Except(keys));
        Assert.Empty(HintsViewModel.All.SelectMany(hint => hint.Steps).SelectMany(step => new[] { $"Hint_{step.Key}", $"Hint_{step.Key}Title" }).Except(keys));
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

    [GeneratedRegex(@"""((?:Nav|Common|Artist|Library|Song|Form|Message|Confirm|Trash|Problem|Panel|Notice|Welcome|Unlock|Create|Recovery|Account|Settings|Shell|Device|Integrity|Workspace|Import|Player|Sleep|Playback|Tray|Filter|View|Favorite|Menu|Collection|Album|Picker|Lyrics|Video|Canvas|Image|Bulk|Undo|Search|History|Stats|Goal|Year|Mix|Home|Export|Time|Chart|Backup|Restore|Merge|Operation|MusicExport|Accent|Notices|Reports|Help|Hint)_\w+)""")]
    private static partial Regex CodeKey();

    [GeneratedRegex(@"DynamicResource Str\.(\w+)")]
    private static partial Regex TextKey();
}
