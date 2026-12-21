using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Core.Playback;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>"Nereden çalınıyor" bilgisinin ekrandaki adı ve sayfası.</summary>
internal static class PlaybackSources
{
    public static AppPage Page(this QueueSource source) => source.Kind switch
    {
        QueueSourceKind.Favorites => AppPage.Favorites,
        QueueSourceKind.Artist => AppPage.Artist,
        QueueSourceKind.Album => AppPage.Album,
        QueueSourceKind.Playlist => AppPage.Playlist,
        QueueSourceKind.Shelf => AppPage.Shelf,
        QueueSourceKind.Mix => AppPage.Mix,
        QueueSourceKind.Search => AppPage.Search,
        QueueSourceKind.Statistics => AppPage.Statistics,
        QueueSourceKind.History => AppPage.History,
        _ => AppPage.Library,
    };

    /// <returns>Sanatçı, albüm veya liste silindiyse <c>null</c>.</returns>
    public static string? NameIn(this QueueSource source, LibraryIndex index, LocalizationService localization) => source.Kind switch
    {
        QueueSourceKind.Artist => index.Artists.TryGetValue(source.Id ?? default, out var artist) ? localization.NameOf(artist) : null,
        QueueSourceKind.Album => index.Albums.GetValueOrDefault(source.Id ?? default)?.Title,
        QueueSourceKind.Playlist => index.Playlists.GetValueOrDefault(source.Id ?? default)?.Name,
        QueueSourceKind.Shelf => source.Id is { } id ? localization[$"Home_{HomeShelves.SectionOf(id)}"] : null,
        _ => localization[$"Nav_{source.Page()}"],
    };

    /// <summary>Sanatçının sayfasını açan adı.</summary>
    public static TextPart LinkTo(this LocalizationService localization, Artist artist) => new(localization.NameOf(artist), new(AppPage.Artist, artist.Id));
}
