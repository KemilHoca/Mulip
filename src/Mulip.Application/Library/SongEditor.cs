using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <summary>Şarkı alanlarını ve bağlarını değiştirir. Tek şarkı formu ile toplu düzenleme aynı kuralları kullanır.</summary>
internal static class SongEditor
{
    /// <summary>
    /// Toplu düzenleme: yalnız <paramref name="changes"/> içinde dolu olan alanları seçilen şarkılara uygular.
    /// Yeni sanatçı adı yazılmışsa sanatçı profili de oluşturulur. Örnek: 5 şarkıda yalnız türü değiştirmek başlıkları bozmaz.
    /// </summary>
    public static LibraryData Apply(LibraryData library, IReadOnlyList<Guid> songIds, SongChanges changes, DateTimeOffset now)
    {
        var ids = songIds.ToHashSet();
        if (changes.PrimaryArtist is { } primary)
        {
            (library, var artistId) = ArtistFor(library, primary, now);
            library = SetPrimaryArtist(library, ids, artistId, now);
        }

        if (changes.Guests is { } guests)
        {
            var artistIds = new List<Guid>();
            foreach (var guest in guests)
            {
                (library, var artistId) = ArtistFor(library, guest, now);
                artistIds.Add(artistId);
            }

            library = SetGuests(library, ids, artistIds, now);
        }

        if (changes.Genres is { } genres)
        {
            (library, var genreIds) = GenresFor(library, genres, now);
            library = library with
            {
                SongGenres = Relink(library.SongGenres, ids, genreIds, relation => relation.SongId, relation => relation.GenreId,
                    (songId, genreId) => new SongGenre { Id = Guid.NewGuid(), SongId = songId, GenreId = genreId, LastModifiedAt = now }),
            };
        }

        if (changes.Album is { Value: null })
        {
            library = AlbumOrder.Remove(library, ids, now);
        }
        else if (changes.Album is { Value: { } album })
        {
            (library, var albumId) = AlbumFor(library, album, now);
            library = AlbumOrder.Add(library, albumId, songIds, now);
        }

        if (changes.IsFavorite is { } isFavorite)
        {
            library = FavoriteMarks.Set(library, LibraryEntity.Song, songIds, isFavorite, now);
        }

        return UpdateFields(library, ids, changes, now);
    }

    public static (LibraryData Library, IReadOnlyList<Guid> GenreIds) GenresFor(
        LibraryData library, IReadOnlyList<ProfileRef> genres, DateTimeOffset now)
    {
        var all = library.Genres.ToList();
        var ids = new List<Guid>();
        foreach (var genre in genres)
        {
            if ((genre.Id ?? LibraryQueries.FindGenre(all, genre.Name)?.Id) is { } known)
            {
                ids.Add(known);
                continue;
            }

            var created = new Genre { Id = Guid.NewGuid(), Name = genre.Name.Trim(), LastModifiedAt = now };
            all.Add(created);
            ids.Add(created.Id);
        }

        return (all.Count == library.Genres.Count ? library : library with { Genres = all }, [.. ids.Distinct()]);
    }

    /// <summary>Sahiplerin bağlarını istenen hedeflere getirir; değişmeyen bağ kendi kimliğini korur.</summary>
    public static IReadOnlyList<T> Relink<T>(
        IReadOnlyList<T> relations, IReadOnlySet<Guid> owners, IReadOnlyList<Guid> targets,
        Func<T, Guid> ownerOf, Func<T, Guid> targetOf, Func<Guid, Guid, T> create)
    {
        var kept = relations.Where(relation => !owners.Contains(ownerOf(relation)) || targets.Contains(targetOf(relation))).ToList();
        var existing = kept.Where(relation => owners.Contains(ownerOf(relation)))
            .Select(relation => (ownerOf(relation), targetOf(relation))).ToHashSet();
        return
        [
            .. kept,
            .. from owner in owners
               from target in targets
               where !existing.Contains((owner, target))
               select create(owner, target),
        ];
    }

    private static (LibraryData Library, Guid ArtistId) ArtistFor(LibraryData library, ProfileRef artist, DateTimeOffset now)
    {
        if (artist.Id is { } id)
        {
            return (library, id);
        }

        var created = new Artist { Id = Guid.NewGuid(), Name = artist.Name.Trim(), LastModifiedAt = now };
        return (library with { Artists = [.. library.Artists, created] }, created.Id);
    }

    private static (LibraryData Library, Guid AlbumId) AlbumFor(LibraryData library, ProfileRef album, DateTimeOffset now)
    {
        if (album.Id is { } id)
        {
            return (library, id);
        }

        var created = new Album { Id = Guid.NewGuid(), Title = album.Name.Trim(), LastModifiedAt = now };
        return (library with { Albums = [.. library.Albums, created] }, created.Id);
    }

    private static LibraryData SetPrimaryArtist(LibraryData library, HashSet<Guid> songIds, Guid artistId, DateTimeOffset now) =>
        library with
        {
            // Birincil olan sanatçı aynı şarkıda ayrıca konuk olamaz.
            SongArtists =
            [
                .. library.SongArtists
                    .Where(relation => !(songIds.Contains(relation.SongId) && relation.Role == ArtistRole.Guest && relation.ArtistId == artistId))
                    .Select(relation => songIds.Contains(relation.SongId) && relation.Role == ArtistRole.Primary && relation.ArtistId != artistId
                        ? relation with { ArtistId = artistId, LastModifiedAt = now }
                        : relation),
            ],
        };

    private static LibraryData SetGuests(LibraryData library, HashSet<Guid> songIds, IReadOnlyList<Guid> artistIds, DateTimeOffset now)
    {
        var current = library.SongArtists.Where(relation => songIds.Contains(relation.SongId)).ToList();
        var existing = current.Where(relation => relation.Role == ArtistRole.Guest)
            .ToDictionary(relation => (relation.SongId, relation.ArtistId));
        var primaries = current.Where(relation => relation.Role == ArtistRole.Primary)
            .ToDictionary(relation => relation.SongId, relation => relation.ArtistId);
        var guests =
            from songId in songIds
            from guest in artistIds.Distinct()
                .Where(id => id != Artist.Unknown.Id && id != primaries.GetValueOrDefault(songId))
                .Select((artistId, index) => (ArtistId: artistId, Order: index + 1))
            select existing.TryGetValue((songId, guest.ArtistId), out var relation)
                ? relation.Order == guest.Order ? relation : relation with { Order = guest.Order, LastModifiedAt = now }
                : SongArtistRelation.CreatePrimary(songId, guest.ArtistId, now) with { Role = ArtistRole.Guest, Order = guest.Order };

        return library with
        {
            SongArtists =
            [
                .. library.SongArtists.Where(relation => relation.Role == ArtistRole.Primary || !songIds.Contains(relation.SongId)),
                .. guests,
            ],
        };
    }

    private static LibraryData UpdateFields(LibraryData library, HashSet<Guid> songIds, SongChanges changes, DateTimeOffset now)
    {
        var replaced = new List<TrashedImage>();
        var songs = library.Songs.Select(song =>
        {
            if (!songIds.Contains(song.Id))
            {
                return song;
            }

            var updated = song with
            {
                ReleaseDate = changes.ReleaseDate is null ? song.ReleaseDate : changes.ReleaseDate.Value,
                Description = changes.Description ?? song.Description,
                Notes = changes.Notes ?? song.Notes,
                ArtworkId = changes.Artwork is null ? song.ArtworkId : changes.Artwork.Value,
            };
            if (song.ArtworkId is { } old && updated.ArtworkId != old)
            {
                replaced.Add(ImageTrash.Create(old, LibraryEntity.Song, song.Id, now));
            }

            return updated == song ? song : updated with { LastModifiedAt = now };
        }).ToList();

        return library with
        {
            Songs = songs,
            TrashedImages = replaced.Count == 0 ? library.TrashedImages : [.. library.TrashedImages, .. replaced],
        };
    }
}

/// <summary>Albüm parça sırası. Her diskin numaraları 1'den başlar ve boşluksuzdur (Belge 01 §8.2).</summary>
internal static class AlbumOrder
{
    /// <summary>Şarkıları verilen sırayla son diskin sonuna ekler; başka albümdekiler oradan çıkar.</summary>
    public static LibraryData Add(LibraryData library, Guid albumId, IReadOnlyList<Guid> songIds, DateTimeOffset now)
    {
        var here = library.AlbumTracks.Where(track => track.AlbumId == albumId).ToList();
        var added = songIds.Distinct().Except(here.Select(track => track.SongId)).ToList();
        if (added.Count == 0)
        {
            return library;
        }

        library = Remove(library, added.ToHashSet(), now);
        var disc = here.Select(track => track.DiscNumber).DefaultIfEmpty(1).Max();
        var last = here.Where(track => track.DiscNumber == disc).Select(track => track.TrackNumber).DefaultIfEmpty(0).Max();
        return library with
        {
            AlbumTracks =
            [
                .. library.AlbumTracks,
                .. added.Select((songId, index) => new AlbumTrack
                {
                    Id = Guid.NewGuid(),
                    AlbumId = albumId,
                    SongId = songId,
                    DiscNumber = disc,
                    TrackNumber = last + index + 1,
                    LastModifiedAt = now,
                }),
            ],
        };
    }

    /// <summary>Şarkıları albümlerinden çıkarır ve kalan parça numaralarındaki boşlukları kapatır.</summary>
    public static LibraryData Remove(LibraryData library, IReadOnlySet<Guid> songIds, DateTimeOffset now)
    {
        var removed = library.AlbumTracks.Where(track => songIds.Contains(track.SongId)).ToList();
        return removed.Count == 0
            ? library
            : CloseGaps(
                library with { AlbumTracks = [.. library.AlbumTracks.Where(track => !songIds.Contains(track.SongId))] },
                removed.Select(track => (track.AlbumId, track.DiscNumber)).ToHashSet(),
                now);
    }

    /// <summary>Silinmişken saklanan bağları yerine koyar: şarkı eski numarasına döner, sonrakiler kayar.</summary>
    public static LibraryData Reinsert(LibraryData library, IReadOnlyList<AlbumTrack> tracks, DateTimeOffset now) => CloseGaps(
        library with { AlbumTracks = [.. library.AlbumTracks, .. tracks] },
        tracks.Select(track => (track.AlbumId, track.DiscNumber)).ToHashSet(),
        now,
        tracks.Select(track => track.Id).ToHashSet());

    /// <param name="order">Albümün yeni sırası: şarkı ve disk numarası.</param>
    public static LibraryData Arrange(
        LibraryData library, Guid albumId, IReadOnlyList<(Guid SongId, int Disc)> order, DateTimeOffset now)
    {
        var places = order.GroupBy(item => item.Disc)
            .SelectMany(disc => disc.Select((item, index) => (item.SongId, item.Disc, Track: index + 1)))
            .ToDictionary(item => item.SongId);
        return library with
        {
            AlbumTracks = [.. library.AlbumTracks.Select(track =>
                track.AlbumId == albumId && places.TryGetValue(track.SongId, out var place)
                && (place.Disc, place.Track) != (track.DiscNumber, track.TrackNumber)
                    ? track with { DiscNumber = place.Disc, TrackNumber = place.Track, LastModifiedAt = now }
                    : track)],
        };
    }

    private static LibraryData CloseGaps(
        LibraryData library, HashSet<(Guid, int)> discs, DateTimeOffset now, IReadOnlySet<Guid>? returning = null)
    {
        var numbers = library.AlbumTracks
            .Where(track => discs.Contains((track.AlbumId, track.DiscNumber)))
            .GroupBy(track => (track.AlbumId, track.DiscNumber))
            .SelectMany(disc => disc.OrderBy(track => track.TrackNumber)
                .ThenBy(track => returning?.Contains(track.Id) != true)
                .Select((track, index) => (track.Id, Number: index + 1)))
            .ToDictionary(item => item.Id, item => item.Number);
        return library with
        {
            AlbumTracks = [.. library.AlbumTracks.Select(track =>
                numbers.TryGetValue(track.Id, out var number) && number != track.TrackNumber
                    ? track with { TrackNumber = number, LastModifiedAt = now }
                    : track)],
        };
    }
}

internal static class FavoriteMarks
{
    /// <summary>Favori işaretlerini ekler veya kaldırır. Yeni favoriler sıranın sonuna eklenir.</summary>
    public static LibraryData Set(
        LibraryData library, LibraryEntity target, IReadOnlyList<Guid> ids, bool isFavorite, DateTimeOffset now)
    {
        var selected = ids.ToHashSet();
        var marked = library.Favorites.Where(favorite => favorite.Target == target && selected.Contains(favorite.TargetId)).ToHashSet();
        if (!isFavorite)
        {
            return marked.Count == 0 ? library : library with { Favorites = [.. library.Favorites.Where(favorite => !marked.Contains(favorite))] };
        }

        var missing = ids.Distinct().Except(marked.Select(favorite => favorite.TargetId)).ToList();
        if (missing.Count == 0)
        {
            return library;
        }

        var last = library.Favorites.Where(favorite => favorite.Target == target).Select(favorite => favorite.Order).DefaultIfEmpty(0).Max();
        return library with
        {
            Favorites =
            [
                .. library.Favorites,
                .. missing.Select((id, index) => new Favorite
                {
                    Id = Guid.NewGuid(),
                    Target = target,
                    TargetId = id,
                    Order = last + index + 1,
                    AddedAt = now,
                    LastModifiedAt = now,
                }),
            ],
        };
    }
}

internal static class ImageTrash
{
    /// <summary>Çöp Kutusu'na giden görsel kaydını oluşturur; görselin kime ait olduğu geri yükleme için saklanır.</summary>
    public static TrashedImage Create(Guid artworkId, LibraryEntity owner, Guid ownerId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        ArtworkId = artworkId,
        Owner = owner,
        OwnerId = ownerId,
        DeletedAt = now,
    };
}
