using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Preferences;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Preferences;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Sağ panelin sekmesi. İçeriğin görünümünü <c>SidePanelTemplate</c> türüne göre seçer.</summary>
public sealed record SidePanelTabItem(SidePanelTab Kind, string Title, object Content);

/// <summary>Oynatıcıdaki şarkının birincil sanatçısı.</summary>
public sealed partial class PlayingArtistViewModel : ObservableObject, IDisposable
{
    private readonly LibraryService _library;
    private readonly PlaybackService _playback;
    private readonly IWorkspace _workspace;
    private readonly NavigationService _navigation;
    private readonly LocalizationService _localization;

    public PlayingArtistViewModel(
        LibraryService library, PlaybackService playback, IWorkspace workspace, NavigationService navigation, LocalizationService localization)
    {
        _library = library;
        _playback = playback;
        _workspace = workspace;
        _navigation = navigation;
        _localization = localization;
        _library.Changed += OnChanged;
        _playback.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    public bool HasArtist => Artist is not null;

    public string Name => Artist is { } artist ? _localization.NameOf(artist) : "";

    public ArtworkSource? Photo => Artist is { } artist ? ArtworkSource.From(_workspace.Artwork, Index.PhotoOf(artist)) : null;

    public string Biography => Artist?.Biography ?? "";

    /// <summary>Ülke, ilk yayın ve şarkı sayısı; bilinmeyenler atlanır.</summary>
    public string Facts => Artist is not { } artist ? "" : string.Join(" · ", new[]
    {
        artist.CountryCode is { } code ? CountryNames.NameOf(code, _localization.Language) : null,
        Index.FirstReleaseOfArtist(artist.Id) is { } first ? _localization.Format("Artist_FirstRelease", first) : null,
        _localization.Format("Library_Count", Index.SongsOfArtist(artist.Id).Count()),
    }.Where(text => !string.IsNullOrEmpty(text)));

    public string Genres => Artist is { } artist
        ? string.Join(", ", Index.GenresOfArtist(artist.Id).Select(genre => _localization.NameOf(genre)))
        : "";

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    private Artist? Artist => _playback.CurrentSong?.Artist;

    public void Dispose()
    {
        _library.Changed -= OnChanged;
        _playback.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
    }

    [RelayCommand]
    private void Open()
    {
        if (Artist is { } artist)
        {
            _navigation.OpenDetail(AppPage.Artist, artist.Id);
        }
    }

    private void OnChanged(object? sender, EventArgs e) => OnPropertyChanged(string.Empty);
}

/// <summary>Ayarlardaki sekme satırı: görünürlük ve sıra.</summary>
public sealed partial class SidePanelSettingRow(SidePanelTab tab, string title, bool isVisible, SidePanelSettingsViewModel owner) : ObservableObject
{
    public SidePanelTab Tab { get; } = tab;

    public string Title { get; } = title;

    public bool IsVisible
    {
        get => isVisible;
        set => _ = owner.SetVisibleAsync(Tab, value);
    }

    [RelayCommand]
    private Task MoveAsync(string direction) => owner.MoveAsync(Tab, direction == "up" ? -1 : 1);
}

/// <summary>Sağ panel sekmelerinin sırası ve görünürlüğü. Görünen sekmeler sırasıyla saklanır.</summary>
public sealed class SidePanelSettingsViewModel : ObservableObject, IDisposable
{
    private readonly PreferencesService _preferences;
    private readonly LocalizationService _localization;

    public SidePanelSettingsViewModel(PreferencesService preferences, LocalizationService localization)
    {
        _preferences = preferences;
        _localization = localization;
        _preferences.Changed += OnChanged;
        _localization.LanguageChanged += OnChanged;
    }

    /// <summary>Önce görünenler kendi sırasıyla, sonra gizlenenler.</summary>
    public IReadOnlyList<SidePanelSettingRow> Rows =>
    [
        .. Visible.Concat(Enum.GetValues<SidePanelTab>().Except(Visible))
            .Select(tab => new SidePanelSettingRow(tab, _localization[$"Panel_{tab}"], Visible.Contains(tab), this)),
    ];

    private IReadOnlyList<SidePanelTab> Visible => _preferences.Current.SidePanelTabs;

    public void Dispose()
    {
        _preferences.Changed -= OnChanged;
        _localization.LanguageChanged -= OnChanged;
    }

    /// <summary>Son görünen sekme gizlenemez; paneli kapatmak için ayrı düğme vardır.</summary>
    public Task SetVisibleAsync(SidePanelTab tab, bool isVisible)
    {
        IReadOnlyList<SidePanelTab> tabs = [.. Visible.Where(other => other != tab), .. isVisible ? [tab] : Array.Empty<SidePanelTab>()];
        if (tabs.Count > 0)
        {
            return SaveAsync(tabs);
        }

        OnPropertyChanged(nameof(Rows));
        return Task.CompletedTask;
    }

    public Task MoveAsync(SidePanelTab tab, int step)
    {
        var tabs = Visible.ToList();
        var index = tabs.IndexOf(tab);
        var target = index + step;
        if (index < 0 || target < 0 || target >= tabs.Count)
        {
            return Task.CompletedTask;
        }

        (tabs[index], tabs[target]) = (tabs[target], tabs[index]);
        return SaveAsync(tabs);
    }

    private Task SaveAsync(IReadOnlyList<SidePanelTab> tabs) =>
        _preferences.UpdateAsync(current => current with { SidePanelTabs = tabs });

    private void OnChanged(object? sender, EventArgs e) => OnPropertyChanged(nameof(Rows));
}
