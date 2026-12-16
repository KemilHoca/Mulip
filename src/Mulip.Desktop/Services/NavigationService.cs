namespace Mulip.Desktop.Services;

public enum AppPage
{
    Library,
    Artists,
    Albums,
    Playlists,
    Favorites,
    Videos,
    Import,
    Trash,
    Settings,

    /// <summary>Tek bir sanatçının, albümün veya listenin sayfası; kimliği <see cref="NavigationService.DetailId"/>.</summary>
    Artist,
    Album,
    Playlist,
}

/// <summary>Etkin sayfanın tek kaynağı. Ayrıntı sayfalarından geri dönebilmek için gezilen yolu tutar.</summary>
public sealed class NavigationService
{
    private const int MaxHistory = 50;

    private readonly List<(AppPage Page, Guid? Id)> _history = [];

    public AppPage CurrentPage { get; private set; } = AppPage.Library;

    public Guid? DetailId { get; private set; }

    public bool CanGoBack => _history.Count > 0;

    /// <summary>Sol menüde seçili görünecek sayfa.</summary>
    public AppPage MenuPage => ParentOf(CurrentPage);

    public event EventHandler? CurrentPageChanged;

    public static AppPage ParentOf(AppPage page) => page switch
    {
        AppPage.Artist => AppPage.Artists,
        AppPage.Album => AppPage.Albums,
        AppPage.Playlist => AppPage.Playlists,
        _ => page,
    };

    /// <summary>Menüden sayfa seçilince geri yolu sıfırlanır.</summary>
    public void NavigateTo(AppPage page)
    {
        _history.Clear();
        Show(page, null);
    }

    public void OpenDetail(AppPage page, Guid id)
    {
        if ((CurrentPage, DetailId) == (page, id))
        {
            return;
        }

        _history.Add((CurrentPage, DetailId));
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }

        Show(page, id);
    }

    public void GoBack()
    {
        var (page, id) = _history.Count > 0 ? _history[^1] : (ParentOf(CurrentPage), null);
        if (_history.Count > 0)
        {
            _history.RemoveAt(_history.Count - 1);
        }

        Show(page, id);
    }

    private void Show(AppPage page, Guid? id)
    {
        if ((CurrentPage, DetailId) == (page, id))
        {
            return;
        }

        (CurrentPage, DetailId) = (page, id);
        CurrentPageChanged?.Invoke(this, EventArgs.Empty);
    }
}
