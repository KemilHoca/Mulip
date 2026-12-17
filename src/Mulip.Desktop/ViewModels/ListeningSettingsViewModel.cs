using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public enum ExportContent
{
    Statistics,
    History,
}

public enum ExportFormat
{
    Pdf,
    Png,
    Csv,
    Json,
}

/// <summary>Rapora girecek bölüm.</summary>
public sealed partial class ExportPart(StatisticsSubject subject, string title) : ObservableObject
{
    public StatisticsSubject Subject { get; } = subject;

    public string Title { get; } = title;

    [ObservableProperty]
    public partial bool IsIncluded { get; set; } = true;
}

/// <summary>Grafik ve rapor noktalarının seçili dildeki adları.</summary>
internal sealed class StatisticsDescriber(LibraryData library, LocalizationService localization)
{
    private readonly LibraryIndex _index = LibraryIndex.Of(library);

    public ChartPoint Describe(StatisticsPoint point, StatisticsSubject subject, StatisticsStep step)
    {
        var culture = localization.Culture;
        switch (subject)
        {
            case StatisticsSubject.OverTime:
                var at = point.At!.Value;
                return step switch
                {
                    StatisticsStep.Hour => new($"{at:HH}", at.ToString("d MMMM HH:mm", culture), point.Value),
                    StatisticsStep.Day => new(at.ToString("d MMM", culture), at.ToString("D", culture), point.Value),
                    StatisticsStep.Week => new(at.ToString("d MMM", culture), localization.Format("Stats_WeekOf", at.ToString("d MMMM yyyy", culture)), point.Value),
                    StatisticsStep.Month => new(at.ToString("MMM", culture), at.ToString("MMMM yyyy", culture), point.Value),
                    _ => new($"{at:yyyy}", $"{at:yyyy}", point.Value),
                };
            case StatisticsSubject.HourOfDay:
                return new($"{point.Number:00}", $"{point.Number:00}:00 – {(point.Number + 1) % 24:00}:00", point.Value);
            case StatisticsSubject.Weekday:
                var names = culture.DateTimeFormat;
                return new(names.GetAbbreviatedDayName((DayOfWeek)point.Number), names.GetDayName((DayOfWeek)point.Number), point.Value);
            default:
                var name = NameOf(subject, point.Id!.Value);
                return new(name, name, point.Value, point.Id);
        }
    }

    public Func<double, string> Formatter(StatisticsMetric metric) => metric == StatisticsMetric.Time
        ? value => localization.Duration(TimeSpan.FromSeconds(value))
        : value => value.ToString("N0", localization.Culture);

    public string Describe(DateRange range) => range.Days == 1
        ? range.First.ToString("D", localization.Culture)
        : $"{range.First.ToString("d MMMM yyyy", localization.Culture)} – {range.Last.ToString("d MMMM yyyy", localization.Culture)}";

    public string NameOf(StatisticsSubject subject, Guid id) => subject switch
    {
        StatisticsSubject.Artists => _index.Artists[id].Name,
        StatisticsSubject.Albums => _index.Albums[id].Title,
        StatisticsSubject.Genres => localization.NameOf(_index.Genres[id]),
        _ => _index.Songs[id].Title,
    };
}

/// <summary>Ayarlardaki dinleme bölümü: hedef alanı, istatistik sıfırlama ve dışa aktarma (Belge 01 §14).</summary>
public sealed partial class ListeningSettingsViewModel : ObservableObject, IDisposable
{
    private const int TopCount = 25;

    private readonly LibraryService _library;
    private readonly ListeningHistory _history;
    private readonly ListeningInsights _insights;
    private readonly PreferencesService _preferences;
    private readonly IReportRenderer _renderer;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly IFilePicker _files;
    private readonly LocalizationService _localization;

    public ListeningSettingsViewModel(
        LibraryService library, ListeningHistory history, ListeningInsights insights, PreferencesService preferences, IReportRenderer renderer,
        DialogService dialogs, NotificationService notifications, IFilePicker files, LocalizationService localization)
    {
        _library = library;
        _history = history;
        _insights = insights;
        _preferences = preferences;
        _renderer = renderer;
        _dialogs = dialogs;
        _notifications = notifications;
        _files = files;
        _localization = localization;
        From = To = _insights.Today.ToDateTime(TimeOnly.MinValue);
        RefreshTexts();
        _preferences.Changed += OnChanged;
        _localization.LanguageChanged += OnLanguageChanged;
    }

    public bool ShowsGoals
    {
        get => _preferences.Current.Statistics.ShowsGoals;
        set => _ = SaveAsync(board => board with { ShowsGoals = value });
    }

    public bool CelebratesGoals
    {
        get => _preferences.Current.Statistics.CelebratesGoals;
        set => _ = SaveAsync(board => board with { CelebratesGoals = value });
    }

    public bool IsReset => _preferences.Current.StatisticsSince is not null;

    public string ResetText => _preferences.Current.StatisticsSince is { } since
        ? _localization.Format("Settings_StatisticsSince", since.ToLocalTime().ToString("f", _localization.Culture))
        : _localization["Settings_StatisticsAll"];

    [ObservableProperty]
    public partial IReadOnlyList<string> Contents { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsStatistics), nameof(Formats), nameof(FormatNames))]
    public partial int ContentIndex { get; set; }

    public bool IsStatistics => Content == ExportContent.Statistics;

    [ObservableProperty]
    public partial IReadOnlyList<string> Periods { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCustom))]
    public partial int PeriodIndex { get; set; } = (int)StatisticsPeriod.All;

    public bool IsCustom => Period == StatisticsPeriod.Custom;

    [ObservableProperty]
    public partial DateTime? From { get; set; }

    [ObservableProperty]
    public partial DateTime? To { get; set; }

    /// <summary>Geçmiş yalnız veri biçimlerinde; istatistik ayrıca belge ve görsel olarak.</summary>
    public IReadOnlyList<ExportFormat> Formats => IsStatistics ? Enum.GetValues<ExportFormat>() : [ExportFormat.Csv, ExportFormat.Json];

    public IReadOnlyList<string> FormatNames => [.. Formats.Select(format => $"{format}".ToUpperInvariant())];

    [ObservableProperty]
    public partial int FormatIndex { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<ExportPart> Parts { get; private set; } = [];

    private ExportContent Content => (ExportContent)Math.Max(0, ContentIndex);

    private StatisticsPeriod Period => (StatisticsPeriod)Math.Max(0, PeriodIndex);

    public void Dispose()
    {
        _preferences.Changed -= OnChanged;
        _localization.LanguageChanged -= OnLanguageChanged;
    }

    partial void OnContentIndexChanged(int value) => FormatIndex = 0;

    /// <summary>Geçmiş silinmez; istatistik bu andan sonrasını sayar.</summary>
    [RelayCommand]
    private async Task ResetStatisticsAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_ResetStatisticsTitle"], _localization["Confirm_ResetStatisticsText"], _localization["Confirm_ResetAction"])))
        {
            await _preferences.UpdateAsync(current => current with { StatisticsSince = DateTimeOffset.UtcNow });
        }
    }

    [RelayCommand]
    private Task RestoreStatisticsAsync() => _preferences.UpdateAsync(current => current with { StatisticsSince = null });

    [RelayCommand]
    private async Task ExportAsync()
    {
        var format = Formats[Math.Clamp(FormatIndex, 0, Formats.Count - 1)];
        var events = Content == ExportContent.History ? _history.Events : _insights.Events;
        var range = RangeOf(events);
        var selected = events.Where(item => range.Contains(item.DayIn(_insights.Zone))).ToList();
        if (selected.Count == 0)
        {
            _notifications.ShowWarning(_localization["Export_Nothing"]);
            return;
        }

        var extension = $"{format}".ToLowerInvariant();
        var name = $"Mulip-{_localization[$"Export_File{Content}"]}-{range.First:yyyy-MM-dd}-{range.Last:yyyy-MM-dd}";
        var report = Content == ExportContent.Statistics ? Build(selected, range) : null;
        var zone = _insights.Zone;
        var separator = CultureInfo.CurrentCulture.TextInfo.ListSeparator is [var first, ..] ? first : ',';
        var columns = Columns();
        var summary = _localization["Export_Summary"];
        var headers = (_localization["Export_Section"], _localization["Export_Name"], _localization["Export_Value"], _localization["Export_Text"]);
        var saved = await _files.SaveFileAsync(_localization["Export_Title"], name, extension, () => Task.Run(() => (format, report) switch
        {
            (ExportFormat.Csv, null) => ListeningExport.HistoryCsv(selected, zone, columns, separator),
            (_, null) => ListeningExport.HistoryJson(selected),
            (ExportFormat.Pdf, { } full) => _renderer.ToPdf(full),
            (ExportFormat.Png, { } full) => _renderer.ToPng(full),
            (ExportFormat.Csv, { } full) => ListeningExport.ReportCsv(full, summary, headers, separator),
            (_, { } full) => ListeningExport.ReportJson(full),
        }));
        if (saved == true)
        {
            _notifications.ShowInfo(_localization["Export_Done"]);
        }
        else if (saved == false)
        {
            _notifications.ShowError(_localization["Export_Failed"], isImportant: true);
        }
    }

    private DateRange RangeOf(IReadOnlyList<Core.Listening.ListeningEvent> events)
    {
        if (Period == StatisticsPeriod.Custom && From is { } from && To is { } to)
        {
            var (first, last) = (DateOnly.FromDateTime(from), DateOnly.FromDateTime(to));
            return first <= last ? new(first, last) : new(last, first);
        }

        return ListeningStatistics.RangeOf(
            Period == StatisticsPeriod.Custom ? StatisticsPeriod.All : Period, _insights.Today,
            events.Count == 0 ? null : events[0].DayIn(_insights.Zone), CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek);
    }

    private ListeningReport Build(IReadOnlyList<Core.Listening.ListeningEvent> selected, DateRange range)
    {
        var describer = new StatisticsDescriber(_library.Current, _localization);
        var totals = ListeningStatistics.TotalsOf(selected);
        var streak = ListeningStatistics.StreakOf(selected, _insights.Today, _insights.Zone);
        var number = describer.Formatter(StatisticsMetric.Plays);
        var time = describer.Formatter(StatisticsMetric.Time);
        var step = ListeningStatistics.DefaultStepOf(range);
        return new ListeningReport(
            _localization["Export_ReportTitle"], describer.Describe(range),
            [
                new(_localization["Stats_TotalTime"], Math.Round(totals.Time.TotalSeconds), _localization.Duration(totals.Time)),
                new(_localization["Stats_Plays"], totals.Plays, number(totals.Plays)),
                new(_localization["Stats_Songs"], totals.Songs, number(totals.Songs)),
                new(_localization["Stats_Artists"], totals.Artists, number(totals.Artists)),
                new(_localization["Year_LongestStreak"], streak.Longest, _localization.Format("Stats_Days", streak.Longest)),
            ],
            [
                .. Parts.Where(part => part.IsIncluded).Select(part =>
                {
                    var isTimeline = part.Subject == StatisticsSubject.OverTime;
                    var points = isTimeline
                        ? ListeningStatistics.OverTime(selected, range, step, StatisticsMetric.Time, _insights.Zone, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek)
                        : ListeningStatistics.Top(selected, part.Subject, StatisticsMetric.Time, _library.Current, TopCount);
                    return new ReportSection(
                        _localization.Format("Stats_CardTitle", part.Title, _localization["Stats_MetricTime"]),
                        [.. points.Select(point => describer.Describe(point, part.Subject, step))
                            .Select(point => new ReportRow(isTimeline ? point.Label : point.Detail, Math.Round(point.Value), time(point.Value)))],
                        isTimeline);
                }),
            ]);
    }

    private HistoryColumns Columns() => new(
        _localization["Export_Date"], _localization["Export_Time"], _localization["Song_Title"], _localization["Song_Artist"], _localization["Export_Guests"],
        _localization["Import_Album"], _localization["Import_Genres"], _localization["Export_Seconds"], _localization["Export_Counted"],
        _localization["Export_Yes"], _localization["Export_No"]);

    private Task SaveAsync(Func<StatisticsBoard, StatisticsBoard> change) =>
        _preferences.UpdateAsync(current => change(current.Statistics) is var board && board == current.Statistics ? current : current with { Statistics = board });

    private void RefreshTexts()
    {
        var (content, period) = (ContentIndex, PeriodIndex);
        Contents = [.. Enum.GetValues<ExportContent>().Select(value => _localization[$"Export_{value}"])];
        Periods = [.. Enum.GetValues<StatisticsPeriod>().Select(value => _localization[$"Stats_Period{value}"])];
        Parts = [.. new[] { StatisticsSubject.OverTime, StatisticsSubject.Songs, StatisticsSubject.Artists, StatisticsSubject.Albums, StatisticsSubject.Genres }
            .Select(subject => new ExportPart(subject, _localization[$"Stats_Subject{subject}"]) { IsIncluded = Parts.FirstOrDefault(part => part.Subject == subject)?.IsIncluded ?? true })];
        (ContentIndex, PeriodIndex) = (content, period);
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ShowsGoals));
        OnPropertyChanged(nameof(CelebratesGoals));
        OnPropertyChanged(nameof(IsReset));
        OnPropertyChanged(nameof(ResetText));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        RefreshTexts();
        OnPropertyChanged(nameof(ResetText));
    }
}
