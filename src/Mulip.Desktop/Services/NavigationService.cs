namespace Mulip.Desktop.Services;

public enum AppPage
{
    Home,
    Search,
    Library,
    Artists,
    Albums,
    Playlists,
    Favorites,
    Videos,
    Mix,
    Statistics,
    Import,
    Trash,
    Settings,
    Help,
    About,

    /// <summary>Tek bir sanatçının, albümün veya listenin sayfası; kimliği <see cref="NavigationService.DetailId"/>.</summary>
    Artist,
    Album,
    Playlist,

    /// <summary>Tek şarkının bütün bilgileri; şarkının adına tıklanınca açılır.</summary>
    Song,

    /// <summary>İstatistiklerden açılan dinleme geçmişi.</summary>
    History,

    /// <summary>Ana ekran rafının "Tümünü Gör" sayfası.</summary>
    Shelf,
}

/// <summary>
/// Etkin sayfanın tek kaynağı. Geri ve ileri gidebilmek için gezilen yolu tarayıcı gibi tutar: menüden seçilen sayfalar da
/// yola girer, geri gidildikten sonra yeni bir sayfa açılınca ileri yolu silinir (özellik turu 2, 21. madde).
/// </summary>
public sealed class NavigationService
{
    private const int MaxHistory = 50;

    private readonly List<(AppPage Page, Guid? Id)> _history = [];
    private readonly List<(AppPage Page, Guid? Id)> _future = [];

    public AppPage CurrentPage { get; private set; } = AppPage.Home;

    public Guid? DetailId { get; private set; }

    public bool CanGoBack => _history.Count > 0;

    public bool CanGoForward => _future.Count > 0;

    /// <summary>Sol menüde seçili görünecek sayfa.</summary>
    public AppPage MenuPage => ParentOf(CurrentPage);

    public event EventHandler? CurrentPageChanged;

    public static AppPage ParentOf(AppPage page) => page switch
    {
        AppPage.Artist => AppPage.Artists,
        AppPage.Album => AppPage.Albums,
        AppPage.Playlist => AppPage.Playlists,
        AppPage.Song => AppPage.Library,
        AppPage.History => AppPage.Statistics,
        AppPage.Shelf => AppPage.Home,
        _ => page,
    };

    /// <summary>Hesap açılırken ilk gösterilecek sayfa; geri yolu bununla başlar.</summary>
    public void StartAt(AppPage page)
    {
        _history.Clear();
        _future.Clear();
        Show(page, null);
    }

    public void NavigateTo(AppPage page) => Open(page, null);

    public void OpenDetail(AppPage page, Guid id) => Open(page, id);

    /// <summary>Gezilen yolda bir adım geri gider; yol boşsa ayrıntı sayfasından üst sayfasına döner.</summary>
    public void GoBack()
    {
        if (_history.Count > 0)
        {
            Step(_history, _future);
        }
        else
        {
            LeaveToParent();
        }
    }

    /// <summary>Geri gelinen sayfaya yeniden gider; öyle bir sayfa yoksa bir şey yapmaz.</summary>
    public void GoForward()
    {
        if (_future.Count > 0)
        {
            Step(_future, _history);
        }
    }

    /// <summary>
    /// Gösterilen kayıt silindi: sayfası gezilen yoldan da çıkarılır, yoksa geri ve ileri olmayan bir sayfayı açmaya çalışırdı.
    /// </summary>
    public void LeaveMissing()
    {
        var missing = (CurrentPage, DetailId);
        _history.RemoveAll(entry => entry == missing);
        _future.RemoveAll(entry => entry == missing);
        if (_history.Count > 0)
        {
            var (page, id) = _history[^1];
            _history.RemoveAt(_history.Count - 1);
            Show(page, id);
        }
        else
        {
            LeaveToParent();
        }
    }

    private void LeaveToParent() => Show(ParentOf(CurrentPage), null);

    private void Open(AppPage page, Guid? id)
    {
        if ((CurrentPage, DetailId) == (page, id))
        {
            return;
        }

        _future.Clear();
        _history.Add((CurrentPage, DetailId));
        if (_history.Count > MaxHistory)
        {
            _history.RemoveAt(0);
        }

        Show(page, id);
    }

    private void Step(List<(AppPage Page, Guid? Id)> from, List<(AppPage Page, Guid? Id)> to)
    {
        var (page, id) = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add((CurrentPage, DetailId));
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
