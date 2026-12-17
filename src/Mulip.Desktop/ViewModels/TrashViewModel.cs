using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

public enum TrashKind
{
    Song,
    Artist,
    Album,
    Playlist,
    Image,
    Video,
    Canvas,
    Lyrics,
}

public enum TrashSort
{
    Newest,
    Oldest,
    Name,
    Artist,
}

/// <param name="Detail">Şarkıda sanatçı, albümde şarkı sayısı, görselde ait olduğu kayıt.</param>
public sealed partial class TrashRow(Guid id, TrashKind kind, string title, string detail, string deletedAt, string daysLeft) : ObservableObject
{
    public Guid Id { get; } = id;

    public TrashKind Kind { get; } = kind;

    public string Title { get; } = title;

    public string Detail { get; } = detail;

    public string DeletedAt { get; } = deletedAt;

    public string DaysLeft { get; } = daysLeft;

    public ArtworkSource? Artwork { get; init; }

    [ObservableProperty]
    public partial bool IsChecked { get; set; }
}

public sealed partial class TrashViewModel : PageViewModel, IDisposable
{
    private readonly LibraryService _library;
    private readonly IWorkspace _workspace;
    private readonly DialogService _dialogs;
    private readonly NotificationService _notifications;
    private readonly LocalizationService _localization;
    private readonly TimeProvider _clock;
    private readonly LyricsActions _lyrics;
    private HashSet<Guid> _checked = [];
    private TrashKind? _kind;
    private TrashSort _sort;
    private bool _isRefreshing;

    public TrashViewModel(
        LibraryService library,
        IWorkspace workspace,
        DialogService dialogs,
        NotificationService notifications,
        LocalizationService localization,
        TimeProvider clock,
        LyricsActions lyrics)
    {
        _lyrics = lyrics;
        _library = library;
        _workspace = workspace;
        _dialogs = dialogs;
        _notifications = notifications;
        _localization = localization;
        _clock = clock;

        _library.Changed += (_, _) => Refresh();
        _localization.LanguageChanged += OnLanguageChanged;
        Refresh();
    }

    public void Dispose() => _localization.LanguageChanged -= OnLanguageChanged;

    private void OnLanguageChanged(object? sender, EventArgs e) => Refresh();

    /// <summary>Filtreye uyan öğeler; varsayılan olarak en yeni silinen üsttedir.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<TrashRow> Items { get; private set; } = [];

    public bool IsEmpty => !_library.Current.AllTrash().Any();

    public bool HasNoResults => !IsEmpty && Items.Count == 0;

    private bool HasItems => !IsEmpty;

    public string InfoText => _library.RetentionDays == 0
        ? _localization["Trash_InfoUnlimited"]
        : _localization.Format("Trash_Info", _library.RetentionDays);

    public int CheckedCount => Items.Count(item => item.IsChecked);

    public bool HasChecked => CheckedCount > 0;

    public string CheckedText => _localization.Format("Library_SelectedCount", CheckedCount);

    public bool AreAllChecked
    {
        get => Items.Count > 0 && CheckedCount == Items.Count;
        set
        {
            foreach (var item in Items)
            {
                item.IsChecked = value;
            }
        }
    }

    [ObservableProperty]
    public partial string? SearchText { get; set; } = "";

    public IReadOnlyList<Choice<TrashKind?>> Kinds =>
    [
        new(null, _localization["Trash_AllKinds"]),
        .. Enum.GetValues<TrashKind>().Select(kind => new Choice<TrashKind?>(kind, _localization[$"Trash_Kind{kind}"])),
    ];

    public Choice<TrashKind?>? SelectedKind
    {
        get => Kinds.First(choice => choice.Value == _kind);
        set
        {
            if (value is not null && !_isRefreshing && value.Value != _kind)
            {
                _kind = value.Value;
                Refresh();
            }
        }
    }

    public IReadOnlyList<Choice<TrashSort>> Sorts =>
        [.. Enum.GetValues<TrashSort>().Select(sort => new Choice<TrashSort>(sort, _localization[$"Trash_Sort{sort}"]))];

    public Choice<TrashSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == _sort);
        set
        {
            if (value is not null && !_isRefreshing && value.Value != _sort)
            {
                _sort = value.Value;
                Refresh();
            }
        }
    }

    partial void OnSearchTextChanged(string? value) => Refresh();

    [RelayCommand]
    private Task RestoreAsync(TrashRow row) => RestoreItemsAsync([row]);

    [RelayCommand(CanExecute = nameof(HasChecked))]
    private Task RestoreCheckedAsync() => RestoreItemsAsync([.. Items.Where(item => item.IsChecked)]);

    [RelayCommand]
    private Task DeletePermanentlyAsync(TrashRow row) => DeleteItemsAsync([row]);

    [RelayCommand(CanExecute = nameof(HasChecked))]
    private Task DeleteCheckedAsync() => DeleteItemsAsync([.. Items.Where(item => item.IsChecked)]);

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task EmptyTrashAsync()
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization["Confirm_EmptyTitle"],
            _localization.Format("Confirm_EmptyText", _library.Current.AllTrash().Count()),
            _localization["Trash_EmptyAll"])))
        {
            await ReportAsync(await _library.EmptyTrashAsync(), _ => _localization["Message_TrashEmptied"], canUndo: false);
        }
    }

    private async Task RestoreItemsAsync(IReadOnlyList<TrashRow> rows) => await ReportAsync(
        await _library.RestoreAsync([.. rows.Select(row => row.Id)]),
        result =>
        {
            // Tek öğede ne olduğu, çoğunda kaç öğenin döndüğü söylenir; yerine konamayan bağlar ayrıca bildirilir.
            var text = rows.Count > 1 ? _localization.Format("Message_RestoredMany", result.Count)
                : _localization.Format(result.ArtistWasMissing ? "Message_RestoredUnknown" : "Message_Restored", rows[0].Title);
            return result.Skipped > 0 ? $"{text} {_localization.Format("Message_RestoreSkipped", result.Skipped)}" : text;
        },
        canUndo: true);

    private async Task DeleteItemsAsync(IReadOnlyList<TrashRow> rows)
    {
        if (await _dialogs.ShowAsync(new ConfirmDialogViewModel(
            _localization[rows.Count == 1 ? "Confirm_DeleteTitle" : "Confirm_DeleteManyTitle"],
            rows.Count == 1
                ? _localization.Format("Confirm_DeleteText", rows[0].Title)
                : _localization.Format("Confirm_DeleteManyText", rows.Count),
            _localization["Trash_DeletePermanently"])))
        {
            await ReportAsync(
                await _library.DeletePermanentlyAsync([.. rows.Select(row => row.Id)]),
                result => rows.Count == 1
                    ? _localization.Format("Message_Deleted", rows[0].Title)
                    : _localization.Format("Message_DeletedMany", result.Count),
                canUndo: false);
        }
    }

    private async Task ReportAsync(LibraryResult result, Func<LibraryResult, string> describe, bool canUndo)
    {
        if (!result.Succeeded)
        {
            if (result.Error == LibraryError.ChangedOutside)
            {
                await _library.LoadAsync();
            }

            _notifications.ShowError(_localization[$"Error_{result.Error}"], isImportant: result.Error is LibraryError.SaveFailed or LibraryError.ChangedOutside);
        }
        else if (canUndo)
        {
            _notifications.ShowUndo(describe(result));
        }
        else
        {
            _notifications.ShowInfo(describe(result));
        }
    }

    private static object Shown(TrashRow row) => (row.Id, row.Kind, row.Title, row.Detail, row.DeletedAt, row.DaysLeft, row.Artwork);

    private void Refresh()
    {
        _isRefreshing = true;
        try
        {
            _checked = [.. Items.Where(item => item.IsChecked).Select(item => item.Id)];
            var rows = _library.Current.AllTrash()
                .Select(item => (Item: item, Row: ToRow(item)))
                .Where(pair => (_kind is null || pair.Row.Kind == _kind)
                    && (LibraryQueries.NameContains(pair.Row.Title, SearchText) || LibraryQueries.NameContains(pair.Row.Detail, SearchText)));
            IReadOnlyList<TrashRow> fresh =
            [
                .. (_sort switch
                {
                    TrashSort.Oldest => rows.OrderBy(pair => pair.Item.DeletedAt),
                    TrashSort.Name => rows.OrderBy(pair => pair.Row.Title, StringComparer.CurrentCultureIgnoreCase),
                    TrashSort.Artist => rows.OrderBy(pair => ArtistOf(pair.Item) is null)
                        .ThenBy(pair => ArtistOf(pair.Item), StringComparer.CurrentCultureIgnoreCase)
                        .ThenBy(pair => pair.Row.Title, StringComparer.CurrentCultureIgnoreCase),
                    _ => rows.OrderByDescending(pair => pair.Item.DeletedAt),
                }).Select(pair => pair.Row),
            ];

            // Çöp değişmediyse satırlar aynı kalır; arka plandaki kayıt, yapılan tıklamayı düşürmez.
            if (!fresh.Select(Shown).SequenceEqual(Items.Select(Shown)))
            {
                Items = fresh;
                foreach (var row in Items)
                {
                    row.IsChecked = _checked.Contains(row.Id);
                    row.PropertyChanged += (_, _) => NotifyChecked();
                }
            }

            // Açılır kutular bu sırada eski seçimi geri yazabilir; bildirim de korumanın içindedir.
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            _isRefreshing = false;
        }

        EmptyTrashCommand.NotifyCanExecuteChanged();
        NotifyChecked();
    }

    private void NotifyChecked()
    {
        OnPropertyChanged(nameof(CheckedCount));
        OnPropertyChanged(nameof(HasChecked));
        OnPropertyChanged(nameof(CheckedText));
        OnPropertyChanged(nameof(AreAllChecked));
        RestoreCheckedCommand.NotifyCanExecuteChanged();
        DeleteCheckedCommand.NotifyCanExecuteChanged();
    }

    /// <returns>Şarkının, sözün veya sanatçının adı; albüm ve liste gibi tek sanatçısı olmayanlarda <c>null</c>, onlar sona kalır.</returns>
    private string? ArtistOf(ITrashItem item)
    {
        var library = _library.Current;
        return item switch
        {
            TrashedSong song => _localization.NameOf(LibraryQueries.ArtistOf(library, song)),
            TrashedArtist artist => artist.Artist.Name,
            TrashedCanvas canvas => ArtistOfSong(canvas.Canvas.SongId),
            TrashedLyrics lyrics => ArtistOfSong(lyrics.Lyrics.SongId),
            _ => null,
        };

        string? ArtistOfSong(Guid songId) =>
            LibraryIndex.Of(library).Songs.ContainsKey(songId) ? _localization.NameOf(LibraryIndex.Of(library).PrimaryArtistOf(songId)) : null;
    }

    private TrashRow ToRow(ITrashItem item)
    {
        var library = _library.Current;
        var (kind, title, detail, artwork) = item switch
        {
            TrashedSong song => (TrashKind.Song, song.Song.Title, _localization.NameOf(LibraryQueries.ArtistOf(library, song)), song.Song.ArtworkId),
            TrashedArtist artist => (TrashKind.Artist, artist.Artist.Name, _localization.Format("Library_Count", artist.Songs.Count),
                artist.Images.FirstOrDefault(image => image.Id == artist.Artist.PhotoId)?.ArtworkId),
            TrashedAlbum album => (TrashKind.Album, album.Album.Title, _localization.Format("Library_Count", album.Tracks.Count), album.Album.ArtworkId),
            TrashedPlaylist playlist => (TrashKind.Playlist, playlist.Playlist.Name,
                _localization.Format("Library_Count", playlist.Tracks.Count), playlist.Playlist.ArtworkId),
            TrashedImage image => (TrashKind.Image, _localization[$"Trash_Image{image.Owner}"], OwnerOf(library, image), image.ArtworkId),
            TrashedVideo video => (TrashKind.Video, video.Video.Title, _localization.Format("Library_Count", video.Songs.Count), null),
            TrashedCanvas canvas => (TrashKind.Canvas, "Canvas", TitleOf(library, canvas.Canvas.SongId), null),
            TrashedLyrics lyrics => (TrashKind.Lyrics, _lyrics.NameOf(lyrics.Lyrics), TitleOf(library, lyrics.Lyrics.SongId), null),
            _ => throw new InvalidOperationException("Bilinmeyen çöp öğesi."),
        };
        return new TrashRow(
            item.Id, kind, title, detail,
            _localization.Format("Trash_DeletedAt", item.DeletedAt.ToLocalTime().ToString("g")),
            item.DaysLeft(_library.RetentionDays, _clock.GetUtcNow()) is { } days
                ? _localization.Format("Trash_DaysLeft", days)
                : _localization["Trash_NoLimit"])
        {
            Artwork = ArtworkSource.From(_workspace.Artwork, artwork),
        };
    }

    private string TitleOf(LibraryData library, Guid songId) =>
        library.Songs.Concat(library.Trash.Select(item => item.Song)).FirstOrDefault(song => song.Id == songId)?.Title
            ?? _localization["Trash_OwnerMissing"];

    private string OwnerOf(LibraryData library, TrashedImage image)
    {
        var index = LibraryIndex.Of(library);
        return (image.Owner switch
        {
            LibraryEntity.Song => index.Songs.GetValueOrDefault(image.OwnerId)?.Title,
            LibraryEntity.Artist => index.Artists.GetValueOrDefault(image.OwnerId)?.Name,
            LibraryEntity.Album => index.Albums.GetValueOrDefault(image.OwnerId)?.Title,
            _ => index.Playlists.GetValueOrDefault(image.OwnerId)?.Name,
        }) ?? _localization["Trash_OwnerMissing"];
    }
}
