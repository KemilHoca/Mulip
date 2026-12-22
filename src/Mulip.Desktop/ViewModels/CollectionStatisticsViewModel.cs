using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Core.Listening;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <param name="Detail">Dinlenme sayısı ve süresi veya son dinleme zamanı.</param>
public sealed record ListenedSong(Guid Id, string Title, string Detail);

/// <summary>
/// Sanatçı, albüm ve liste sayfalarındaki dinleme istatistikleri (Belge 01 §8). Şarkıların bugünkü üyeliğine göre, bölüm
/// açıkken hesaplanır; sanatçıda birincil ve konuk olduğu şarkılar eşit sayılır.
/// </summary>
public sealed partial class CollectionStatisticsViewModel(
    ListeningInsights insights, LibraryService library, PreferencesService preferences, LocalizationService localization, Action<Guid> play)
    : ObservableObject
{
    private const int ListLength = 5;

    private IReadOnlyCollection<Guid> _songs = [];
    private StatisticsStep _step = StatisticsStep.Day;
    private bool _isRefreshing;

    [ObservableProperty]
    public partial bool IsExpanded { get; set; }

    /// <summary>"En çok" ve "son dinlenenler" listeleri; şarkının kendi sayfasında tek satır olacakları için gizlidir.</summary>
    public bool ShowsSongs { get; init; } = true;

    /// <summary>Hiç dinlenmemişse bölüm görünmez.</summary>
    [ObservableProperty]
    public partial bool HasAny { get; private set; }

    [ObservableProperty]
    public partial ChartData? Data { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<ListenedSong> MostPlayed { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<ListenedSong> LastPlayed { get; private set; } = [];

    public bool ReducesMotion => preferences.Current.ReduceMotion;

    public IReadOnlyList<Choice<StatisticsStep>> Steps =>
        [.. new[] { StatisticsStep.Day, StatisticsStep.Week, StatisticsStep.Month, StatisticsStep.Year }
            .Select(step => new Choice<StatisticsStep>(step, localization[$"Detail_Step{step}"]))];

    public Choice<StatisticsStep>? SelectedStep
    {
        get => Steps.First(choice => choice.Value == _step);
        set
        {
            if (value is not null && !_isRefreshing && value.Value != _step)
            {
                _step = value.Value;
                Refresh();
            }
        }
    }

    public void Show(IReadOnlyCollection<Guid> songs)
    {
        _songs = songs;
        HasAny = songs.Any(id => insights.Songs.ContainsKey(id));
        Refresh();
    }

    partial void OnIsExpandedChanged(bool value) => Refresh();

    [RelayCommand]
    private void Play(ListenedSong song) => play(song.Id);

    private void Refresh()
    {
        if (!IsExpanded || !HasAny)
        {
            return;
        }

        _isRefreshing = true;
        try
        {
            var ids = _songs.ToHashSet();
            IReadOnlyList<ListeningEvent> events = [.. insights.Events.Where(item => ids.Contains(item.SongId))];
            var index = LibraryIndex.Of(library.Current);
            MostPlayed =
            [
                .. ids.Select(id => (Id: id, Listening: insights.Songs.GetValueOrDefault(id))).Where(item => item.Listening is { Plays: > 0 })
                    .OrderByDescending(item => item.Listening!.Plays).ThenByDescending(item => item.Listening!.Time).Take(ListLength)
                    .Select(item => new ListenedSong(item.Id, index.Songs[item.Id].Title, localization.Format(
                        "Detail_Plays", item.Listening!.Plays, localization.Duration(item.Listening.Time)))),
            ];
            LastPlayed =
            [
                .. ids.Select(id => (Id: id, Listening: insights.Songs.GetValueOrDefault(id))).Where(item => item.Listening is not null)
                    .OrderByDescending(item => item.Listening!.LastAt).Take(ListLength)
                    .Select(item => new ListenedSong(item.Id, index.Songs[item.Id].Title,
                        TimeZoneInfo.ConvertTime(item.Listening!.LastAt, insights.Zone).ToString("d MMMM yyyy HH:mm", localization.Culture))),
            ];

            var firstDayOfWeek = CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
            var range = RangeOf(_step, insights.Today, events.Min(item => item.DayIn(insights.Zone)));
            var points = ListeningStatistics.OverTime(
                ListeningStatistics.Select(events, range, insights.Zone), range, _step, StatisticsMetric.Time, insights.Zone, firstDayOfWeek);
            var describer = new StatisticsDescriber(library.Current, localization);
            Data = new ChartData(
                [.. points.Select(point => describer.Describe(point, StatisticsSubject.OverTime, _step))], IsTime: true, describer.Formatter(StatisticsMetric.Time));
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _isRefreshing = false;
        }
    }

    /// <summary>Son 30 gün, 26 hafta, 12 ay veya ilk dinlemeden beri bütün yıllar.</summary>
    internal static DateRange RangeOf(StatisticsStep step, DateOnly today, DateOnly first) => step switch
    {
        StatisticsStep.Day => new(today.AddDays(-29), today),
        StatisticsStep.Week => new(today.AddDays(-7 * 25), today),
        StatisticsStep.Month => new(new DateOnly(today.Year, today.Month, 1).AddMonths(-11), today),
        _ => new(new DateOnly(Math.Min(first.Year, today.Year), 1, 1), today),
    };
}
