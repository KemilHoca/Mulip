using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Şarkının albüm, tür ve dosya bilgilerini ekran satırına çevirir. Bağları bir kez dizinler.</summary>
internal sealed class SongDetails(LibraryData library, IMediaStore? store, LocalizationService localization)
{
    private readonly Dictionary<Guid, MediaAsset> _media = library.Media.ToDictionary(media => media.SongId);
    private readonly Dictionary<Guid, AlbumTrack> _tracks = library.AlbumTracks.ToDictionary(track => track.SongId);
    private readonly Dictionary<Guid, Album> _albums = library.Albums.ToDictionary(album => album.Id);
    private readonly Dictionary<Guid, Genre> _genres = library.Genres.ToDictionary(genre => genre.Id);
    private readonly ILookup<Guid, Guid> _songGenres =
        library.SongGenres.ToLookup(relation => relation.SongId, relation => relation.GenreId);

    public SongRow ToRow(SongSummary summary)
    {
        var song = summary.Song;
        return new SongRow(
            song.Id,
            song.Title,
            localization.NameOf(summary.Artist),
            song.Duration.ToString())
        {
            AddedAt = song.AddedAt.ToLocalTime().ToString("g"),
            ModifiedAt = song.LastModifiedAt.ToLocalTime().ToString("g"),
            CanPlay = store is not null && _media.ContainsKey(song.Id),
            ArtworkPath = song.ArtworkId is { } artwork ? store?.PathOf(MediaKind.Artwork, artwork) : null,
            Profile = string.Join(" · ", Profile(song)),
            Technical = Technical(song.Id),
        };
    }

    private IEnumerable<string> Profile(Song song)
    {
        if (_tracks.TryGetValue(song.Id, out var track) && _albums.TryGetValue(track.AlbumId, out var album))
        {
            yield return localization.Format("Song_AlbumTrack", album.Title, track.DiscNumber, track.TrackNumber);
        }

        if (song.ReleaseDate is { } date)
        {
            yield return date.ToString();
        }

        var genres = string.Join(", ", _songGenres[song.Id].Select(id => localization.NameOf(_genres[id])));
        if (genres.Length > 0)
        {
            yield return genres;
        }
    }

    private string Technical(Guid songId)
    {
        if (!_media.TryGetValue(songId, out var media))
        {
            return localization["Song_NoFile"];
        }

        var text = localization.Format("Song_Technical", AudioText.Describe(media.Source), AudioText.Describe(media.Archive));
        return media.TrackGain is { } gain ? $"{text} · ReplayGain {gain:+0.0;-0.0} dB" : text;
    }
}
