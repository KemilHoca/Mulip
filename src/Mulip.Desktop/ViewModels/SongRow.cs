using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Core.Library;
using Mulip.Desktop.Services;

namespace Mulip.Desktop.ViewModels;

/// <summary>Ekranda gösterilen şarkı. Satırı tanımlayan, adı değil <see cref="Id"/> değeridir.</summary>
public sealed record SongRow(Guid Id, string Title, string Artist, string Duration)
{
    public required string AddedAt { get; init; }

    public required string ModifiedAt { get; init; }

    /// <summary>Birincil ve konuk sanatçılar birlikte.</summary>
    public required string AllArtists { get; init; }

    public ArtworkSource? Artwork { get; init; }

    public string Album { get; init; } = "";

    public bool HasAlbum => Album.Length > 0;

    /// <summary>Albümdeki disk ve parça numarası, ör. <c>1.03</c>.</summary>
    public string TrackNumber { get; init; } = "";

    public int Disc { get; init; }

    public string Genres { get; init; } = "";

    public string ReleaseDate { get; init; } = "";

    public bool IsFavorite { get; init; }

    /// <summary>Albüm, yayın tarihi ve türler; hiçbiri yoksa boştur.</summary>
    public string Profile { get; init; } = "";

    /// <summary>Kaynak ve arşiv dosyasının teknik bilgisi; müzik dosyası yoksa bunu söyler.</summary>
    public string Technical { get; init; } = "";

    /// <summary>Müzik dosyası var mı? Yoksa satır soluk görünür ve çalınamaz.</summary>
    public bool CanPlay { get; init; }

    /// <summary>Kartın altındaki ek satır; ör. önerinin nedeni.</summary>
    public string? Note { get; init; }

    /// <summary>Soluk satırın nedeni.</summary>
    public string? Hint => CanPlay ? null : Technical;
}

/// <summary>Gruplanmış listedeki başlık: sanatçı, albüm veya disk.</summary>
public sealed record SongGroup(string Title);

/// <summary>Şarkının bütün bağlarını ekran satırına çevirir.</summary>
internal sealed class SongDetails(LibraryData library, IFileStore artwork, LocalizationService localization)
{
    private readonly LibraryIndex _index = LibraryIndex.Of(library);

    public SongRow ToRow(SongSummary summary)
    {
        var song = summary.Song;
        var album = _index.AlbumOf(song.Id);
        var track = _index.Tracks.GetValueOrDefault(song.Id);
        var artist = localization.NameOf(summary.Artist);
        var genres = string.Join(", ", _index.GenresOfSong(song.Id).Select(localization.NameOf));
        var date = song.ReleaseDate?.ToString() ?? "";
        var place = album is null ? "" : localization.Format("Song_AlbumTrack", album.Title, track!.DiscNumber, track.TrackNumber);
        return new SongRow(song.Id, song.Title, artist, song.Duration.ToString())
        {
            AddedAt = song.AddedAt.ToLocalTime().ToString("g"),
            ModifiedAt = song.LastModifiedAt.ToLocalTime().ToString("g"),
            AllArtists = string.Join(", ", _index.GuestsOf(song.Id).Select(localization.NameOf).Prepend(artist)),
            Artwork = ArtworkSource.From(artwork, song.ArtworkId),
            Album = album?.Title ?? "",
            TrackNumber = track is null ? "" : $"{track.DiscNumber}.{track.TrackNumber:00}",
            Disc = track?.DiscNumber ?? 0,
            Genres = genres,
            ReleaseDate = date,
            IsFavorite = _index.FavoriteOf(LibraryEntity.Song, song.Id) is not null,
            Profile = string.Join(" · ", new[] { place, date, genres }.Where(text => text.Length > 0)),
            Technical = Technical(song.Id),
            CanPlay = _index.Media.ContainsKey(song.Id),
        };
    }

    private string Technical(Guid songId)
    {
        if (!_index.Media.TryGetValue(songId, out var media))
        {
            return localization["Song_NoFile"];
        }

        var text = localization.Format("Song_Technical", AudioText.Describe(media.Source), AudioText.Describe(media.Archive));
        return media.TrackGain is { } gain ? $"{text} · ReplayGain {gain:+0.0;-0.0} dB" : text;
    }
}
