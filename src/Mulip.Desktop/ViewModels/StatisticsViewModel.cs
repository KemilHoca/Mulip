using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Demo;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Core.Library;
using Mulip.Core.Listening;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <param name="Label">Eksendeki kısa ad.</param>
/// <param name="Detail">Seçilince görünen tam ad veya tarih.</param>
public sealed record ChartPoint(string Label, string Detail, double Value, Guid? Id = null);

/// <param name="Comparison">Önceki dönemin aynı sıradaki değerleri.</param>
public sealed record ChartData(IReadOnlyList<ChartPoint> Points, bool IsTime, Func<double, string> Format)
{
    public IReadOnlyList<double>? Comparison { get; init; }

    public string ComparisonLabel { get; init; } = "";

    public string OtherLabel { get; init; } = "";
}

/// <summary>Grafiğin tablo görünümündeki satırı.</summary>
public sealed record StatisticsRow(ChartPoint Point, string Value)
{
    public bool CanOpen => Point.Id is not null;
}

/// <summary>Üstteki özet sayı.</summary>
/// <param name="Change">Önceki döneme göre fark; karşılaştırma kapalıysa boş.</param>
public sealed record StatisticsTile(string Label, string Value, string Change);

/// <summary>Panodaki grafik kartı.</summary>
public sealed partial class StatisticsCardViewModel(StatisticsPanel panel, StatisticsViewModel owner, LocalizationService localization) : ObservableObject
{
    public StatisticsPanel Panel { get; } = panel;

    public UiLanguage Language { get; } = localization.Language;

    public string Title => localization.Format("Stats_CardTitle", localization[$"Stats_Subject{Panel.Subject}"], localization[$"Stats_Metric{Panel.Metric}"]);

    public ChartKind Chart => Panel.Chart;

    public bool ReducesMotion { get; } = owner.ReducesMotion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasData), nameof(Rows), nameof(ShowsChart), nameof(ShowsRows))]
    public partial ChartData? Data { get; private set; }

    public void Show(ChartData data)
    {
        if (Data is not { } old || !old.Points.SequenceEqual(data.Points) || !(old.Comparison ?? []).SequenceEqual(data.Comparison ?? []))
        {
            Data = data;
        }
    }

    public bool HasData => Data?.Points.Any(point => point.Value > 0) == true;

    public bool ShowsChart => HasData && !ShowsTable;

    public bool ShowsRows => HasData && ShowsTable;

    /// <summary>Grafiğin aynısı tablo olarak.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsChart), nameof(ShowsRows))]
    public partial bool ShowsTable { get; set; }

    public IReadOnlyList<StatisticsRow> Rows =>
        Data is { } data ? [.. data.Points.Where(point => point.Value > 0).Select(point => new StatisticsRow(point, data.Format(point.Value)))] : [];

    /// <summary>Zaman ve saat grafiği sıralıdır, çubuk ve halka olamaz; sıralama grafiği çizgi olamaz.</summary>
    public IReadOnlyList<Choice<ChartKind>> Charts => [.. KindsOf(Panel.Subject).Select(kind => new Choice<ChartKind>(kind, localization[$"Chart_{kind}"]))];

    public Choice<ChartKind>? SelectedChart
    {
        get => Charts.First(choice => choice.Value == Chart);
        set
        {
            if (value is not null && value.Value != Chart)
            {
                _ = owner.ReplaceAsync(Panel, Panel with { Chart = value.Value });
            }
        }
    }

    public static IReadOnlyList<ChartKind> KindsOf(string subject) => subject is "OverTime" or "HourOfDay" or "Weekday"
        ? [ChartKind.Column, ChartKind.Line, ChartKind.Area]
        : [ChartKind.Bar, ChartKind.Donut, ChartKind.Column];

    /// <summary>Sıralamadaki öğeyi açar: sanatçı ve albüm sayfasını gösterir, şarkıyı çalar, türün şarkılarını listeler.</summary>
    [RelayCommand]
    private void Open(ChartPoint point) => owner.Open(Panel.Subject, point, Data?.Points ?? []);

    [RelayCommand]
    private void ToggleTable() => ShowsTable = !ShowsTable;

    [RelayCommand]
    private Task MoveAsync(string direction) => owner.MoveAsync(Panel, direction == "up" ? -1 : 1);

    [RelayCommand]
    private Task RemoveAsync() => owner.RemoveAsync(Panel);
}

/// <summary>Hedef satırı.</summary>
public sealed record GoalRow(Goal Goal, string Title, string ProgressText, double Ratio, bool IsDone);

/// <summary>İstatistik panosu, hedefler ve yıllık özet.</summary>
public sealed partial class StatisticsViewModel : LibraryPageViewModel
{
    private const int TopCount = 10;

    private readonly ListeningHistory _history;
    private readonly ListeningInsights _insights;
    private readonly GoalService _goals;
    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly SongActions _songs;
    private readonly LibraryViewModel _songPage;

    public StatisticsViewModel(
        LibraryService library, LocalizationService localization, ListeningHistory history, ListeningInsights insights, GoalService goals,
        PreferencesService preferences, NavigationService navigation, DialogService dialogs, NotificationService notifications,
        SongActions songs, LibraryViewModel songPage)
        : base(library, localization)
    {
        _songs = songs;
        _songPage = songPage;
        _history = history;
        _insights = insights;
        _goals = goals;
        _preferences = preferences;
        _navigation = navigation;
        _dialogs = dialogs;
        _notifications = notifications;
        _history.Changed += OnDataChanged;
        _preferences.Changed += OnDataChanged;
        _goals.Changed += OnDataChanged;
        _goals.Completed += OnGoalCompleted;
    }

    /// <summary>Demo'nun hazır örnek dinlemeleri gösteriliyor.</summary>
    public bool HasSampleData => _history.Events.Any(DemoHistory.IsSample);

    public bool ReducesMotion => _preferences.Current.ReduceMotion;

    public bool IsEmpty => _insights.Events.Count == 0;

    public IReadOnlyList<Choice<StatisticsPeriod>> Periods => Choices<StatisticsPeriod>("Stats_Period");

    private StatisticsPeriod _period = StatisticsPeriod.Month;

    public Choice<StatisticsPeriod>? SelectedPeriod
    {
        get => Periods.First(choice => choice.Value == _period);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != _period)
            {
                // Özel aralık, o an görünen dönemden başlar.
                if (value.Value == StatisticsPeriod.Custom)
                {
                    (_from, _to) = (Range.First, Range.Last);
                }

                (_period, _step) = (value.Value, null);
                Refresh();
            }
        }
    }

    public bool IsCustom => _period == StatisticsPeriod.Custom;

    private DateOnly _from;
    private DateOnly _to;

    public DateTime? From
    {
        get => _from.ToDateTime(TimeOnly.MinValue);
        set => SetRange(value, To);
    }

    public DateTime? To
    {
        get => _to.ToDateTime(TimeOnly.MinValue);
        set => SetRange(From, value);
    }

    public IReadOnlyList<Choice<StatisticsStep?>> Steps =>
        [new(null, Localization["Stats_StepAuto"]), .. Enum.GetValues<StatisticsStep>().Select(step => new Choice<StatisticsStep?>(step, Localization[$"Stats_Step{step}"]))];

    private StatisticsStep? _step;

    public Choice<StatisticsStep?>? SelectedStep
    {
        get => Steps.First(choice => choice.Value == _step);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != _step)
            {
                _step = value.Value;
                Refresh();
            }
        }
    }

    public bool ComparesPrevious
    {
        get => Board.ComparesPrevious;
        set => _ = SaveAsync(board => board with { ComparesPrevious = value });
    }

    public string RangeText => Describer.Describe(Range);

    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTile> Tiles { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<StatisticsCardViewModel> Cards { get; private set; } = [];

    public bool ShowsGoals => Board.ShowsGoals;

    public IReadOnlyList<GoalRow> Goals => field = (field ?? []).Keep([.. _goals.Goals.Select(ToRow)]);

    public bool HasGoals => _goals.Goals.Count > 0;

    public IReadOnlyList<string> Completions => [.. _goals.Completions.Take(50).Select(item => Localization.Format(
        "Goal_Completed", item.CompletedAt.ToLocalTime().ToString("d", Localization.Culture), Describe(item.Period, item.Metric, item.Target)))];

    public bool HasCompletions => _goals.Completions.Count > 0;

    private StatisticsDescriber Describer => new(Library.Current, Localization);

    private StatisticsBoard Board => _preferences.Current.Statistics;

    private static DayOfWeek FirstDayOfWeek => CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;

    private DateRange Range => IsCustom
        ? new(_from, _to)
        : ListeningStatistics.RangeOf(_period, _insights.Today, _insights.Events.Count == 0 ? null : _insights.Events[0].DayIn(_insights.Zone), FirstDayOfWeek);

    public override void Dispose()
    {
        _history.Changed -= OnDataChanged;
        _preferences.Changed -= OnDataChanged;
        _goals.Changed -= OnDataChanged;
        _goals.Completed -= OnGoalCompleted;
        base.Dispose();
    }

    /// <param name="ranking">Şarkı sıralaması; tıklanan şarkı bitince sıradakiyle sürer.</param>
    public void Open(string subject, ChartPoint point, IReadOnlyList<ChartPoint> ranking)
    {
        if (point.Id is not { } id)
        {
            return;
        }

        switch (Enum.Parse<StatisticsSubject>(subject))
        {
            case StatisticsSubject.Artists:
                _navigation.OpenDetail(AppPage.Artist, id);
                break;
            case StatisticsSubject.Albums:
                _navigation.OpenDetail(AppPage.Album, id);
                break;
            case StatisticsSubject.Songs:
                _songs.Play([.. ranking.Select(item => item.Id).OfType<Guid>()], id, new(Core.Playback.QueueSourceKind.Statistics));
                break;
            case StatisticsSubject.Genres:
                _songPage.ShowGenre(id);
                _navigation.NavigateTo(AppPage.Library);
                break;
        }
    }

    public Task ReplaceAsync(StatisticsPanel panel, StatisticsPanel changed) =>
        SavePanelsAsync(panels => [.. panels.Select(item => item.Id == panel.Id ? changed : item)]);

    public Task MoveAsync(StatisticsPanel panel, int step) => SavePanelsAsync(panels =>
    {
        var items = panels.ToList();
        var (from, to) = (items.FindIndex(item => item.Id == panel.Id), items.FindIndex(item => item.Id == panel.Id) + step);
        if (from >= 0 && to >= 0 && to < items.Count)
        {
            (items[from], items[to]) = (items[to], items[from]);
        }

        return items;
    });

    public Task RemoveAsync(StatisticsPanel panel) => SavePanelsAsync(panels => [.. panels.Where(item => item.Id != panel.Id)]);

    protected override void Update()
    {
        var range = Range;
        var zone = _insights.Zone;
        var selected = ListeningStatistics.Select(_insights.Events, range, zone);
        var previousRange = ListeningStatistics.PreviousOf(_period, range);
        var previous = Board.ComparesPrevious && _period != StatisticsPeriod.All
            ? ListeningStatistics.Select(_insights.Events, previousRange, zone)
            : null;
        var totals = ListeningStatistics.TotalsOf(selected);
        var before = previous is null ? null : ListeningStatistics.TotalsOf(previous);
        var streak = ListeningStatistics.StreakOf(_insights.Events, _insights.Today, zone);
        Tiles = Tiles.Keep(
        [
            new(Localization["Stats_TotalTime"], Localization.Duration(totals.Time), Change(totals.Time.TotalSeconds, before?.Time.TotalSeconds)),
            new(Localization["Stats_Plays"], Number(totals.Plays), Change(totals.Plays, before?.Plays)),
            new(Localization["Stats_Songs"], Number(totals.Songs), Change(totals.Songs, before?.Songs)),
            new(Localization["Stats_Artists"], Number(totals.Artists), Change(totals.Artists, before?.Artists)),
            new(Localization["Stats_Streak"], Localization.Format("Stats_Days", streak.Current), Localization.Format("Stats_LongestStreak", streak.Longest)),
        ]);

        // Aynı grafiğin kartı yaşar; seçili nokta ve tablo görünümü arka plandaki yenilemede kaybolmaz.
        var cards = Board.Panels.Where(IsKnown).Select(panel => Cards.FirstOrDefault(card => card.Panel == panel && card.Language == Localization.Language && card.ReducesMotion == ReducesMotion)
            ?? new StatisticsCardViewModel(panel, this, Localization) { ShowsTable = Cards.FirstOrDefault(card => card.Panel.Id == panel.Id)?.ShowsTable ?? false }).ToList();
        cards.ForEach(card => card.Show(Build(card.Panel, selected, previous, range, previousRange)));
        Cards = Cards.Keep(cards);
    }

    [RelayCommand]
    private void OpenHistory() => _navigation.OpenDetail(AppPage.History, Guid.Empty);

    [RelayCommand]
    private Task ResetBoardAsync() => SaveAsync(board => board with { Panels = StatisticsBoard.DefaultPanels });

    [RelayCommand]
    private async Task AddCardAsync()
    {
        var form = new StatisticsCardFormViewModel(Localization);
        if (await _dialogs.ShowAsync(form))
        {
            await SavePanelsAsync(panels => [.. panels, form.ToPanel()]);
        }
    }

    [RelayCommand]
    private Task OpenYearAsync() => _dialogs.ShowAsync(new YearSummaryViewModel(Library.Current, _insights, Localization));

    [RelayCommand]
    private Task AddGoalAsync() => EditGoalAsync(null);

    [RelayCommand]
    private async Task EditGoalAsync(GoalRow? row)
    {
        var form = new GoalFormViewModel(row?.Goal, Localization, (period, metric, target) => row is null
            ? _goals.AddAsync(period, metric, target)
            : _goals.UpdateAsync(row.Goal.Id, period, metric, target));
        await _dialogs.ShowAsync(form);
    }

    [RelayCommand]
    private async Task RemoveGoalAsync(GoalRow row)
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            Localization["Confirm_RemoveGoalTitle"], Localization.Format("Confirm_RemoveGoalText", row.Title), Localization["Library_Delete"])))
        {
            await ReportAsync(_goals.RemoveAsync(row.Goal.Id));
        }
    }

    [RelayCommand]
    private async Task ClearCompletionsAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            Localization["Confirm_ClearGoalsTitle"], Localization["Confirm_ClearGoalsText"], Localization["Library_Delete"])))
        {
            await ReportAsync(_goals.ClearCompletionsAsync());
        }
    }

    private async Task ReportAsync(Task<bool> change)
    {
        if (!await change)
        {
            _notifications.ShowError(Localization["Error_SaveFailed"], isImportant: true);
        }
    }

    private static bool IsKnown(StatisticsPanel panel) =>
        Enum.TryParse<StatisticsSubject>(panel.Subject, out _) && Enum.TryParse<StatisticsMetric>(panel.Metric, out _)
        && StatisticsCardViewModel.KindsOf(panel.Subject).Contains(panel.Chart);

    private ChartData Build(
        StatisticsPanel panel, IReadOnlyList<ListeningEvent> selected, IReadOnlyList<ListeningEvent>? previous, DateRange range, DateRange previousRange)
    {
        var (subject, metric) = (Enum.Parse<StatisticsSubject>(panel.Subject), Enum.Parse<StatisticsMetric>(panel.Metric));
        var zone = _insights.Zone;
        var step = _step ?? ListeningStatistics.DefaultStepOf(range);

        // Çok uzun aralıkta saatlik çizim okunmaz ve yavaştır.
        step = step == StatisticsStep.Hour && range.Days > 7 ? StatisticsStep.Day : step == StatisticsStep.Day && range.Days > 400 ? StatisticsStep.Month : step;
        var points = subject switch
        {
            StatisticsSubject.OverTime => ListeningStatistics.OverTime(selected, range, step, metric, zone, FirstDayOfWeek),
            StatisticsSubject.HourOfDay => ListeningStatistics.ByHour(selected, metric, zone),
            StatisticsSubject.Weekday => ListeningStatistics.ByWeekday(selected, metric, zone, FirstDayOfWeek),
            _ => ListeningStatistics.Top(selected, subject, metric, Library.Current, TopCount),
        };
        IReadOnlyList<double>? comparison = previous is null ? null : subject switch
        {
            StatisticsSubject.OverTime => [.. ListeningStatistics.OverTime(previous, previousRange, step, metric, zone, FirstDayOfWeek).Select(point => point.Value)],
            StatisticsSubject.HourOfDay => [.. ListeningStatistics.ByHour(previous, metric, zone).Select(point => point.Value)],
            StatisticsSubject.Weekday => [.. ListeningStatistics.ByWeekday(previous, metric, zone, FirstDayOfWeek).Select(point => point.Value)],
            _ => null,
        };
        var describer = Describer;
        return new ChartData([.. points.Select(point => describer.Describe(point, subject, step))], metric == StatisticsMetric.Time, describer.Formatter(metric))
        {
            Comparison = comparison, ComparisonLabel = Localization["Stats_Previous"], OtherLabel = Localization["Stats_Other"],
        };
    }

    private string Number(double value) => value.ToString("N0", Localization.Culture);

    private string Change(double value, double? before) => before switch
    {
        null => "",
        0 => value > 0 ? Localization["Stats_NewData"] : Localization["Stats_NoChange"],
        { } old when Math.Abs(value - old) < 0.5 => Localization["Stats_NoChange"],
        { } old => Localization.Format(value > old ? "Stats_Up" : "Stats_Down", Math.Abs((value - old) / old)),
    };

    private GoalRow ToRow(Goal goal)
    {
        var progress = _goals.ProgressOf(goal);
        return new(goal, Describe(goal.Period, goal.Metric, goal.Target), Localization.Format("Goal_Progress", progress.Value, goal.Target), progress.Ratio, progress.IsDone);
    }

    private string Describe(GoalPeriod period, GoalMetric metric, int target) =>
        Localization.Format("Goal_Title", Localization[$"Goal_Period{period}"], Localization.Format($"Goal_Target{metric}", target));

    private void SetRange(DateTime? from, DateTime? to)
    {
        if (from is not { } first || to is not { } last || IsRefreshing)
        {
            return;
        }

        var (start, end) = (DateOnly.FromDateTime(first), DateOnly.FromDateTime(last));
        (_from, _to) = start <= end ? (start, end) : (end, start);
        Refresh();
    }

    private Task SavePanelsAsync(Func<IReadOnlyList<StatisticsPanel>, IReadOnlyList<StatisticsPanel>> change) =>
        SaveAsync(board => board with { Panels = change(board.Panels) });

    private Task SaveAsync(Func<StatisticsBoard, StatisticsBoard> change) =>
        _preferences.UpdateAsync(current => current with { Statistics = change(current.Statistics) });

    private IReadOnlyList<Choice<T>> Choices<T>(string prefix)
        where T : struct, Enum => [.. Enum.GetValues<T>().Select(value => new Choice<T>(value, Localization[$"{prefix}{value}"]))];

    private void OnDataChanged(object? sender, EventArgs e) => RefreshIfActive();

    private void OnGoalCompleted(object? sender, Goal goal)
    {
        if (Board.CelebratesGoals)
        {
            _notifications.ShowInfo(Localization.Format("Goal_Celebrate", Describe(goal.Period, goal.Metric, goal.Target)));
        }
    }
}

/// <summary>Panoya yeni grafik.</summary>
public sealed partial class StatisticsCardFormViewModel(LocalizationService localization) : DialogViewModel(localization["Stats_AddCard"])
{
    public IReadOnlyList<Choice<StatisticsSubject>> Subjects { get; } =
        [.. Enum.GetValues<StatisticsSubject>().Select(value => new Choice<StatisticsSubject>(value, localization[$"Stats_Subject{value}"]))];

    public IReadOnlyList<Choice<StatisticsMetric>> Metrics { get; } =
        [.. Enum.GetValues<StatisticsMetric>().Select(value => new Choice<StatisticsMetric>(value, localization[$"Stats_Metric{value}"]))];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Charts))]
    public partial int SubjectIndex { get; set; }

    [ObservableProperty]
    public partial int MetricIndex { get; set; }

    [ObservableProperty]
    public partial int ChartIndex { get; set; }

    public IReadOnlyList<Choice<ChartKind>> Charts =>
        [.. StatisticsCardViewModel.KindsOf($"{Subjects[Math.Max(0, SubjectIndex)].Value}").Select(kind => new Choice<ChartKind>(kind, localization[$"Chart_{kind}"]))];

    public StatisticsPanel ToPanel() => new(
        Guid.NewGuid(), $"{Subjects[SubjectIndex].Value}", $"{Metrics[MetricIndex].Value}", Charts[Math.Max(0, ChartIndex)].Value);

    partial void OnSubjectIndexChanged(int value) => ChartIndex = 0;

    [RelayCommand]
    private void Add() => Close(accepted: true);
}

public sealed partial class GoalFormViewModel : DialogViewModel
{
    private readonly LocalizationService _localization;
    private readonly Func<GoalPeriod, GoalMetric, int, Task<bool>> _save;

    public GoalFormViewModel(Goal? existing, LocalizationService localization, Func<GoalPeriod, GoalMetric, int, Task<bool>> save)
        : base(localization[existing is null ? "Goal_Add" : "Goal_Edit"])
    {
        _localization = localization;
        _save = save;
        Periods = [.. Enum.GetValues<GoalPeriod>().Select(value => localization[$"Goal_Period{value}"])];
        Metrics = [.. Enum.GetValues<GoalMetric>().Select(value => localization[$"Goal_Metric{value}"])];
        PeriodIndex = (int)(existing?.Period ?? GoalPeriod.Daily);
        MetricIndex = (int)(existing?.Metric ?? GoalMetric.Minutes);
        Target = (existing?.Target ?? 30).ToString(CultureInfo.CurrentCulture);
    }

    public IReadOnlyList<string> Periods { get; }

    public IReadOnlyList<string> Metrics { get; }

    [ObservableProperty]
    public partial int PeriodIndex { get; set; }

    [ObservableProperty]
    public partial int MetricIndex { get; set; }

    [ObservableProperty]
    public partial string? Target { get; set; }

    [ObservableProperty]
    public partial string? Error { get; private set; }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!int.TryParse(Target, NumberStyles.Integer, CultureInfo.CurrentCulture, out var target) || target is <= 0 or > Goal.MaxTarget)
        {
            Error = _localization.Format("Goal_InvalidTarget", Goal.MaxTarget);
            return;
        }

        if (await _save((GoalPeriod)PeriodIndex, (GoalMetric)MetricIndex, target))
        {
            Close(accepted: true);
        }
        else
        {
            Error = _localization["Error_SaveFailed"];
        }
    }
}

/// <summary>Seçilen yılın özeti.</summary>
public sealed partial class YearSummaryViewModel : DialogViewModel
{
    private readonly LibraryData _library;
    private readonly ListeningInsights _insights;
    private readonly LocalizationService _localization;

    public YearSummaryViewModel(LibraryData library, ListeningInsights insights, LocalizationService localization)
        : base(localization["Year_Title"])
    {
        _library = library;
        _insights = insights;
        _localization = localization;
        Years = [.. insights.Events.Select(item => item.DayIn(insights.Zone).Year).Append(insights.Today.Year).Distinct().OrderDescending()];
        Year = Years[0];
        Show();
    }

    public IReadOnlyList<int> Years { get; }

    [ObservableProperty]
    public partial int Year { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<StatisticsTile> Tiles { get; private set; } = [];

    /// <summary>En çok dinlenen şarkı, sanatçı, albüm ve türler; her biri "1. Ad" satırlarıyla.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<KeyValuePair<string, string>> Tops { get; private set; } = [];

    [ObservableProperty]
    public partial ChartData? Months { get; private set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; private set; }

    partial void OnYearChanged(int value) => Show();

    private void Show()
    {
        if (_insights is null)
        {
            return;
        }

        var culture = _localization.Culture;
        var range = new DateRange(new(Year, 1, 1), new(Year, 12, 31));
        var selected = ListeningStatistics.Select(_insights.Events, range, _insights.Zone);
        IsEmpty = selected.Count == 0;
        var totals = ListeningStatistics.TotalsOf(selected);
        var streak = ListeningStatistics.StreakOf(selected, _insights.Today, _insights.Zone);
        var months = ListeningStatistics.OverTime(selected, range, StatisticsStep.Month, StatisticsMetric.Time, _insights.Zone, DayOfWeek.Monday);
        var days = selected.GroupBy(item => item.DayIn(_insights.Zone))
            .Select(group => (Day: group.Key, Time: TimeSpan.FromTicks(group.Sum(item => item.Listened.Ticks)))).OrderByDescending(item => item.Time).ToList();
        Tiles =
        [
            new(_localization["Stats_TotalTime"], _localization.Duration(totals.Time), ""),
            new(_localization["Stats_Plays"], totals.Plays.ToString("N0", culture), ""),
            new(_localization["Stats_Artists"], totals.Artists.ToString("N0", culture), ""),
            new(_localization["Year_LongestStreak"], _localization.Format("Stats_Days", streak.Longest), ""),
            new(_localization["Year_BusiestDay"], days.Count == 0 ? "—" : days[0].Day.ToString("d MMMM", culture), days.Count == 0 ? "" : _localization.Duration(days[0].Time)),
        ];
        var describer = new StatisticsDescriber(_library, _localization);
        Tops = [Top(StatisticsSubject.Songs), Top(StatisticsSubject.Artists), Top(StatisticsSubject.Albums), Top(StatisticsSubject.Genres)];
        Months = new ChartData(
            [.. months.Select(point => new ChartPoint(point.At!.Value.ToString("MMM", culture), point.At.Value.ToString("MMMM", culture), point.Value))],
            IsTime: true, value => _localization.Duration(TimeSpan.FromSeconds(value)));

        KeyValuePair<string, string> Top(StatisticsSubject subject)
        {
            var items = ListeningStatistics.Top(selected, subject, StatisticsMetric.Time, _library, 5).Select((point, i) => $"{i + 1}. {describer.NameOf(subject, point.Id!.Value)}").ToList();
            return new(_localization[$"Year_Top{subject}"], items.Count == 0 ? "—" : string.Join("\n", items));
        }
    }
}
