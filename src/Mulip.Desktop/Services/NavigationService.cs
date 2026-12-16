namespace Mulip.Desktop.Services;

public enum AppPage
{
    Library,
    Import,
    Trash,
    Settings,
}

/// <summary>Etkin sayfanın tek kaynağı.</summary>
public sealed class NavigationService
{
    public AppPage CurrentPage { get; private set; } = AppPage.Library;

    public event EventHandler? CurrentPageChanged;

    public void NavigateTo(AppPage page)
    {
        if (CurrentPage == page)
        {
            return;
        }

        CurrentPage = page;
        CurrentPageChanged?.Invoke(this, EventArgs.Empty);
    }
}
