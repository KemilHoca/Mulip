using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Sanatçı, albüm ve liste sayfalarının ortak başlığı: kapak, bilgiler, oynat, favori, düzenle ve sil.</summary>
public abstract partial class DetailPageViewModel : LibraryPageViewModel
{
    private readonly SongActions _songs;
    private readonly ListeningInsights _insights;

    protected DetailPageViewModel(
        LibraryService library, LocalizationService localization, IWorkspace workspace, NavigationService navigation,
        SongActions songs, CollectionActions actions, ListeningInsights insights, PreferencesService preferences)
        : base(library, localization)
    {
        Statistics = new CollectionStatisticsViewModel(insights, library, preferences, localization, id => songs.PlayAll([id], isShuffled: false, List!.Context.Source));
        _songs = songs;
        _insights = insights;
        Workspace = workspace;
        Navigation = navigation;
        Actions = actions;
        List = new SongListViewModel(songs, localization);
    }

    public CollectionActions Actions { get; }

    public SongListViewModel List { get; }

    public CollectionStatisticsViewModel Statistics { get; }

    /// <summary>Gösterilen kayıt; silindiyse sayfa geri döner.</summary>
    [ObservableProperty]
    public partial CollectionCard? Card { get; private set; }

    public string KindText => Localization[$"Nav_{Navigation.CurrentPage}"];

    public string FavoriteText => Localization[Card?.IsFavorite == true ? "Favorite_Remove" : "Favorite_Add"];

    public bool HasSongs => List.Songs.Count > 0;

    public virtual string EmptyText => Localization["Collection_NoSongs"];

    /// <summary>Dinlenme sayısı, süre ve son dinleme; hiç dinlenmediyse boş.</summary>
    public string ListeningText { get; private set; } = "";

    public bool CanEdit => Card?.IsProtected == false;

    public bool CanExport => HasSongs;

    protected IWorkspace Workspace { get; }

    protected NavigationService Navigation { get; }

    protected SongActions Songs => _songs;

    protected ListeningInsights Insights => _insights;

    protected Guid Id => Navigation.DetailId ?? Guid.Empty;

    public override void Dispose()
    {
        base.Dispose();
        List.Dispose();
    }

    /// <returns>Kayıt artık yoksa <c>null</c>.</returns>
    protected abstract CollectionCard? FindCard();

    protected abstract void ShowDetails();

    protected override void Update()
    {
        Card = FindCard();
        if (Card is null)
        {
            Navigation.LeaveMissing();
            return;
        }

        ShowDetails();
        var ids = Actions.SongsOf(Card.Kind, Id);
        Statistics.Show(ids);
        ListeningText = _insights.Of(ids) is { } listening
            ? Localization.Format("Collection_Listening", listening.Plays, Localization.Duration(listening.Time), listening.LastAt.ToLocalTime().ToString("d MMMM yyyy", Localization.Culture))
            : "";
    }

    protected SongRow RowOf(Guid songId) =>
        new SongDetails(Library.Current, Workspace.Artwork, Localization).ToRow(LibraryQueries.FindSong(Library.Current, songId)!);

    [RelayCommand]
    private void PlayAll() => _songs.PlayAll([.. List.Songs.Select(song => song.Id)], isShuffled: false, List.Context.Source);

    /// <summary>Kapaktaki hoparlör: bu sayfanın listesi çalarken duraklatır veya sürdürür.</summary>
    [RelayCommand]
    private void TogglePlayback() => _songs.Playback.TogglePlay();

    [RelayCommand]
    private void ShuffleAll() => _songs.PlayAll([.. List.Songs.Select(song => song.Id)], isShuffled: true, List.Context.Source);
}

/// <summary>Albüm veya çalma listesi sayfası.</summary>
public sealed partial class CollectionViewModel(
    LibraryService library, LocalizationService localization, IWorkspace workspace, NavigationService navigation,
    SongActions songs, CollectionActions actions, ListeningInsights insights, PreferencesService preferences)
    : DetailPageViewModel(library, localization, workspace, navigation, songs, actions, insights, preferences)
{
    private SongSort _playlistSort = SongSort.Custom;
    private SongSort _albumSort = SongSort.Custom;

    /// <summary>Albümlerin ve çalma listelerinin seçimi ayrı durur; sıralar aynı değildir.</summary>
    private SongSort Sort => IsAlbum ? _albumSort : _playlistSort;

    public bool IsAlbum => Navigation.CurrentPage == AppPage.Album;

    public bool IsPlaylist => !IsAlbum;

    public string Description { get; private set; } = "";

    /// <summary>Albümde sanatçılar, türler ve çıkış tarihi; hepsi şarkılardan hesaplanır.</summary>
    public LinkedText Facts { get; private set; } = LinkedText.Plain("");

    public override string EmptyText => Localization[IsAlbum ? "Collection_EmptyAlbum" : "Collection_EmptyPlaylist"];

    /// <summary>Başka sıraya geçilse de çalma listesinin özel sırası ve albümün parça sırası saklı kalır.</summary>
    public IReadOnlyList<Choice<SongSort>> Sorts =>
    [
        .. (IsAlbum
            ? new[] { SongSort.Custom, SongSort.Title, SongSort.Artist, SongSort.Duration, SongSort.Added }
            : [SongSort.Custom, SongSort.Title, SongSort.Artist, SongSort.Added])
            .Select(sort => new Choice<SongSort>(sort, Localization[IsAlbum && sort == SongSort.Custom ? "Sort_AlbumOrder" : $"Sort_{sort}"])),
    ];

    public Choice<SongSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == Sort);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != Sort)
            {
                if (IsAlbum)
                {
                    _albumSort = value.Value;
                }
                else
                {
                    _playlistSort = value.Value;
                }

                Refresh();
                List.ShowFromTop();
            }
        }
    }

    protected override CollectionCard? FindCard() =>
        IsAlbum && Index.Albums.TryGetValue(Id, out var album) ? Actions.ToCard(album)
        : IsPlaylist && Index.Playlists.TryGetValue(Id, out var playlist) ? Actions.ToCard(playlist)
        : null;

    protected override void ShowDetails()
    {
        var ids = Actions.SongsOf(Card!.Kind, Id);
        var seconds = ids.Sum(id => Index.Songs[id].Duration.TotalSeconds);
        var length = Localization.Format("Collection_Length", ids.Count, Math.Max(1, (int)Math.Round(seconds / 60.0)));
        if (IsAlbum)
        {
            Description = Index.Albums[Id].Description;
            Facts = LinkedText.Join(" · ",
            [
                LinkedText.Join(", ", Index.ArtistsOfAlbum(Id).Select(Localization.LinkTo)),
                LinkedText.Plain(Index.ReleaseDateOfAlbum(Id)?.ToString() ?? ""),
                LinkedText.Plain(string.Join(", ", Index.GenresOfAlbum(Id).Select(Localization.NameOf))),
                LinkedText.Plain(ids.Count == 0 ? "" : length),
            ]);
            List.Context = new SongListContext { AlbumId = Id, Source = new(QueueSourceKind.Album, Id), Arrange = Sort == SongSort.Custom ? ArrangeAlbumAsync : null };
            var hasManyDiscs = Index.TracksOfAlbum(Id).Select(track => track.DiscNumber).Distinct().Count() > 1;
            if (Sort == SongSort.Custom)
            {
                List.Show(ids.Select(RowOf), hasManyDiscs ? song => Localization.Format("Album_Disc", song.Disc) : null);
            }
            else
            {
                // Başka sırada diskler karışır; disk başlıkları gösterilmez.
                List.Show(LibraryQueries.Sort(Index, ids.Select(id => Index.Songs[id]), Sort, isReversed: false).Select(song => RowOf(song.Id)));
            }
        }
        else
        {
            Description = Index.Playlists[Id].Description;
            Facts = LinkedText.Plain(ids.Count == 0 ? "" : length);
            List.Context = new SongListContext { PlaylistId = Id, Source = new(QueueSourceKind.Playlist, Id), Arrange = Sort == SongSort.Custom ? ArrangePlaylistAsync : null };
            var added = Index.TracksOfPlaylist(Id).ToDictionary(track => track.SongId, track => track.AddedAt);
            List.Show((Sort switch
            {
                SongSort.Custom => ids,
                SongSort.Added => ids.OrderByDescending(id => added[id]),
                _ => LibraryQueries.Sort(Index, ids.Select(id => Index.Songs[id]), Sort, isReversed: false).Select(song => song.Id),
            }).Select(id => RowOf(id) with { AddedAt = added[id].ToLocalTime().ToString("g"), AddedTime = added[id] }));
        }
    }

    private Task ArrangeAlbumAsync(IReadOnlyList<SongRow> rows) =>
        Library.ArrangeAlbumAsync(Id, [.. rows.Select(row => (row.Id, row.Disc))]);

    private Task ArrangePlaylistAsync(IReadOnlyList<SongRow> rows) =>
        Library.ArrangePlaylistAsync(Id, [.. rows.Select(row => row.Id)]);
}

/// <summary>Galerideki görsel.</summary>
public sealed record GalleryImage(Guid Id, ArtworkSource Artwork, bool IsMain, string Name)
{
    /// <summary>Ekran okuyucu satırı bu adla okur.</summary>
    public override string ToString() => Name;
}

/// <summary>Sanatçı sayfası: profil, galeri ve tüm / birincil / konuk şarkı sekmeleri.</summary>
public sealed partial class ArtistViewModel(
    LibraryService library, LocalizationService localization, IWorkspace workspace, NavigationService navigation,
    SongActions songs, CollectionActions actions, ArtworkService artwork, DialogService dialogs, IFilePicker files,
    ListeningInsights insights, PreferencesService preferences)
    : DetailPageViewModel(library, localization, workspace, navigation, songs, actions, insights, preferences)
{
    private SongSort _sort = SongSort.Added;

    /// <summary>Sanatçının şarkılarında elle dizilen bir sıra yoktur; "Sanatçı" da her satırda aynı olacağı için yer almaz.</summary>
    public IReadOnlyList<Choice<SongSort>> Sorts =>
    [
        .. new[] { SongSort.Added, SongSort.Title, SongSort.Album, SongSort.ReleaseDate, SongSort.Duration, SongSort.Plays }
            .Select(sort => new Choice<SongSort>(sort, Localization[$"Sort_{sort}"])),
    ];

    /// <summary>Uygulama kapanana dek bütün sanatçılarda geçerlidir; albüm ve liste sayfalarındaki gibi.</summary>
    public Choice<SongSort>? SelectedSort
    {
        get => Sorts.First(choice => choice.Value == _sort);
        set
        {
            if (value is not null && !IsRefreshing && value.Value != _sort)
            {
                _sort = value.Value;
                Refresh();
                List.ShowFromTop();
            }
        }
    }

    public string Biography { get; private set; } = "";

    public string Notes { get; private set; } = "";

    public string Facts { get; private set; } = "";

    public bool HasProfile => Biography.Length + Notes.Length > 0;

    public bool HasNotes => Notes.Length > 0;

    [ObservableProperty]
    public partial IReadOnlyList<GalleryImage> Gallery { get; private set; } = [];

    public bool HasGallery => Gallery.Count > 0;

    /// <summary>0 tümü, 1 birincil, 2 konuk.</summary>
    [ObservableProperty]
    public partial int Tab { get; set; }

    public string AllText => TabText("Artist_AllSongs", null);

    public string PrimaryText => TabText("Artist_PrimarySongs", ArtistRole.Primary);

    public string GuestText => TabText("Artist_GuestSongs", ArtistRole.Guest);

    protected override CollectionCard? FindCard() => Index.Artists.TryGetValue(Id, out var artist) ? Actions.ToCard(artist) : null;

    protected override void ShowDetails()
    {
        var artist = Index.Artists[Id];
        (Biography, Notes) = (artist.Biography, artist.Notes);
        var first = Index.FirstReleaseOfArtist(Id);
        Facts = string.Join(" · ", new[]
        {
            artist.CountryCode is { } code ? CountryNames.NameOf(code, Localization.Language) : null,
            artist.BornOrFormedOn is { } born ? Localization.Format("Artist_Born", born) : null,
            first is null ? null : Localization.Format("Artist_FirstRelease", first),
            string.Join(", ", Index.GenresOfArtist(Id).Select(Localization.NameOf)),
        }.Where(part => !string.IsNullOrEmpty(part)));
        Gallery = [.. Index.ImagesOfArtist(Id).Select((image, index) => new GalleryImage(
            image.Id, new ArtworkSource(Workspace.Artwork, image.ArtworkId), image.Id == artist.PhotoId,
            Localization.Format("Artist_GalleryImage", index + 1)))];
        ShowSongs();
    }

    partial void OnTabChanged(int value)
    {
        ShowSongs();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Şarkının satırına gider; açık sekmede yoksa bütün şarkılara geçer.</summary>
    public void Reveal(Guid songId)
    {
        if (List.Songs.All(song => song.Id != songId))
        {
            Tab = 0;
        }

        List.Reveal(songId);
    }

    private void ShowSongs()
    {
        List.Context = new SongListContext { Source = new(QueueSourceKind.Artist, Id) };
        ArtistRole? role = Tab switch { 1 => ArtistRole.Primary, 2 => ArtistRole.Guest, _ => null };
        List.Show(LibraryQueries.Sort(Index, Index.SongsOfArtist(Id, role), _sort, isReversed: false, Insights.PlaysOf).Select(song => RowOf(song.Id)));
    }

    private string TabText(string key, ArtistRole? role) => $"{Localization[key]} ({Index.SongsOfArtist(Id, role).Count()})";

    public Task MoveImageAsync(GalleryImage image, GalleryImage target)
    {
        var ids = Gallery.Select(item => item.Id).ToList();
        var to = ids.IndexOf(target.Id);
        ids.Remove(image.Id);
        ids.Insert(to, image.Id);
        return Library.ArrangeArtistImagesAsync(Id, ids);
    }

    /// <summary>Yeni ana fotoğraf; eskisi Çöp Kutusu'na gider.</summary>
    [RelayCommand]
    private Task ChangePhotoAsync() => AddImageAsync(asMain: true);

    [RelayCommand]
    private Task AddGalleryImageAsync() => AddImageAsync(asMain: false);

    [RelayCommand]
    private Task MakeMainAsync(GalleryImage image) =>
        Songs.RunAsync(() => Library.SetArtistPhotoAsync(Id, image.Id), _ => Localization["Message_PhotoChanged"]);

    [RelayCommand]
    private Task RemoveImageAsync(GalleryImage image) =>
        Songs.RunAsync(() => Library.RemoveArtistImageAsync(image.Id), _ => Localization["Message_ImageTrashed"]);

    [RelayCommand]
    private Task OpenImageAsync(GalleryImage image) => dialogs.ShowAsync(new ImageViewerViewModel(
        [.. Gallery.Select(item => item.Artwork)], Gallery.ToList().FindIndex(item => item.Id == image.Id), Card!.Title));

    [RelayCommand]
    private async Task ResetAsync()
    {
        if (await dialogs.ShowAsync(new ConfirmDialogViewModel(
            Localization["Confirm_ResetArtistTitle"],
            Localization.Format("Confirm_ResetArtistText", Card!.Title),
            Localization["Artist_Reset"])))
        {
            await Songs.RunAsync(() => Library.ResetArtistAsync(Id), _ => Localization.Format("Message_Updated", Card!.Title));
        }
    }

    private async Task AddImageAsync(bool asMain)
    {
        if (await files.PickImageAsync(Localization["Artist_ChooseImage"]) is { } path)
        {
            await Songs.RunAsync(
                () => artwork.ApplyAsync(path, id => Library.AddArtistImageAsync(Id, id!.Value, asMain)),
                _ => Localization[asMain ? "Message_PhotoChanged" : "Message_ImageAdded"]);
        }
    }
}
