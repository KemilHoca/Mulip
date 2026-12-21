using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Sanatçı, albüm veya çalma listesi kartı.</summary>
public sealed record CollectionCard(LibraryEntity Kind, Guid Id, string Title, string Subtitle)
{
    public ArtworkSource? Artwork { get; init; }

    /// <summary>Alt yazı; albüm kartında sanatçı adları kendi sayfasını açar.</summary>
    public LinkedText SubtitleLinks { get; init; } = LinkedText.Plain(Subtitle);

    public bool IsFavorite { get; init; }

    public int SongCount { get; init; }

    public bool IsArtist => Kind == LibraryEntity.Artist;

    /// <summary>Kart çalınınca kuyruğun kaynağı; kuyruk bu karttan çalıyorsa kartta hoparlör görünür.</summary>
    public QueueSource PlaySource => new(Kind switch
    {
        LibraryEntity.Artist => QueueSourceKind.Artist,
        LibraryEntity.Album => QueueSourceKind.Album,
        _ => QueueSourceKind.Playlist,
    }, Id);

    /// <summary>Bilinmeyen Sanatçı düzenlenemez ve silinemez.</summary>
    public bool IsProtected => Id == Artist.Unknown.Id;
}

public enum CollectionSort
{
    Name,
    Newest,
    SongCount,
    Custom,
}

/// <summary>Kütüphane değişince yenilenen sayfa. Görünmeyen sayfa boşuna hesaplanmaz, açılınca yenilenir.</summary>
public abstract class LibraryPageViewModel : PageViewModel, IDisposable
{
    private bool _isActive;

    protected LibraryPageViewModel(LibraryService library, LocalizationService localization)
    {
        Library = library;
        Localization = localization;
        Library.Changed += OnChanged;
        Localization.LanguageChanged += OnChanged;
    }

    protected LibraryService Library { get; }

    protected LocalizationService Localization { get; }

    protected LibraryIndex Index => LibraryIndex.Of(Library.Current);

    /// <summary>
    /// Sayfa yenileniyor. Açılır kutular bu sırada eski seçimi geri yazabilir; bunlar kullanıcı seçimi sayılmaz.
    /// </summary>
    protected bool IsRefreshing { get; private set; }

    public void SetActive(bool isActive)
    {
        _isActive = isActive;
        if (isActive)
        {
            Refresh();
        }
    }

    public virtual void Dispose()
    {
        Library.Changed -= OnChanged;
        Localization.LanguageChanged -= OnChanged;
        GC.SuppressFinalize(this);
    }

    protected void Refresh()
    {
        IsRefreshing = true;
        try
        {
            Update();

            // Boş ad, bütün hesaplanan özelliklerin yeniden okunmasını ister.
            OnPropertyChanged(string.Empty);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    /// <summary>Gösterilen değerleri kütüphaneden yeniden hesaplar.</summary>
    protected abstract void Update();

    /// <summary>Kütüphane dışındaki bir veri değiştiğinde de çağrılır.</summary>
    protected void RefreshIfActive()
    {
        if (_isActive)
        {
            Refresh();
        }
    }

    private void OnChanged(object? sender, EventArgs e) => RefreshIfActive();
}

/// <summary>Kartların ortak işlemleri: açma, çalma, favori, düzenleme ve silme.</summary>
public sealed partial class CollectionActions(
    LibraryService library,
    IWorkspace workspace,
    SongActions songs,
    ArtworkService artwork,
    DialogService dialogs,
    NavigationService navigation,
    IFilePicker files,
    LocalizationService localization) : ObservableObject
{
    private LibraryIndex Index => LibraryIndex.Of(library.Current);

    public static AppPage PageOf(LibraryEntity kind) => kind switch
    {
        LibraryEntity.Artist => AppPage.Artist,
        LibraryEntity.Album => AppPage.Album,
        _ => AppPage.Playlist,
    };

    public CollectionCard ToCard(Artist artist)
    {
        var count = Index.SongsOfArtist(artist.Id).Count();
        return Card(LibraryEntity.Artist, artist.Id, localization.NameOf(artist), localization.Format("Library_Count", count), Index.PhotoOf(artist), count);
    }

    public CollectionCard ToCard(Album album)
    {
        var count = Index.TracksOfAlbum(album.Id).Count();
        var subtitle = LinkedText.Join(" · ",
        [
            LinkedText.Join(", ", Index.ArtistsOfAlbum(album.Id).Select(localization.LinkTo)),
            LinkedText.Plain(Index.ReleaseDateOfAlbum(album.Id)?.Year.ToString() ?? ""),
            LinkedText.Plain(localization.Format("Library_Count", count)),
        ]);
        return Card(LibraryEntity.Album, album.Id, album.Title, subtitle.Text, album.ArtworkId, count) with { SubtitleLinks = subtitle };
    }

    public CollectionCard ToCard(Playlist playlist)
    {
        var count = Index.TracksOfPlaylist(playlist.Id).Count();
        return Card(LibraryEntity.Playlist, playlist.Id, playlist.Name, localization.Format("Library_Count", count), playlist.ArtworkId, count);
    }

    /// <summary>Kartın şarkıları, kendi sayfasındaki sırayla.</summary>
    public IReadOnlyList<Guid> SongsOf(LibraryEntity kind, Guid id) => kind switch
    {
        LibraryEntity.Artist => [.. Index.SongsOfArtist(id).OrderByDescending(song => song.AddedAt).Select(song => song.Id)],
        LibraryEntity.Album => [.. Index.TracksOfAlbum(id).Select(track => track.SongId)],
        _ => [.. Index.TracksOfPlaylist(id).Select(track => track.SongId)],
    };

    [RelayCommand]
    private void Open(CollectionCard card) => navigation.OpenDetail(PageOf(card.Kind), card.Id);

    [RelayCommand]
    private void Play(CollectionCard card) => songs.PlayAll(SongsOf(card.Kind, card.Id), isShuffled: false, card.PlaySource);

    public bool CanExport => songs.Exports.IsAvailable;

    [RelayCommand]
    private Task ExportAsync(CollectionCard card) => songs.Exports.RunAsync(SongsOf(card.Kind, card.Id), card.Title);

    [RelayCommand]
    private Task ToggleFavoriteAsync(CollectionCard card) => songs.SetFavoriteAsync(card.Kind, [card.Id], !card.IsFavorite);

    [RelayCommand]
    private Task EditAsync(CollectionCard card) => card.Kind == LibraryEntity.Artist ? EditArtistAsync(card.Id) : EditCollectionAsync(card.Kind, card.Id);

    [RelayCommand]
    private async Task DeleteAsync(CollectionCard card)
    {
        var count = SongsOf(card.Kind, card.Id).Count;
        if (await dialogs.ShowAsync(new ConfirmDialogViewModel(
            localization[$"Confirm_Delete{card.Kind}Title"],
            localization.Format($"Confirm_Delete{card.Kind}Text", card.Title, count),
            localization["Library_Delete"])))
        {
            await songs.RunAsync(() => library.MoveToTrashAsync(card.Kind, [card.Id]), _ => localization.Format("Message_Trashed", card.Title));
        }
    }

    /// <summary>Yeni sanatçı formu; kaydedilirse sayfası açılır.</summary>
    public async Task AddArtistAsync()
    {
        Guid? created = null;
        var form = new ArtistFormViewModel(library.Current, existing: null, localization, async draft =>
        {
            var result = await songs.SaveAsync(() => library.AddArtistAsync(draft));
            created = result.Id;
            return result;
        });
        if (await dialogs.ShowAsync(form) && created is { } id)
        {
            navigation.OpenDetail(AppPage.Artist, id);
        }
    }

    private async Task EditArtistAsync(Guid id)
    {
        if (Index.Artists.TryGetValue(id, out var artist)
            && await dialogs.ShowAsync(new ArtistFormViewModel(
                library.Current, artist, localization, draft => songs.SaveAsync(() => library.UpdateArtistAsync(id, draft)))))
        {
            songs.NotifyUpdated(Index.Artists[id].Name);
        }
    }

    private async Task EditCollectionAsync(LibraryEntity kind, Guid id)
    {
        (string, string, Guid?) existing = kind == LibraryEntity.Album
            ? (Index.Albums[id].Title, Index.Albums[id].Description, Index.Albums[id].ArtworkId)
            : (Index.Playlists[id].Name, Index.Playlists[id].Description, Index.Playlists[id].ArtworkId);
        var form = new CollectionFormViewModel(PageOf(kind), existing, artwork, files, localization,
            (draft, image) => songs.SaveAsync(() => artwork.ApplyAsync(image, imageId =>
            {
                var complete = imageId is null ? draft : draft with { Artwork = new(imageId) };
                return kind == LibraryEntity.Album ? library.UpdateAlbumAsync(id, complete) : library.UpdatePlaylistAsync(id, complete);
            })));
        if (await dialogs.ShowAsync(form))
        {
            songs.NotifyUpdated(form.Name?.Trim() ?? "");
        }
    }

    private CollectionCard Card(LibraryEntity kind, Guid id, string title, string subtitle, Guid? artworkId, int count) => new(kind, id, title, subtitle)
    {
        Artwork = ArtworkSource.From(workspace.Artwork, artworkId),
        IsFavorite = Index.FavoriteOf(kind, id) is not null,
        SongCount = count,
    };
}

/// <summary>Sanatçılar, Albümler ve Çalma Listeleri sayfası. Gösterilen tür, menüde seçili sayfadan gelir.</summary>
public sealed partial class CollectionPageViewModel : LibraryPageViewModel
{
    private readonly NavigationService _navigation;
    private readonly SongActions _songs;
    private readonly Dictionary<AppPage, (CollectionSort Sort, string Search)> _state = [];
    private AppPage _page = AppPage.Artists;

    public CollectionPageViewModel(
        LibraryService library, LocalizationService localization, NavigationService navigation, SongActions songs, CollectionActions actions)
        : base(library, localization)
    {
        _navigation = navigation;
        _songs = songs;
        Actions = actions;
    }

    public CollectionActions Actions { get; }

    public string Title => Localization[$"Nav_{_page}"];

    public string AddText => Localization[$"Collection_Add{_page}"];

    public string EmptyText => Localization[$"Collection_Empty{_page}"];

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Cards { get; private set; } = [];

    public bool IsEmpty => Cards.Count == 0 && Search.Length == 0;

    public bool HasNoResults => Cards.Count == 0 && Search.Length > 0;

    public string CountText => Localization.Format("Collection_Count", Cards.Count);

    public string? SearchText
    {
        get => Search;
        set
        {
            if (!IsRefreshing && (value ?? "") != Search)
            {
                _state[_page] = (Sort, value ?? "");
                Refresh();
            }
        }
    }

    /// <summary>Özel sıra yalnız sanatçılarda vardır; albüm ve listelerin sırası Favoriler'de düzenlenir.</summary>
    public IReadOnlyList<Choice<CollectionSort>> Sorts =>
    [
        .. Enum.GetValues<CollectionSort>()
            .Where(sort => sort switch { CollectionSort.Custom => IsArtists, CollectionSort.Newest => !IsArtists, _ => true })
            .Select(sort => new Choice<CollectionSort>(sort, Localization[$"Collection_Sort{sort}"])),
    ];

    public Choice<CollectionSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == Sort);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != Sort)
            {
                _state[_page] = (value.Value, Search);
                Refresh();
            }
        }
    }

    public bool IsCustomSort => Sort == CollectionSort.Custom;

    public bool CanArrange => IsCustomSort && Search.Length == 0;

    private bool IsArtists => _page == AppPage.Artists;

    private CollectionSort Sort => _state.TryGetValue(_page, out var state) ? state.Sort : CollectionSort.Name;

    private string Search => _state.TryGetValue(_page, out var state) ? state.Search : "";

    public async Task MoveAsync(CollectionCard card, CollectionCard target)
    {
        var ids = Cards.Select(item => item.Id).ToList();
        var to = ids.IndexOf(target.Id);
        if (CanArrange && ids.Remove(card.Id) && to >= 0)
        {
            ids.Insert(to, card.Id);
            await Library.ArrangeAsync(LibraryEntity.Artist, ids);
        }
    }

    protected override void Update()
    {
        if (_navigation.CurrentPage is AppPage.Artists or AppPage.Albums or AppPage.Playlists)
        {
            _page = _navigation.CurrentPage;
        }

        var index = Index;
        var cards = _page switch
        {
            AppPage.Artists => Library.Current.Artists.Select(Actions.ToCard)

                // Şarkısı olmayan korumalı profil boş yere görünmez.
                .Where(card => !card.IsProtected || card.SongCount > 0),
            AppPage.Albums => Library.Current.Albums.Select(Actions.ToCard),
            _ => Library.Current.Playlists.Select(Actions.ToCard),
        };
        var sorted = cards.Where(card => LibraryQueries.NameContains(card.Title, Search))
            .OrderBy(card => card.Title, StringComparer.CurrentCultureIgnoreCase);
        Cards = Cards.Keep(Sort switch
        {
            CollectionSort.SongCount => [.. sorted.OrderByDescending(card => card.SongCount)],
            CollectionSort.Newest => [.. sorted.OrderByDescending(card => _page == AppPage.Albums
                ? index.ReleaseDateOfAlbum(card.Id)?.ToString()
                : index.Playlists[card.Id].CreatedAt.ToString("O"), StringComparer.Ordinal)],
            CollectionSort.Custom => [.. sorted.OrderBy(card => index.OrderOf(LibraryEntity.Artist, card.Id) ?? int.MaxValue)],
            _ => [.. sorted],
        });
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (IsArtists)
        {
            await Actions.AddArtistAsync();
            return;
        }

        var kind = _page == AppPage.Albums ? AppPage.Album : AppPage.Playlist;
        if (await _songs.CreateAsync(kind) is { } id)
        {
            _navigation.OpenDetail(kind, id);
        }
    }

    [RelayCommand]
    private Task ResetOrderAsync() => Library.ArrangeAsync(LibraryEntity.Artist, []);
}

/// <summary>Favoriler: şarkı, sanatçı, albüm ve çalma listesi sekmeleri.</summary>
public sealed partial class FavoritesViewModel : LibraryPageViewModel
{
    private readonly IWorkspace _workspace;

    public FavoritesViewModel(
        LibraryService library, LocalizationService localization, IWorkspace workspace, SongActions songs, CollectionActions actions)
        : base(library, localization)
    {
        _workspace = workspace;
        Songs = songs;
        Actions = actions;
        List = new SongListViewModel(songs, localization);
    }

    public SongActions Songs { get; }

    public CollectionActions Actions { get; }

    public SongListViewModel List { get; }

    /// <summary>Açık sekme; sırası <see cref="LibraryEntity"/> ile aynıdır.</summary>
    [ObservableProperty]
    public partial int Tab { get; set; }

    public bool IsSongs => Tab == (int)LibraryEntity.Song;

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Cards { get; private set; } = [];

    public bool IsEmpty => IsSongs ? List.Songs.Count == 0 : Cards.Count == 0;

    public bool ShowsSongs => IsSongs && !IsEmpty;

    public bool ShowsCards => !IsSongs && !IsEmpty;

    public string EmptyText => Localization[$"Favorite_Empty{(LibraryEntity)Tab}"];

    /// <summary>Özel sıra, ad ve favoriye eklenme tarihi.</summary>
    public IReadOnlyList<Choice<CollectionSort>> Sorts =>
        [.. new[] { CollectionSort.Custom, CollectionSort.Name, CollectionSort.Newest }
            .Select(sort => new Choice<CollectionSort>(sort, Localization[sort == CollectionSort.Newest ? "Favorite_SortAdded" : $"Collection_Sort{sort}"]))];

    private CollectionSort _sort = CollectionSort.Custom;

    public Choice<CollectionSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == _sort);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != _sort)
            {
                _sort = value.Value;
                Refresh();
            }
        }
    }

    public bool CanArrange => _sort == CollectionSort.Custom;

    public override void Dispose()
    {
        base.Dispose();
        List.Dispose();
    }

    public async Task MoveAsync(CollectionCard card, CollectionCard target)
    {
        var ids = Cards.Select(item => item.Id).ToList();
        var to = ids.IndexOf(target.Id);
        if (CanArrange && ids.Remove(card.Id) && to >= 0)
        {
            ids.Insert(to, card.Id);
            await Library.ArrangeFavoritesAsync((LibraryEntity)Tab, ids);
        }
    }

    protected override void Update()
    {
        var kind = (LibraryEntity)Tab;
        var index = Index;
        var marked = Library.Current.Favorites.Where(favorite => favorite.Target == kind);
        var ids = (_sort == CollectionSort.Newest
            ? marked.OrderByDescending(favorite => favorite.AddedAt).ThenByDescending(favorite => favorite.Order)
            : marked.OrderBy(favorite => favorite.Order)).Select(favorite => favorite.TargetId).ToList();
        if (kind == LibraryEntity.Song)
        {
            var details = new SongDetails(Library.Current, _workspace.Artwork, Localization);
            var rows = ids.Select(id => details.ToRow(LibraryQueries.FindSong(Library.Current, id)!));
            List.Context = new SongListContext
            {
                Source = new(QueueSourceKind.Favorites),
                Arrange = CanArrange ? songs => Library.ArrangeFavoritesAsync(LibraryEntity.Song, [.. songs.Select(song => song.Id)]) : null,
            };
            List.Show(_sort == CollectionSort.Name ? rows.OrderBy(row => row.Title, StringComparer.CurrentCultureIgnoreCase) : rows);
        }
        else
        {
            var cards = ids.Select(id => kind switch
            {
                LibraryEntity.Artist => Actions.ToCard(index.Artists[id]),
                LibraryEntity.Album => Actions.ToCard(index.Albums[id]),
                _ => Actions.ToCard(index.Playlists[id]),
            });
            Cards = Cards.Keep([.. _sort == CollectionSort.Name ? cards.OrderBy(card => card.Title, StringComparer.CurrentCultureIgnoreCase) : cards]);
        }
    }

    partial void OnTabChanged(int value) => Refresh();

    [RelayCommand]
    private void PlayAll() => Songs.PlayAll([.. List.Songs.Select(song => song.Id)], isShuffled: false, List.Context.Source);
}
