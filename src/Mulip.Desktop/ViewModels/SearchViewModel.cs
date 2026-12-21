using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Preferences;
using Mulip.Application.Search;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Tür filtresi ve sonuç sayısı. <paramref name="Kind"/> boşsa "Tümü".</summary>
public sealed record SearchFilter(SearchKind? Kind, string Label);

/// <summary>Sözü eşleşen şarkı ve eşleşen satır.</summary>
public sealed record LyricsResult(SongRow Song, string Line);

/// <summary>Bütün kütüphanede tek kutudan arama (Belge 01 §13).</summary>
public sealed partial class SearchViewModel : LibraryPageViewModel
{
    /// <summary>"Tümü" görünümünde tür başına gösterilen sonuç.</summary>
    private const int PreviewCount = 6;
    private const int RecentLimit = 10;
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(275);

    private readonly IWorkspace _workspace;
    private readonly LyricsIndex _lyrics;
    private readonly PreferencesService _preferences;
    private readonly NavigationService _navigation;
    private CancellationTokenSource? _pending;
    private SearchResults _results = SearchResults.Empty;
    private SearchKind? _kind;

    public SearchViewModel(
        LibraryService library, LocalizationService localization, IWorkspace workspace, LyricsIndex lyrics, PreferencesService preferences,
        NavigationService navigation, SongActions songs, CollectionActions actions)
        : base(library, localization)
    {
        _workspace = workspace;
        _lyrics = lyrics;
        _preferences = preferences;
        _navigation = navigation;
        Songs = songs;
        Actions = actions;
        List = new SongListViewModel(songs, localization) { Context = new() { Source = new(Core.Playback.QueueSourceKind.Search) } };
        _lyrics.Changed += OnLyricsChanged;
    }

    public SongActions Songs { get; }

    public CollectionActions Actions { get; }

    public SongListViewModel List { get; }

    [ObservableProperty]
    public partial string? Text { get; set; } = "";

    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    [ObservableProperty]
    public partial bool IsSearching { get; private set; }

    public IReadOnlyList<SearchFilter> Filters => field = (field ?? []).Keep(
    [
        new(null, Label("Search_All", _results.Total)),
        .. Enum.GetValues<SearchKind>().Select(kind => new SearchFilter(kind, Label($"Search_Kind{kind}", _results.CountOf(kind)))),
    ]);

    public int FilterIndex
    {
        get => _kind is { } kind ? (int)kind + 1 : 0;
        set
        {
            if (value >= 0 && !IsRefreshing && value != FilterIndex)
            {
                _kind = value == 0 ? null : (SearchKind)(value - 1);
                Refresh();
            }
        }
    }

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Artists { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Albums { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CollectionCard> Playlists { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<LyricsResult> Lyrics { get; private set; } = [];

    public bool ShowsAll => _kind is null;

    public bool HasSongs => List.Songs.Count > 0;

    public bool HasNoResults => HasText && !IsSearching && List.Songs.Count + Artists.Count + Albums.Count + Playlists.Count + Lyrics.Count == 0;

    /// <summary>Filtre yüzünden görünmeyen sonuçlar var.</summary>
    public bool HasOtherResults => HasNoResults && _kind is not null && _results.Total > 0;

    /// <summary>Söz tek kelimeyle aranmaz; kullanıcı neden sonuç çıkmadığını bilsin.</summary>
    public bool NeedsMoreWords => HasNoResults && !Text!.Trim().Contains(' ');

    public bool CanImport => _workspace.Media is not null;

    public string NoResultsText => Localization.Format("Search_NoResults", Text?.Trim() ?? "");

    public IReadOnlyList<string> Recent => _preferences.Current.RecentSearches;

    public bool ShowsRecent => !HasText && Recent.Count > 0;

    public bool ShowsHint => !HasText && Recent.Count == 0;

    /// <summary>"Tümü" görünümünde daha fazla şarkı veya söz olduğu için bu türe geçme düğmesi.</summary>
    public bool HasMoreSongs => _kind is null && _results.Songs.Count > PreviewCount;

    public bool HasMoreLyrics => _kind is null && _results.Lyrics.Count > PreviewCount;

    public override void Dispose()
    {
        _pending?.Cancel();
        _lyrics.Changed -= OnLyricsChanged;
        List.Dispose();
        base.Dispose();
    }

    protected override void Update()
    {
        _results = HasText ? GlobalSearch.Find(Library.Current, Text, _lyrics.Lines) : SearchResults.Empty;
        var details = new SongDetails(Library.Current, _workspace.Artwork, Localization);
        SongRow Row(Guid id) => details.ToRow(LibraryQueries.FindSong(Library.Current, id)!);
        List.Show(Take(SearchKind.Song, _results.Songs).Select(Row));
        Artists = Artists.Keep([.. Take(SearchKind.Artist, _results.Artists).Select(id => Actions.ToCard(Index.Artists[id]))]);
        Albums = Albums.Keep([.. Take(SearchKind.Album, _results.Albums).Select(id => Actions.ToCard(Index.Albums[id]))]);
        Playlists = Playlists.Keep([.. Take(SearchKind.Playlist, _results.Playlists).Select(id => Actions.ToCard(Index.Playlists[id]))]);
        Lyrics = Lyrics.Keep([.. Take(SearchKind.Lyrics, _results.Lyrics).Select(match => new LyricsResult(Row(match.SongId), match.Line))]);
    }

    /// <summary>Yazma durunca aranır; yeni tuş bekleyen aramayı iptal eder.</summary>
    partial void OnTextChanged(string? value)
    {
        _pending?.Cancel();
        _pending = new CancellationTokenSource();
        IsSearching = HasText;
        _ = SearchLaterAsync(_pending.Token);
    }

    private async Task SearchLaterAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (HasText)
            {
                await Task.Delay(Delay, cancellationToken);
            }

            IsSearching = false;
            Refresh();
        }
        catch (OperationCanceledException)
        {
            // Yerine daha yeni bir arama geldi.
        }
    }

    /// <summary>Enter'a basınca veya sonuç açılınca arama hatırlanır; yazılan her harf değil.</summary>
    [RelayCommand]
    private Task RememberAsync()
    {
        var text = Text?.Trim() ?? "";
        return text.Length == 0 ? Task.CompletedTask : _preferences.UpdateAsync(current => current with
        {
            RecentSearches = [text, .. current.RecentSearches.Where(item => !string.Equals(item, text, StringComparison.CurrentCultureIgnoreCase)).Take(RecentLimit - 1)],
        });
    }

    [RelayCommand]
    private void UseRecent(string text) => Text = text;

    [RelayCommand]
    private async Task ForgetAsync(string text)
    {
        await _preferences.UpdateAsync(current => current with { RecentSearches = [.. current.RecentSearches.Where(item => item != text)] });
        Refresh();
    }

    [RelayCommand]
    private async Task ForgetAllAsync()
    {
        await _preferences.UpdateAsync(current => current with { RecentSearches = [] });
        Refresh();
    }

    [RelayCommand]
    private void ShowKind(string kind) => FilterIndex = (int)Enum.Parse<SearchKind>(kind) + 1;

    [RelayCommand]
    private void ClearFilter() => FilterIndex = 0;

    [RelayCommand]
    private void ClearText() => Text = "";

    [RelayCommand]
    private void OpenImport() => _navigation.NavigateTo(AppPage.Import);

    /// <summary>Şarkıyı çalar; eşleşen satıra atlanmaz (Belge 01 §13).</summary>
    [RelayCommand]
    private void OpenLyrics(LyricsResult result)
    {
        _ = RememberAsync();
        Songs.Play([.. _results.Lyrics.Select(match => match.SongId)], result.Song.Id, List.Context.Source);
    }

    private IEnumerable<T> Take<T>(SearchKind kind, IReadOnlyList<T> results) =>
        _kind is null ? results.Take(PreviewCount) : _kind == kind ? results : [];

    private string Label(string key, int count) => HasText && !IsSearching ? $"{Localization[key]} ({count})" : Localization[key];

    private void OnLyricsChanged(object? sender, EventArgs e)
    {
        if (HasText)
        {
            RefreshIfActive();
        }
    }
}
