using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Playback;
using Mulip.Application.Workspaces;
using Mulip.Core.Listening;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Günün başlığı.</summary>
public sealed record HistoryDay(string Title)
{
    /// <summary>Ekran okuyucu satırı bu adla okur.</summary>
    public override string ToString() => Title;
}

/// <param name="Listened">Gerçek dinleme süresi.</param>
/// <param name="CanPlay">Şarkı hâlâ kütüphanede ve dosyası var.</param>
public sealed record HistoryRow(
    Guid Id, Guid SongId, string Title, LinkedText Artist, LinkedText Album, string Time, string Listened, bool IsCounted, bool CanPlay, ArtworkSource? Artwork)
{
    /// <summary>Ekran okuyucu satırı bu adla okur.</summary>
    public override string ToString() => $"{Title}, {Artist.Text}, {Time}";

    /// <summary>Şarkının adı; şarkı hâlâ kütüphanedeyse sayfasını açar.</summary>
    public LinkedText TitleLink => LinkedText.Of(Title, new(AppPage.Song, SongId));
}

public enum HistoryRange
{
    All,
    Today,
    Week,
    Month,
    Year,
    Custom,
}

/// <summary>Dinleme geçmişi: en yeni üstte, gün başlıklarıyla. Sıra değiştirilemez (Belge 01 §14).</summary>
public sealed partial class HistoryViewModel : LibraryPageViewModel
{
    private const int PageSize = 500;

    private readonly ListeningHistory _history;
    private readonly IWorkspace _workspace;
    private readonly NavigationService _navigation;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly PlaybackService _playback;
    private readonly TimeProvider _clock;
    private HistoryRange _range;
    private Guid? _artistId;
    private Guid? _albumId;
    private DateOnly _from;
    private DateOnly _to;
    private int _limit = PageSize;
    private (IReadOnlyList<ListeningEvent>? Events, Core.Preferences.UiLanguage Language) _optionsOf;

    public HistoryViewModel(
        LibraryService library, LocalizationService localization, ListeningHistory history, IWorkspace workspace, NavigationService navigation,
        DialogService dialogs, NotificationService notifications, PlaybackService playback, TimeProvider clock)
        : base(library, localization)
    {
        _history = history;
        _workspace = workspace;
        _navigation = navigation;
        _dialogs = dialogs;
        _notifications = notifications;
        _playback = playback;
        _clock = clock;
        _from = _to = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        _history.Changed += OnHistoryChanged;
    }

    /// <summary>Gün başlıkları ve dinlemeler.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<object> Items { get; private set; } = [];

    public bool IsEmpty => _history.Events.Count == 0;

    public bool HasNoResults => !IsEmpty && Items.Count == 0;

    [ObservableProperty]
    public partial bool HasMore { get; private set; }

    [ObservableProperty]
    public partial string CountText { get; private set; } = "";

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    public IReadOnlyList<Choice<HistoryRange>> Ranges =>
        [.. Enum.GetValues<HistoryRange>().Select(range => new Choice<HistoryRange>(range, Localization[$"History_Range{range}"]))];

    public Choice<HistoryRange>? SelectedRange
    {
        get => Ranges.First(choice => choice.Value == _range);
        set => Change(value is not null && value.Value != _range, () => _range = value!.Value);
    }

    public bool IsCustom => _range == HistoryRange.Custom;

    public DateTime? From
    {
        get => _from.ToDateTime(TimeOnly.MinValue);
        set => Change(value is not null, () => _from = DateOnly.FromDateTime(value!.Value));
    }

    public DateTime? To
    {
        get => _to.ToDateTime(TimeOnly.MinValue);
        set => Change(value is not null, () => _to = DateOnly.FromDateTime(value!.Value));
    }

    /// <summary>Geçmişte adı geçen sanatçılar; profili silinmiş olanlar da seçilebilir.</summary>
    public IReadOnlyList<Choice<Guid?>> Artists { get; private set; } = [];

    public Choice<Guid?>? SelectedArtist
    {
        get => Artists.FirstOrDefault(choice => choice.Value == _artistId) ?? Artists.FirstOrDefault();
        set => Change(value is not null && value.Value != _artistId, () => _artistId = value!.Value);
    }

    public IReadOnlyList<Choice<Guid?>> Albums { get; private set; } = [];

    public Choice<Guid?>? SelectedAlbum
    {
        get => Albums.FirstOrDefault(choice => choice.Value == _albumId) ?? Albums.FirstOrDefault();
        set => Change(value is not null && value.Value != _albumId, () => _albumId = value!.Value);
    }

    /// <summary>Listede seçili dinlemeler; görünüm bildirir.</summary>
    public IReadOnlyList<HistoryRow> Selected
    {
        get;
        set
        {
            field = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasSelection));
            DeleteSelectedCommand.NotifyCanExecuteChanged();
        }
    } = [];

    public bool HasSelection => Selected.Count > 0;

    public override void Dispose()
    {
        _history.Changed -= OnHistoryChanged;
        base.Dispose();
    }

    protected override void Update()
    {
        if (_optionsOf != (_history.Events, Localization.Language))
        {
            _optionsOf = (_history.Events, Localization.Language);
            Artists = Options("History_AllArtists", _history.Events.SelectMany(item => item.Song.Guests.Prepend(item.Song.Artist)));
            Albums = Options("History_AllAlbums", _history.Events.Select(item => item.Song.Album).OfType<NamedId>());
        }

        var zone = _clock.LocalTimeZone;
        var culture = Localization.Culture;
        var today = DateOnly.FromDateTime(_clock.GetLocalNow().DateTime);
        var range = RangeOf(today);
        var matches = _history.Events.Reverse().Where(item =>
            (range is not { } days || days.Contains(item.DayIn(zone)))
            && (_artistId is null || item.Song.Artist.Id == _artistId || item.Song.Guests.Any(guest => guest.Id == _artistId))
            && (_albumId is null || item.Song.Album?.Id == _albumId)
            && LibraryQueries.NameContains(item.Song.Title, SearchText)).ToList();

        var items = new List<object>();
        DateOnly? day = null;
        foreach (var item in matches.Take(_limit))
        {
            if (item.DayIn(zone) is var current && current != day)
            {
                day = current;
                items.Add(new HistoryDay(current == today ? Localization["History_Today"]
                    : current == today.AddDays(-1) ? Localization["History_Yesterday"]
                    : current.ToString("D", culture)));
            }

            var song = Index.Songs.GetValueOrDefault(item.SongId);
            items.Add(new HistoryRow(
                item.Id, item.SongId, item.Song.Title, LinkedText.Of(NameOf(item.Song.Artist), new(AppPage.Artist, item.Song.Artist.Id)),
                item.Song.Album is { } album ? LinkedText.Of(album.Name, new(AppPage.Album, album.Id)) : LinkedText.Of(item.Song.Title, new(AppPage.Song, item.SongId)),
                TimeZoneInfo.ConvertTime(item.StartedAt, zone).ToString("t", culture), Localization.Clock(item.Listened), item.IsCounted(),
                song is not null && _playback.HasFile(item.SongId), ArtworkSource.From(_workspace.Artwork, song?.ArtworkId)));
        }

        Items = Items.Keep(items);
        HasMore = matches.Count > _limit;
        CountText = Localization.Format("History_Count", matches.Count, Localization.Duration(TimeSpan.FromTicks(matches.Sum(item => item.Listened.Ticks))));
    }

    partial void OnSearchTextChanged(string? value) => Change(true, () => { });

    [RelayCommand]
    private void ShowMore()
    {
        _limit += PageSize;
        Refresh();
    }

    [RelayCommand]
    private void ClearFilters()
    {
        (_range, _artistId, _albumId) = (HistoryRange.All, null, null);
        SearchText = "";
        Refresh();
    }

    [RelayCommand]
    private void Play(HistoryRow row)
    {
        if (row.CanPlay)
        {
            _playback.PlayFrom([row.SongId], row.SongId, new(Core.Playback.QueueSourceKind.History));
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task DeleteSelectedAsync() => DeleteAsync(Selected.Select(row => row.Id).ToHashSet());

    /// <summary>Şarkılar, sanatçılar ve dosyalar etkilenmez; istatistikler yeniden hesaplanır.</summary>
    [RelayCommand]
    private async Task DeleteAllAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            Localization["Confirm_ClearHistoryTitle"], Localization.Format("Confirm_ClearHistoryText", _history.Events.Count), Localization["Library_Delete"])))
        {
            await DeleteAsync(_history.Events.Select(item => item.Id).ToHashSet());
        }
    }

    private async Task DeleteAsync(HashSet<Guid> ids)
    {
        var removed = await _history.RemoveAsync(ids);
        if (removed.Count == 0)
        {
            return;
        }

        // Yazılamayan geçmiş kaybolmaz, sonraki kayıtta yeniden denenir; bu yüzden adım her zaman başarılıdır.
        await Library.AddOutsideStepAsync(LibraryOperation.DeleteHistory, removed.Count, async () =>
        {
            await _history.RestoreAsync(removed);
            return true;
        }, async () =>
        {
            await _history.RemoveAsync(ids);
            return true;
        });
        _notifications.ShowUndo(Localization.Format("Message_HistoryDeleted", removed.Count));
    }

    private DateRange? RangeOf(DateOnly today) => _range switch
    {
        HistoryRange.All => null,
        HistoryRange.Custom => _from <= _to ? new(_from, _to) : new(_to, _from),
        _ => ListeningStatistics.RangeOf(
            _range switch { HistoryRange.Today => StatisticsPeriod.Day, HistoryRange.Week => StatisticsPeriod.Week, HistoryRange.Month => StatisticsPeriod.Month, _ => StatisticsPeriod.Year },
            today, null, CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek),
    };

    /// <summary>Korumalı "Unknown Artist" adı seçili dilde yazılır.</summary>
    private string NameOf(NamedId artist) => artist.Id == Core.Library.Artist.Unknown.Id ? Localization.NameOf(Core.Library.Artist.Unknown) : artist.Name;

    private IReadOnlyList<Choice<Guid?>> Options(string allKey, IEnumerable<NamedId> names) =>
    [
        new(null, Localization[allKey]),
        .. names.DistinctBy(item => item.Id).Select(item => new Choice<Guid?>(item.Id, NameOf(item))).OrderBy(choice => choice.Label, StringComparer.CurrentCultureIgnoreCase),
    ];

    private void Change(bool isChanged, Action change)
    {
        if (isChanged && !IsRefreshing)
        {
            change();
            _limit = PageSize;
            Refresh();
        }
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => RefreshIfActive();
}
