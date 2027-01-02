using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Menüdeki tek satır; ör. eklenecek çalma listesi.</summary>
/// <param name="IsChecked">Seçili şarkıların hepsi zaten oradadır; satır işaretli görünür.</param>
public sealed record MenuChoice(string Label, IAsyncRelayCommand Command, bool IsChecked = false)
{
    public MenuItemToggleType Toggle => IsChecked ? MenuItemToggleType.CheckBox : MenuItemToggleType.None;
}

/// <summary>Şarkı listesinin açıldığı yere göre sunduğu ek işlemler.</summary>
public sealed record SongListContext
{
    public Guid? AlbumId { get; init; }

    public Guid? PlaylistId { get; init; }

    /// <summary>Buradan çalınan şarkıda "nereden çalınıyor" olarak görünür.</summary>
    public QueueSource? Source { get; init; }

    /// <summary>Sürükleyerek sıralama: yeni şarkı sırası ve diskler. Boşsa liste sıralanamaz.</summary>
    public Func<IReadOnlyList<SongRow>, Task>? Arrange { get; init; }
}

/// <summary>
/// Kütüphane, sanatçı, albüm, çalma listesi ve favorilerin ortak şarkı listesi. Seçim satır numarasıyla değil UUID ile
/// tutulur: liste arama veya filtreyle değişse de aynı şarkılar seçili kalır, görünmeyen şarkının seçimi kalkar.
/// </summary>
public sealed partial class SongListViewModel : ObservableObject, IDisposable
{
    private readonly SongActions _actions;
    private readonly LocalizationService _localization;
    private HashSet<Guid> _selectedIds = [];
    private Guid? _revealed;
    private bool _startsAtTop;

    public SongListViewModel(SongActions actions, LocalizationService localization)
    {
        _actions = actions;
        _localization = localization;
        _actions.Playback.Changed += OnPlaybackChanged;
        OnPlaybackChanged(null, EventArgs.Empty);
        ColumnWidths = actions.ColumnWidths;
    }

    public SongActions Actions => _actions;

    public SongListContext Context { get; set; } = new();

    /// <summary>Görünen şarkılar, ekrandaki sırayla.</summary>
    public IReadOnlyList<SongRow> Songs { get; private set; } = [];

    /// <summary>Listenin satırları: şarkılar ve varsa aralarındaki grup başlıkları.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<object> Items { get; private set; } = [];

    /// <summary>Liste yenilenirken denetimler seçimi geçici olarak boşaltır; bu, kullanıcı seçimi sayılmaz.</summary>
    public bool IsRefreshing { get; private set; }

    /// <summary>Şarkının satırı görünür alana kaydırılmalı veya liste başa dönmelidir; bkz. <see cref="TakeRevealed"/>, <see cref="TakeStartsAtTop"/>.</summary>
    public event EventHandler? RevealRequested;

    /// <summary>Görünüm, seçimi yeniden göstermelidir.</summary>
    public event EventHandler? SelectionInvalidated;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGrid), nameof(IsCompact), nameof(ShowsArtwork), nameof(ShowsAlbum), nameof(ShowsGenres),
        nameof(ShowsReleaseDate), nameof(ShowsAddedAt))]
    public partial LibraryViewSettings View { get; set; } = LibraryViewSettings.Default;

    /// <summary>Sütun genişlikleri; başlıktaki çizgiler sürüklenirken anında değişir, bırakınca kaydedilir.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<double> ColumnWidths { get; set; } = [];

    public void SaveColumnWidths() => _actions.SaveColumnWidths(ColumnWidths);

    /// <summary>Ana ekran rafı: kartlar tek satırda.</summary>
    public bool IsShelf { get; init; }

    public bool IsGrid => IsShelf || View.Layout == SongLayout.Grid;

    public bool IsCompact => View.Layout == SongLayout.Compact;

    public bool ShowsArtwork => !IsCompact;

    public bool ShowsTrackNumber => Context.AlbumId is not null;

    public bool ShowsAlbum => View.ShowsAlbum && Context.AlbumId is null;

    public bool ShowsGenres => View.ShowsGenres;

    public bool ShowsReleaseDate => View.ShowsReleaseDate;

    /// <summary>Çalma listesinde tarih her zaman görünür: şarkının listeye eklendiği gün (özellik turu 2).</summary>
    public bool ShowsAddedAt => View.ShowsAddedAt || Context.PlaylistId is not null;

    public string AddedAtText => _localization[Context.PlaylistId is null ? "Song_AddedAt" : "Song_AddedToList"];

    /// <summary>Oynatıcıdaki şarkı; listede işaretlenir.</summary>
    [ObservableProperty]
    public partial Guid? CurrentSongId { get; private set; }

    /// <summary>Çalan şarkının kapağındaki hoparlör yalnız çalarken hareket eder.</summary>
    [ObservableProperty]
    public partial bool IsPlaying { get; private set; }

    public bool CanArrange => Context.Arrange is not null;

    /// <summary>Seçili şarkılar, ekrandaki sırayla.</summary>
    public IReadOnlyList<SongRow> Selected { get; private set; } = [];

    /// <summary>Ayrıntısı gösterilen şarkı; birden çok seçimde ilki.</summary>
    public SongRow? SelectedSong => Selected.Count > 0 ? Selected[0] : null;

    public bool HasSelection => Selected.Count > 0;

    public bool HasManySelected => Selected.Count > 1;

    public bool CanPlaySelected => Selected.Any(song => song.CanPlay);

    public bool IsSelectionFavorite => HasSelection && Selected.All(song => song.IsFavorite);

    public bool IsSelectionInAlbum => Selected.Any(song => song.HasAlbum);

    public bool IsInPlaylist => HasSelection && Context.PlaylistId is not null;

    public string FavoriteText => _localization[IsSelectionFavorite ? "Favorite_Remove" : "Favorite_Add"];

    public string SelectionText => _localization.Format("Library_SelectedCount", Selected.Count);

    /// <summary>"Listeye ekle" alt menüsü; seçili şarkıların zaten bulunduğu listeler işaretlidir.</summary>
    public IReadOnlyList<MenuChoice> PlaylistChoices =>
    [
        new(_localization["Menu_NewPlaylist"], AddToPlaylistCommand(null)),
        .. LibraryIndex.Of(_actions.Library.Current).Playlists.Values
            .OrderBy(playlist => playlist.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(playlist => new MenuChoice(playlist.Name, AddToPlaylistCommand(playlist.Id), HasSelection && _actions.AreInPlaylist(SelectedIds(), playlist.Id))),
    ];

    public IReadOnlyList<MenuChoice> AlbumChoices =>
    [
        new(_localization["Menu_NewAlbum"], AddToAlbumCommand(null)),
        .. LibraryIndex.Of(_actions.Library.Current).Albums.Values
            .OrderBy(album => album.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(album => new MenuChoice(album.Title, AddToAlbumCommand(album.Id))),
    ];

    /// <summary>Yeni video ekler veya var olanı seçili şarkılara bağlar.</summary>
    public IReadOnlyList<MenuChoice> VideoChoices =>
    [
        new(_localization["Menu_NewVideo"], new AsyncRelayCommand(() => _actions.Videos.AddAsync(SelectedIdList()))),
        .. _actions.Videos.Videos.OrderBy(video => video.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(video => new MenuChoice(video.Title, new AsyncRelayCommand(() => _actions.Videos.LinkAsync(video.Id, SelectedIdList())))),
    ];

    /// <summary>Seçili şarkının videoları.</summary>
    public IReadOnlyList<MenuChoice> OpenVideoChoices => Selected.Count != 1 ? [] :
    [
        .. _actions.Video.VideosOf(Selected[0].Id).Select(row => new MenuChoice(row.Title, new AsyncRelayCommand(() =>
        {
            _actions.Video.OpenSongVideoCommand.Execute(row);
            return Task.CompletedTask;
        }))),
    ];

    public bool HasVideos => OpenVideoChoices.Count > 0;

    /// <summary>Albüm sayfasında seçili şarkıların taşınabileceği diskler.</summary>
    public IReadOnlyList<MenuChoice> DiscChoices =>
    [
        .. Enumerable.Range(1, Songs.Select(song => song.Disc).DefaultIfEmpty(1).Max() + 1)
            .Select(disc => new MenuChoice(_localization.Format("Album_Disc", disc), new AsyncRelayCommand(() => MoveToDiscAsync(disc)))),
    ];

    public bool CanMoveToDisc => HasSelection && Context.AlbumId is not null && CanArrange;

    public void Dispose() => _actions.Playback.Changed -= OnPlaybackChanged;

    /// <param name="group">Boşsa düz liste; değilse şarkının grup başlığı.</param>
    public void Show(IEnumerable<SongRow> songs, Func<SongRow, string>? group = null)
    {
        IsRefreshing = true;
        try
        {
            var rows = songs.ToList();
            if (group is null || IsGrid)
            {
                // Aynı satırlar yeniden kurulmaz; kaydırma ve o anda yapılan tıklama korunur.
                if (!ReferenceEquals(Items, Songs) || !rows.SequenceEqual(Songs))
                {
                    Songs = rows;
                    Items = rows;
                }
            }
            else
            {
                // Gruplar ilk görüldükleri sırayla gelir; böylece seçilen sıralama gruplarda da geçerlidir.
                var groups = rows.GroupBy(group).ToList();
                Songs = [.. groups.SelectMany(items => items)];
                Items = [.. groups.SelectMany(items => items.Cast<object>().Prepend(new SongGroup(items.Key)))];
            }
        }
        finally
        {
            IsRefreshing = false;
        }

        SetSelection(_selectedIds);
        SelectionInvalidated?.Invoke(this, EventArgs.Empty);
    }

    public void SetSelection(IEnumerable<Guid> ids)
    {
        var selected = ids.ToHashSet();
        Selected = [.. Songs.Where(song => selected.Contains(song.Id))];
        _selectedIds = [.. Selected.Select(song => song.Id)];

        // Boş ad, hesaplanan bütün özelliklerin yeniden okunmasını ister.
        OnPropertyChanged(string.Empty);
        foreach (var command in (IRelayCommand[])
            [PlayCommand, PlayNextCommand, EnqueueCommand, EditCommand, TrashCommand, ToggleFavoriteCommand, RemoveFromAlbumCommand,
                RemoveFromPlaylistCommand, OpenSongCommand, OpenArtistCommand, OpenAlbumCommand, ExportCommand])
        {
            command.NotifyCanExecuteChanged();
        }
    }

    public void Select(Guid songId)
    {
        SetSelection([songId]);
        SelectionInvalidated?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Şarkıyı seçer ve satırını görünür alana getirir. Şarkı listede yoksa bir şey yapmaz.</summary>
    public void Reveal(Guid songId)
    {
        if (Songs.Any(song => song.Id == songId))
        {
            Select(songId);
            (_revealed, _startsAtTop) = (songId, false);
            RevealRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Sıralama değişti: liste başından gösterilir; yoksa eski kaydırma yeri yeni sıranın ortasına denk gelirdi (1.1.2).</summary>
    public void ShowFromTop()
    {
        (_revealed, _startsAtTop) = (null, true);
        RevealRequested?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Liste başa dönmeli mi? Bir kez verilir.</summary>
    public bool TakeStartsAtTop()
    {
        var startsAtTop = _startsAtTop;
        _startsAtTop = false;
        return startsAtTop;
    }

    /// <summary>Gösterilmesi istenen satır; görünüm yeni açılıyorsa istek o hazır olana dek bekler. Bir kez verilir.</summary>
    public SongRow? TakeRevealed()
    {
        var row = Songs.FirstOrDefault(song => song.Id == _revealed);
        _revealed = null;
        return row;
    }

    /// <summary>Seçili şarkıyı (veya sürüklenen satırı) başka bir satırın yerine taşır.</summary>
    /// <summary>Şarkılar hedefin yerine, kendi aralarındaki sırayla geçer.</summary>
    public async Task MoveAsync(IReadOnlyCollection<Guid> songIds, Guid targetId)
    {
        var rows = Songs.ToList();
        var (from, to) = (rows.FindIndex(row => songIds.Contains(row.Id)), rows.FindIndex(row => row.Id == targetId));
        if (Context.Arrange is not { } arrange || from < 0 || to < 0 || songIds.Contains(targetId))
        {
            return;
        }

        // Başka diskin satırına bırakılan şarkı o diske geçer.
        var moved = rows.Where(row => songIds.Contains(row.Id)).Select(row => row with { Disc = rows[to].Disc }).ToList();
        rows.RemoveAll(row => songIds.Contains(row.Id));
        rows.InsertRange(rows.FindIndex(row => row.Id == targetId) + (from < to ? 1 : 0), moved);
        await arrange(rows);
    }

    public string DescribeDrag(IReadOnlyList<SongRow> rows) => rows.Count == 1 ? rows[0].Title : _localization.Format("Library_Count", rows.Count);

    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void Play() => PlayRow(Selected.First(song => song.CanPlay));

    [RelayCommand]
    private void PlayRow(SongRow? row)
    {
        if (row is not null)
        {
            _actions.Play([.. Songs.Select(song => song.Id)], row.Id, Context.Source);
        }
    }

    /// <summary>Kapaktaki düğme: çalan şarkıda duraklatır veya sürdürür, ötekilerde baştan çalar.</summary>
    [RelayCommand]
    private void PlayArtwork(SongRow? row)
    {
        if (row is not null && row.Id == CurrentSongId)
        {
            _actions.Playback.TogglePlay();
        }
        else
        {
            PlayRow(row);
        }
    }

    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void PlayNext() => _actions.PlayNext(Selected);

    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private void Enqueue() => _actions.Enqueue(Selected);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task EditAsync() => _actions.EditAsync(SelectedIds());

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task TrashAsync() => _actions.TrashAsync(Selected);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task ToggleFavoriteAsync() => _actions.SetFavoriteAsync(LibraryEntity.Song, SelectedIds(), !IsSelectionFavorite);

    [RelayCommand]
    private Task ToggleRowFavoriteAsync(SongRow row) => _actions.SetFavoriteAsync(LibraryEntity.Song, [row.Id], !row.IsFavorite);

    [RelayCommand(CanExecute = nameof(IsSelectionInAlbum))]
    private Task RemoveFromAlbumAsync() => _actions.RemoveFromAlbumAsync([.. Selected.Where(song => song.HasAlbum).Select(song => song.Id)]);

    [RelayCommand(CanExecute = nameof(IsInPlaylist))]
    private Task RemoveFromPlaylistAsync() => _actions.RemoveFromPlaylistAsync(Context.PlaylistId!.Value, SelectedIds());

    /// <summary>Müzik dosyası olan en az bir şarkı seçiliyse görünür; dosyası olmayanlar raporda belirtilir.</summary>
    [RelayCommand(CanExecute = nameof(CanPlaySelected))]
    private Task ExportAsync() => _actions.Exports.RunAsync(SelectedIds());

    private List<Guid> SelectedIdList() => [.. Selected.Select(song => song.Id)];

    [RelayCommand]
    private Task EditLyricsAsync() => Selected.Count == 1 ? _actions.Lyrics.EditSongAsync(Selected[0].Id) : Task.CompletedTask;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void OpenSong() => _actions.OpenSong(Selected[0].Id);

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void OpenArtist() => _actions.OpenArtist(Selected[0].Id);

    [RelayCommand(CanExecute = nameof(IsSelectionInAlbum))]
    private void OpenAlbum() => _actions.OpenAlbum(Selected.First(song => song.HasAlbum).Id);

    private AsyncRelayCommand AddToPlaylistCommand(Guid? id) => new(() => _actions.AddToPlaylistAsync(SelectedIds(), id));

    private AsyncRelayCommand AddToAlbumCommand(Guid? id) => new(() => _actions.AddToAlbumAsync(SelectedIds(), id));

    private Task MoveToDiscAsync(int disc) =>
        Context.Arrange!([.. Songs.Select(song => _selectedIds.Contains(song.Id) ? song with { Disc = disc } : song)]);

    private IReadOnlyList<Guid> SelectedIds() => [.. Selected.Select(song => song.Id)];

    private void OnPlaybackChanged(object? sender, EventArgs e) =>
        (CurrentSongId, IsPlaying) = (_actions.Playback.Queue.Current()?.SongId, _actions.Playback.IsActive);
}
