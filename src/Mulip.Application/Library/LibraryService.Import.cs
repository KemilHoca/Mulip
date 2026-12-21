using Mulip.Application.Import;
using Mulip.Application.Lyrics;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;

namespace Mulip.Application.Library;

/// <summary>Müzik dosyası hazır olan ve kütüphaneye eklenecek şarkı.</summary>
public sealed record ImportedSong
{
    public required Guid SongId { get; init; }

    public required ImportFields Fields { get; init; }

    public required IReadOnlyDictionary<string, string> AdditionalMetadata { get; init; }

    public required SongDuration Duration { get; init; }

    public required DateTimeOffset AddedAt { get; init; }

    public required MediaAsset Media { get; init; }

    public Guid? ArtworkId { get; init; }

    /// <summary>Dosyaya gömülü söz; metni <see cref="SongId"/> adıyla zaten kaydedilmiştir.</summary>
    public LyricsText? Lyrics { get; init; }

    /// <summary>Albüm profili yoksa bu kimlikle oluşturulur; albümsüz şarkıda boştur (bağımsız Single).</summary>
    public Guid? AlbumId { get; init; }
}

/// <content>İçe aktarma oturumunun kütüphane işlemleri.</content>
public sealed partial class LibraryService
{
    /// <summary>Şarkıyı, müzik dosyasını, sanatçı, albüm ve tür bağlarını tek kayıtta ekler.</summary>
    public Task<LibraryResult> ImportSongAsync(ImportedSong imported) => ChangeAsync((library, now) =>
    {
        if (string.IsNullOrWhiteSpace(imported.Fields.Title) || library.Songs.Any(song => song.Id == imported.SongId))
        {
            return Failed(LibraryError.InvalidFields);
        }

        var created = new List<Guid>();
        var artists = library.Artists.ToList();
        var genres = library.Genres.ToList();
        var albums = library.Albums.ToList();

        var primary = ArtistFor(imported.Fields.PrimaryArtist);
        var relations = new List<SongArtistRelation> { SongArtistRelation.CreatePrimary(imported.SongId, primary, now) };
        relations.AddRange(imported.Fields.GuestArtists
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(ArtistFor)
            .Where(id => id != primary && id != Artist.Unknown.Id)
            .Distinct()
            .Select((id, index) => SongArtistRelation.CreatePrimary(imported.SongId, id, now)
                with { Role = ArtistRole.Guest, Order = index + 1 })
            .ToList());

        var genreRelations = imported.Fields.Genres
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(GenreFor)
            .Distinct()
            .Select(id => new SongGenre { Id = Guid.NewGuid(), SongId = imported.SongId, GenreId = id, LastModifiedAt = now })
            .ToList();

        var tracks = library.AlbumTracks;
        if (imported.AlbumId is { } albumId)
        {
            if (albums.All(album => album.Id != albumId))
            {
                albums.Add(new Album { Id = albumId, Title = imported.Fields.Album.Trim(), LastModifiedAt = now });
                created.Add(albumId);
            }

            tracks = [.. tracks, PlaceInAlbum(albumId)];
        }

        var song = new Song
        {
            Id = imported.SongId,
            Title = imported.Fields.Title.Trim(),
            Duration = imported.Duration,
            ReleaseDate = PartialDate.TryParse(imported.Fields.ReleaseDate, out var date) ? date : null,
            Description = imported.Fields.Description,
            Notes = imported.Fields.Notes,
            ArtworkId = imported.ArtworkId,
            AdditionalMetadata = imported.AdditionalMetadata,
            AddedAt = imported.AddedAt,
            LastModifiedAt = now,
        };

        return (library with
        {
            Songs = [.. library.Songs, song],
            Artists = artists,
            SongArtists = [.. library.SongArtists, .. relations],
            Genres = genres,
            SongGenres = [.. library.SongGenres, .. genreRelations],
            Albums = albums,
            AlbumTracks = tracks,
            Media = [.. library.Media, imported.Media],
            Lyrics = imported.Lyrics is null
                ? library.Lyrics
                : [.. library.Lyrics, CreateLyrics(library, imported.SongId, new LyricsDraft("", "", "", imported.Lyrics), imported.SongId, now)],
        }, LibraryResult.Success with { Id = imported.SongId, CreatedProfiles = created });

        Guid ArtistFor(string name)
        {
            if (imported.Fields.ChosenArtists.TryGetValue(name, out var chosen) && artists.Any(artist => artist.Id == chosen))
            {
                return chosen;
            }

            // Toplu aktarmada aynı ad tek profildir. Birden çok varsa en çok şarkısı olan seçilir (ön izlemede uyarılır).
            var known = LibraryQueries.FindArtistsByName(library with { Artists = artists }, name);
            if (known.Count > 0)
            {
                return known.MaxBy(artist => library.SongArtists.Count(relation => relation.ArtistId == artist.Id))!.Id;
            }

            var artist = new Artist { Id = Guid.NewGuid(), Name = name.Trim(), LastModifiedAt = now };
            artists.Add(artist);
            created.Add(artist.Id);
            return artist.Id;
        }

        Guid GenreFor(string name)
        {
            if (LibraryQueries.MatchGenre(genres, name) is { } known)
            {
                return known.Id;
            }

            var genre = new Genre { Id = Guid.NewGuid(), Name = name.Trim(), LastModifiedAt = now };
            genres.Add(genre);
            created.Add(genre.Id);
            return genre.Id;
        }

        AlbumTrack PlaceInAlbum(Guid albumId)
        {
            // Etiketteki numara boşsa kullanılır; yoksa veya doluysa diskin sonuna eklenir.
            var disc = imported.Fields.DiscNumber ?? 1;
            var taken = library.AlbumTracks
                .Where(track => track.AlbumId == albumId && track.DiscNumber == disc)
                .Select(track => track.TrackNumber)
                .ToHashSet();
            var wanted = imported.Fields.TrackNumber ?? 0;
            return new AlbumTrack
            {
                Id = Guid.NewGuid(),
                AlbumId = albumId,
                SongId = imported.SongId,
                DiscNumber = disc,
                TrackNumber = wanted > 0 && !taken.Contains(wanted) ? wanted : taken.DefaultIfEmpty(0).Max() + 1,
                LastModifiedAt = now,
            };
        }
    });

    /// <summary>Oturumu geri alır: eklediği şarkıları, kopyalarını ve başka yerde kullanılmayan profillerini kaldırır.</summary>
    public Task<LibraryResult> RemoveImportedAsync(IReadOnlyCollection<Guid> songIds, IReadOnlyCollection<Guid> createdProfiles) =>
        ChangeAsync((library, now) =>
        {
            var ids = songIds.ToHashSet();
            var remaining = WithoutSongs(library, ids, now) with
            {
                Trash = [.. library.Trash.Where(item => !ids.Contains(item.Song.Id))],
            };

            var used = remaining.SongArtists.Concat(remaining.Trash.SelectMany(item => item.Artists)).Select(relation => relation.ArtistId)
                .Concat(remaining.SongGenres.Concat(remaining.Trash.SelectMany(item => item.Genres)).Select(relation => relation.GenreId))
                .Concat(remaining.ArtistGenres.SelectMany(relation => new[] { relation.ArtistId, relation.GenreId }))
                .Concat(remaining.ArtistImages.Select(image => image.ArtistId))
                .Concat(remaining.Favorites.Select(favorite => favorite.TargetId))
                .Concat(remaining.AlbumTracks.Concat(remaining.Trash.Select(item => item.Album).OfType<AlbumTrack>()).Select(track => track.AlbumId))
                .ToHashSet();
            var unused = createdProfiles.Where(id => !used.Contains(id)).ToHashSet();

            return (remaining with
            {
                Artists = [.. remaining.Artists.Where(artist => !unused.Contains(artist.Id))],
                Genres = [.. remaining.Genres.Where(genre => !unused.Contains(genre.Id))],
                Albums = [.. remaining.Albums.Where(album => !unused.Contains(album.Id))],
            }, LibraryResult.Success);
        }, saved: _history.Clear);

    public Task<LibraryResult> SetAlbumGainAsync(Guid albumId, Loudness? loudness) => ChangeAsync((library, now) =>
        library.Albums.All(album => album.Id != albumId)
            ? Failed(LibraryError.NotFound)
            : (library with
            {
                Albums = [.. library.Albums.Select(album => album.Id == albumId
                    ? album with { AlbumGain = loudness?.Gain, AlbumPeak = loudness?.Peak, LastModifiedAt = now }
                    : album)],
            }, LibraryResult.Success));
}
