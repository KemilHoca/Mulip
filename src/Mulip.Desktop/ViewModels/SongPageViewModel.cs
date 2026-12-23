using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Mulip.Application.Library;
using Mulip.Application.Listening;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Şarkı sayfasındaki tek bilgi; ör. "Süre: 3:45". Sanatçı, albüm ve liste adları kendi sayfasını açar.</summary>
public sealed record SongFact(string Label, LinkedText Value);

/// <summary>
/// Tek şarkının sayfası: şarkının adına tıklanınca açılır, bütün bilgilerini ve dinlenme sayısını gösterir (22.12.2026).
/// İşlemler, içinde yalnız bu şarkı olan ve onu seçili tutan <see cref="List"/> üzerinden yapılır; böylece listelerdeki sağ
/// tık menüsüyle aynı kod çalışır.
/// </summary>
public sealed partial class SongPageViewModel : LibraryPageViewModel
{
    private readonly IWorkspace _workspace;
    private readonly NavigationService _navigation;
    private readonly SongActions _songs;
    private readonly ListeningHistory _history;
    private readonly ListeningInsights _insights;

    public SongPageViewModel(
        LibraryService library, LocalizationService localization, IWorkspace workspace, NavigationService navigation,
        SongActions songs, ListeningHistory history, ListeningInsights insights, PreferencesService preferences)
        : base(library, localization)
    {
        _workspace = workspace;
        _navigation = navigation;
        _songs = songs;
        _history = history;
        _insights = insights;
        List = new SongListViewModel(songs, localization);
        Statistics = new CollectionStatisticsViewModel(insights, library, preferences, localization, _ => { }) { ShowsSongs = false };
        List.PropertyChanged += OnListChanged;
        _history.Changed += OnHistoryChanged;
    }

    public SongListViewModel List { get; }

    public CollectionStatisticsViewModel Statistics { get; }

    /// <summary>Gösterilen şarkı; silindiyse sayfa geri döner.</summary>
    [ObservableProperty]
    public partial SongRow? Song { get; private set; }

    public IReadOnlyList<SongFact> Facts { get; private set; } = [];

    public string Description { get; private set; } = "";

    public string Notes { get; private set; } = "";

    /// <summary>Sayılan dinlemeler; istatistik sayfasındakiyle aynı kurala göredir.</summary>
    public string PlaysText { get; private set; } = "";

    public string ListenedText { get; private set; } = "";

    public string LastListenedText { get; private set; } = "";

    /// <summary>Bu şarkı çalıyorsa düğme duraklatır.</summary>
    public string PlayText => Localization[List.IsPlaying && List.CurrentSongId == Song?.Id ? "Player_Pause" : "Player_Play"];

    public override void Dispose()
    {
        base.Dispose();
        _history.Changed -= OnHistoryChanged;
        List.PropertyChanged -= OnListChanged;
        List.Dispose();
    }

    protected override void Update()
    {
        var id = _navigation.DetailId ?? Guid.Empty;
        if (LibraryQueries.FindSong(Library.Current, id) is not { } summary)
        {
            Song = null;
            _navigation.LeaveMissing();
            return;
        }

        Song = new SongDetails(Library.Current, _workspace.Artwork, Localization).ToRow(summary);
        List.Show([Song]);
        List.Select(id);
        (Description, Notes) = (summary.Song.Description, summary.Song.Notes);

        // Bilgiler aynıysa liste değişmez: dinleme kaydı gibi bir arka plan yenilemesi yazıları yeniden kursaydı o anki tıklama kaybolurdu.
        Facts = Facts.Keep([.. FactsOf(Song).Where(fact => fact.Value.Text.Length > 0)]);

        var listening = _insights.Songs.GetValueOrDefault(id);
        PlaysText = (listening?.Plays ?? 0).ToString("N0", Localization.Culture);
        ListenedText = Localization.Duration(listening?.Time ?? TimeSpan.Zero);
        LastListenedText = listening is null
            ? Localization["Song_NeverListened"]
            : TimeZoneInfo.ConvertTime(listening.LastAt, _insights.Zone).ToString("d MMMM yyyy HH:mm", Localization.Culture);
        Statistics.Show([id]);
    }

    private IEnumerable<SongFact> FactsOf(SongRow song)
    {
        var playlists = Index.Playlists.Values
            .Where(playlist => Index.TracksOfPlaylist(playlist.Id).Any(track => track.SongId == song.Id))
            .OrderBy(playlist => playlist.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(playlist => new TextPart(playlist.Name, new(AppPage.Playlist, playlist.Id)));
        var album = Index.AlbumOf(song.Id);
        var track = Index.Tracks.GetValueOrDefault(song.Id);
        return
        [
            new(Localization["Song_Artist"], song.ArtistLinks),
            new(Localization["Import_Album"], album is null ? LinkedText.Plain("") : LinkedText.Within(
                Localization.Format("Song_AlbumTrack", album.Title, track!.DiscNumber, track.TrackNumber), album.Title, new(AppPage.Album, album.Id))),
            new(Localization["Import_Genres"], LinkedText.Plain(song.Genres)),
            new(Localization["Import_ReleaseDate"], LinkedText.Plain(song.ReleaseDate)),
            new(Localization["Song_Duration"], LinkedText.Plain(song.Duration)),
            new(Localization["Nav_Playlists"], LinkedText.Join(", ", playlists)),
            new(Localization["Song_LyricsVersion"], LinkedText.Plain(Index.ActiveLyricsOf(song.Id) is { } lyrics ? _songs.Lyrics.NameOf(lyrics) : "")),
            new(Localization["Nav_Videos"], LinkedText.Plain(string.Join(", ", Index.VideosOfSong(song.Id).Select(link => Index.Videos[link.VideoId].Title)))),
            new(Localization["Song_AddedAt"], LinkedText.Plain(song.AddedAt)),
            new(Localization["Song_ModifiedAt"], LinkedText.Plain(song.ModifiedAt)),
            new(Localization["Song_File"], LinkedText.Plain(song.Technical)),
        ];
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => RefreshIfActive();

    private void OnListChanged(object? sender, PropertyChangedEventArgs e) => OnPropertyChanged(nameof(PlayText));
}
