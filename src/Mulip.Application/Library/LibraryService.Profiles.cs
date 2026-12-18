using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <content>Sanatçı, albüm, çalma listesi, tür, favori ve özel sıra.</content>
public sealed partial class LibraryService
{
    /// <summary>Yeni sanatçı profili oluşturur. Aynı adlı başka sanatçı olabilir; kayıtlar kimlikle (UUID) ayrılır.</summary>
    public Task<LibraryResult> AddArtistAsync(ArtistDraft draft) => ChangeAsync(LibraryOperation.AddArtist, (library, now) =>
    {
        var artist = new Artist { Id = Guid.NewGuid(), Name = "", LastModifiedAt = now };
        return EditArtist(library with { Artists = [.. library.Artists, artist] }, artist.Id, draft, now);
    });

    /// <summary>Sanatçı profilinin bilgilerini değiştirir; Unknown Artist değiştirilemez.</summary>
    public Task<LibraryResult> UpdateArtistAsync(Guid artistId, ArtistDraft draft) =>
        ChangeAsync(LibraryOperation.EditArtist, (library, now) => EditArtist(library, artistId, draft, now));

    /// <summary>Ad, kimlik ve şarkı bağları kalır; diğer profil bilgileri temizlenir, görseller Çöp Kutusu'na gider.</summary>
    public Task<LibraryResult> ResetArtistAsync(Guid artistId) => ChangeAsync(LibraryOperation.ResetArtist, (library, now) =>
    {
        if (FindEditable(library, artistId) is not { } artist)
        {
            return Failed(artistId == Artist.Unknown.Id ? LibraryError.Protected : LibraryError.NotFound);
        }

        return Done(library with
        {
            Artists = Replace(library.Artists, item => item.Id == artistId,
                _ => new Artist { Id = artist.Id, Name = artist.Name, LastModifiedAt = now }),
            ArtistGenres = [.. library.ArtistGenres.Where(relation => relation.ArtistId != artistId)],
            ArtistImages = [.. library.ArtistImages.Where(image => image.ArtistId != artistId)],
            TrashedImages =
            [
                .. library.TrashedImages,
                .. library.ArtistImages.Where(image => image.ArtistId == artistId).Select(image => ToTrash(image, now)),
            ],
        }, artistId);
    });

    /// <param name="asMain">Ana fotoğraf yapar; önceki ana fotoğraf Çöp Kutusu'na gider.</param>
    public Task<LibraryResult> AddArtistImageAsync(Guid artistId, Guid artworkId, bool asMain) =>
        ChangeAsync(LibraryOperation.EditImages, (library, now) =>
        {
            if (FindEditable(library, artistId) is not { } artist)
            {
                return Failed(LibraryError.NotFound);
            }

            var image = new ArtistImage
            {
                Id = Guid.NewGuid(),
                ArtistId = artistId,
                ArtworkId = artworkId,
                Order = NextImageOrder(library, artistId),
                LastModifiedAt = now,
            };
            if (asMain && library.ArtistImages.FirstOrDefault(item => item.Id == artist.PhotoId) is { } old)
            {
                image = image with { Order = old.Order };
                library = library with
                {
                    ArtistImages = [.. library.ArtistImages.Where(item => item.Id != old.Id)],
                    TrashedImages = [.. library.TrashedImages, ToTrash(old, now)],
                };
            }

            library = library with { ArtistImages = [.. library.ArtistImages, image] };
            return Done(asMain || artist.PhotoId is null ? SetPhoto(library, artistId, image.Id, now) : library, image.Id);
        });

    /// <summary>Galerideki bir görseli ana fotoğraf yapar; hiçbir görsel silinmez.</summary>
    public Task<LibraryResult> SetArtistPhotoAsync(Guid artistId, Guid imageId) =>
        ChangeAsync(LibraryOperation.EditImages, (library, now) =>
            library.ArtistImages.Any(image => image.Id == imageId && image.ArtistId == artistId)
                ? Done(SetPhoto(library, artistId, imageId, now), imageId)
                : Failed(LibraryError.NotFound));

    /// <summary>Sanatçı görselini profilden kaldırır ve Çöp Kutusu'na gönderir.</summary>
    public Task<LibraryResult> RemoveArtistImageAsync(Guid imageId) => ChangeAsync(LibraryOperation.EditImages, (library, now) =>
    {
        if (library.ArtistImages.FirstOrDefault(image => image.Id == imageId) is not { } image)
        {
            return Failed(LibraryError.NotFound);
        }

        library = library with
        {
            ArtistImages = [.. library.ArtistImages.Where(item => item.Id != imageId)],
            TrashedImages = [.. library.TrashedImages, ToTrash(image, now)],
        };
        return Done(library.Artists.Any(artist => artist.PhotoId == imageId) ? SetPhoto(library, image.ArtistId, null, now) : library, imageId);
    });

    /// <summary>Sanatçı görsellerinin sırasını verilen kimlik sırasına göre kaydeder.</summary>
    public Task<LibraryResult> ArrangeArtistImagesAsync(Guid artistId, IReadOnlyList<Guid> imageIds) =>
        ChangeAsync(LibraryOperation.Reorder, (library, now) => Done(library with
        {
            ArtistImages = Reorder(library.ArtistImages, image => image.ArtistId == artistId, image => image.Id, image => image.Order,
                (image, order) => image with { Order = order, LastModifiedAt = now }, imageIds),
        }));

    /// <summary>Yeni albüm oluşturur; şarkı verilirse bunlar sırayla albüme eklenir.</summary>
    public Task<LibraryResult> AddAlbumAsync(CollectionDraft draft, IReadOnlyList<Guid>? songIds = null) =>
        ChangeAsync(LibraryOperation.AddAlbum, (library, now) =>
        {
            var album = new Album { Id = Guid.NewGuid(), Title = "", LastModifiedAt = now };
            var (data, result) = EditAlbum(library with { Albums = [.. library.Albums, album] }, album.Id, draft, now);
            return (data is null || songIds is null ? data : AlbumOrder.Add(data, album.Id, Existing(library, songIds), now), result);
        });

    /// <summary>Albümün adını ve diğer bilgilerini değiştirir.</summary>
    public Task<LibraryResult> UpdateAlbumAsync(Guid albumId, CollectionDraft draft) =>
        ChangeAsync(LibraryOperation.EditAlbum, (library, now) => EditAlbum(library, albumId, draft, now));

    /// <summary>Şarkıları albümün sonuna ekler. Şarkı başka albümdeyse oradan çıkar; bir şarkı tek albümde durur.</summary>
    public Task<LibraryResult> AddToAlbumAsync(Guid albumId, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.AlbumTracks, (library, now) => library.Albums.Any(album => album.Id == albumId)
            ? Done(AlbumOrder.Add(library, albumId, Existing(library, songIds), now), albumId, songIds.Count)
            : Failed(LibraryError.NotFound));

    /// <summary>Şarkılar bağımsız Single olur; kalan numaralar boşluksuz yeniden verilir.</summary>
    public Task<LibraryResult> RemoveFromAlbumAsync(IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.AlbumTracks, (library, now) =>
            Done(AlbumOrder.Remove(library, songIds.ToHashSet(), now), count: songIds.Count));

    /// <summary>Albümdeki şarkıların sırasını ve disk numaralarını kaydeder; parça numaraları buna göre yeniden verilir.</summary>
    public Task<LibraryResult> ArrangeAlbumAsync(Guid albumId, IReadOnlyList<(Guid SongId, int Disc)> order) =>
        ChangeAsync(LibraryOperation.Reorder, (library, now) => order.Any(item => item.Disc < 1)
            ? Failed(LibraryError.InvalidFields)
            : Done(AlbumOrder.Arrange(library, albumId, order, now), albumId));

    /// <summary>Yeni çalma listesi oluşturur; şarkı verilirse bunlar listeye eklenir.</summary>
    public Task<LibraryResult> AddPlaylistAsync(CollectionDraft draft, IReadOnlyList<Guid>? songIds = null) =>
        ChangeAsync(LibraryOperation.AddPlaylist, (library, now) =>
        {
            var playlist = new Playlist { Id = Guid.NewGuid(), Name = "", CreatedAt = now, LastModifiedAt = now };
            var (data, result) = EditPlaylist(library with { Playlists = [.. library.Playlists, playlist] }, playlist.Id, draft, now);
            return (data is null || songIds is null ? data : AddTracks(data, playlist.Id, Existing(library, songIds), now).Library, result);
        });

    /// <summary>Çalma listesinin adını ve açıklamasını değiştirir.</summary>
    public Task<LibraryResult> UpdatePlaylistAsync(Guid playlistId, CollectionDraft draft) =>
        ChangeAsync(LibraryOperation.EditPlaylist, (library, now) => EditPlaylist(library, playlistId, draft, now));

    /// <summary>Listenin sonuna ekler. Zaten listede olan şarkı yeniden eklenmez ve <see cref="LibraryResult.Skipped"/> ile bildirilir.</summary>
    public Task<LibraryResult> AddToPlaylistAsync(Guid playlistId, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.PlaylistTracks, (library, now) =>
        {
            if (library.Playlists.All(playlist => playlist.Id != playlistId))
            {
                return Failed(LibraryError.NotFound);
            }

            var existing = Existing(library, songIds);
            var (data, added) = AddTracks(library, playlistId, existing, now);
            return (data, LibraryResult.Success with { Id = playlistId, Count = added, Skipped = existing.Count - added });
        });

    /// <summary>Şarkıları listeden çıkarır; şarkıların kendisi silinmez.</summary>
    public Task<LibraryResult> RemoveFromPlaylistAsync(Guid playlistId, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.PlaylistTracks, (library, _) => Done(library with
        {
            PlaylistTracks = [.. library.PlaylistTracks.Where(track => track.PlaylistId != playlistId || !songIds.Contains(track.SongId))],
        }, playlistId, songIds.Count));

    /// <summary>Listedeki şarkıların sırasını verilen sıraya göre kaydeder (sürükle-bırak).</summary>
    public Task<LibraryResult> ArrangePlaylistAsync(Guid playlistId, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.Reorder, (library, now) => Done(library with
        {
            PlaylistTracks = Reorder(library.PlaylistTracks, track => track.PlaylistId == playlistId, track => track.SongId, track => track.Order,
                (track, order) => track with { Order = order, LastModifiedAt = now }, songIds),
        }, playlistId));

    /// <summary>Şarkı, albüm, sanatçı veya listeleri favorilere ekler ya da çıkarır.</summary>
    public Task<LibraryResult> SetFavoriteAsync(LibraryEntity target, IReadOnlyList<Guid> ids, bool isFavorite) =>
        ChangeAsync(LibraryOperation.Favorite, (library, now) =>
            Done(FavoriteMarks.Set(library, target, ids, isFavorite, now), count: ids.Count));

    /// <summary>Favoriler sayfasındaki özel sırayı kaydeder.</summary>
    public Task<LibraryResult> ArrangeFavoritesAsync(LibraryEntity target, IReadOnlyList<Guid> ids) =>
        ChangeAsync(LibraryOperation.Reorder, (library, now) => Done(library with
        {
            Favorites = Reorder(library.Favorites, favorite => favorite.Target == target, favorite => favorite.TargetId, favorite => favorite.Order,
                (favorite, order) => favorite with { Order = order, LastModifiedAt = now }, ids),
        }));

    /// <summary>Kütüphane veya sanatçılar sayfasının özel sırasını kaydeder. Boş liste varsayılan sıraya döner.</summary>
    public Task<LibraryResult> ArrangeAsync(LibraryEntity target, IReadOnlyList<Guid> ids) =>
        ChangeAsync(LibraryOperation.Reorder, (library, now) =>
        {
            var existing = library.Orders.Where(order => order.Target == target).ToDictionary(order => order.TargetId);
            return Done(library with
            {
                Orders =
                [
                    .. library.Orders.Where(order => order.Target != target),
                    .. ids.Distinct().Select((id, index) => existing.TryGetValue(id, out var order)
                        ? order.Order == index ? order : order with { Order = index, LastModifiedAt = now }
                        : new CustomOrder { Id = Guid.NewGuid(), Target = target, TargetId = id, Order = index, LastModifiedAt = now }),
                ],
            });
        });

    /// <param name="genreId">Boşsa yeni özel tür eklenir.</param>
    public Task<LibraryResult> SaveGenreAsync(Guid? genreId, string? name, string? englishName) =>
        ChangeAsync(LibraryOperation.EditGenres, (library, now) =>
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return Failed(LibraryError.NameRequired);
            }

            if (genreId is { } id && GenreCatalog.Contains(id))
            {
                return Failed(LibraryError.Protected);
            }

            // Aynı adlı tür zaten varsa ikincisi oluşturulmaz.
            if (LibraryQueries.FindGenre(library.Genres.Where(genre => genre.Id != genreId), name) is not null)
            {
                return Failed(LibraryError.GenreExists);
            }

            var saved = new Genre
            {
                Id = genreId ?? Guid.NewGuid(),
                Name = name.Trim(),
                EnglishName = string.IsNullOrWhiteSpace(englishName) ? null : englishName.Trim(),
                LastModifiedAt = now,
            };
            return Done(library with { Genres = [.. library.Genres.Where(genre => genre.Id != saved.Id), saved] }, saved.Id);
        });

    /// <summary>Özel türü ve bağlarını kaldırır; şarkılar ve sanatçılar kalır.</summary>
    public Task<LibraryResult> DeleteGenreAsync(Guid genreId) => ChangeAsync(LibraryOperation.EditGenres, (library, _) =>
        GenreCatalog.Contains(genreId)
            ? Failed(LibraryError.Protected)
            : Done(library with
            {
                Genres = [.. library.Genres.Where(genre => genre.Id != genreId)],
                SongGenres = [.. library.SongGenres.Where(relation => relation.GenreId != genreId)],
                ArtistGenres = [.. library.ArtistGenres.Where(relation => relation.GenreId != genreId)],
            }));

    private static (LibraryData?, LibraryResult) EditArtist(LibraryData library, Guid artistId, ArtistDraft draft, DateTimeOffset now)
    {
        if (FindEditable(library, artistId) is null)
        {
            return Failed(artistId == Artist.Unknown.Id ? LibraryError.Protected : LibraryError.NotFound);
        }

        if (string.IsNullOrWhiteSpace(draft.Name))
        {
            return Failed(LibraryError.NameRequired);
        }

        PartialDate? born = null;
        if (!string.IsNullOrWhiteSpace(draft.BornOrFormedOn))
        {
            if (!PartialDate.TryParse(draft.BornOrFormedOn, out var parsed))
            {
                return Failed(LibraryError.InvalidDate);
            }

            born = parsed;
        }

        (library, var genreIds) = SongEditor.GenresFor(library, draft.Genres, now);
        return Done(library with
        {
            Artists = Replace(library.Artists, artist => artist.Id == artistId, artist => artist with
            {
                Name = draft.Name.Trim(),
                Biography = draft.Biography,
                BornOrFormedOn = born,
                CountryCode = string.IsNullOrWhiteSpace(draft.CountryCode) ? null : draft.CountryCode,
                Notes = draft.Notes,
                LastModifiedAt = now,
            }),
            ArtistGenres = SongEditor.Relink(library.ArtistGenres, new HashSet<Guid> { artistId }, genreIds,
                relation => relation.ArtistId, relation => relation.GenreId,
                (artist, genre) => new ArtistGenre { Id = Guid.NewGuid(), ArtistId = artist, GenreId = genre, LastModifiedAt = now }),
        }, artistId);
    }

    private static (LibraryData?, LibraryResult) EditAlbum(LibraryData library, Guid albumId, CollectionDraft draft, DateTimeOffset now)
    {
        if (library.Albums.FirstOrDefault(album => album.Id == albumId) is not { } existing)
        {
            return Failed(LibraryError.NotFound);
        }

        return string.IsNullOrWhiteSpace(draft.Name)
            ? Failed(LibraryError.NameRequired)
            : Done(library with
            {
                Albums = Replace(library.Albums, album => album.Id == albumId, album => album with
                {
                    Title = draft.Name.Trim(),
                    Description = draft.Description,
                    ArtworkId = draft.Artwork is null ? album.ArtworkId : draft.Artwork.Value,
                    LastModifiedAt = now,
                }),
                TrashedImages = ReplaceCover(library, existing.ArtworkId, draft.Artwork, LibraryEntity.Album, albumId, now),
            }, albumId);
    }

    private static (LibraryData?, LibraryResult) EditPlaylist(
        LibraryData library, Guid playlistId, CollectionDraft draft, DateTimeOffset now)
    {
        if (library.Playlists.FirstOrDefault(playlist => playlist.Id == playlistId) is not { } existing)
        {
            return Failed(LibraryError.NotFound);
        }

        return string.IsNullOrWhiteSpace(draft.Name)
            ? Failed(LibraryError.NameRequired)
            : Done(library with
            {
                Playlists = Replace(library.Playlists, playlist => playlist.Id == playlistId, playlist => playlist with
                {
                    Name = draft.Name.Trim(),
                    Description = draft.Description,
                    ArtworkId = draft.Artwork is null ? playlist.ArtworkId : draft.Artwork.Value,
                    LastModifiedAt = now,
                }),
                TrashedImages = ReplaceCover(library, existing.ArtworkId, draft.Artwork, LibraryEntity.Playlist, playlistId, now),
            }, playlistId);
    }

    private static IReadOnlyList<TrashedImage> ReplaceCover(
        LibraryData library, Guid? old, NewValue<Guid?>? change, LibraryEntity owner, Guid ownerId, DateTimeOffset now) =>
        old is { } artworkId && change is not null && change.Value != artworkId
            ? [.. library.TrashedImages, ImageTrash.Create(artworkId, owner, ownerId, now)]
            : library.TrashedImages;

    private static (LibraryData Library, int Added) AddTracks(
        LibraryData library, Guid playlistId, IReadOnlyList<Guid> songIds, DateTimeOffset now)
    {
        var here = library.PlaylistTracks.Where(track => track.PlaylistId == playlistId).ToList();
        var added = songIds.Distinct().Except(here.Select(track => track.SongId)).ToList();
        var last = here.Select(track => track.Order).DefaultIfEmpty(0).Max();
        return added.Count == 0
            ? (library, 0)
            : (library with
            {
                PlaylistTracks =
                [
                    .. library.PlaylistTracks,
                    .. added.Select((songId, index) => new PlaylistTrack
                    {
                        Id = Guid.NewGuid(),
                        PlaylistId = playlistId,
                        SongId = songId,
                        Order = last + index + 1,
                        AddedAt = now,
                        LastModifiedAt = now,
                    }),
                ],
            }, added.Count);
    }

    private static LibraryData SetPhoto(LibraryData library, Guid artistId, Guid? imageId, DateTimeOffset now) => library with
    {
        Artists = Replace(library.Artists, artist => artist.Id == artistId, artist => artist with { PhotoId = imageId, LastModifiedAt = now }),
    };

    private static int NextImageOrder(LibraryData library, Guid artistId) =>
        library.ArtistImages.Where(image => image.ArtistId == artistId).Select(image => image.Order).DefaultIfEmpty(0).Max() + 1;

    /// <summary>Korumalı Unknown Artist düzenlenemez.</summary>
    private static Artist? FindEditable(LibraryData library, Guid artistId) => artistId == Artist.Unknown.Id
        ? null
        : library.Artists.FirstOrDefault(artist => artist.Id == artistId);

    private static TrashedImage ToTrash(ArtistImage image, DateTimeOffset now) =>
        ImageTrash.Create(image.ArtworkId, LibraryEntity.Artist, image.ArtistId, now) with { Id = image.Id };

    private static IReadOnlyList<Guid> Existing(LibraryData library, IReadOnlyList<Guid> songIds)
    {
        var known = library.Songs.Select(song => song.Id).ToHashSet();
        return [.. songIds.Where(known.Contains).Distinct()];
    }

    private static IReadOnlyList<T> Replace<T>(IReadOnlyList<T> items, Func<T, bool> matches, Func<T, T> change) =>
        [.. items.Select(item => matches(item) ? change(item) : item)];

    /// <summary>Verilen sırada olmayan öğeler (ör. bu arada eklenenler) sona, kendi sıralarıyla gelir.</summary>
    private static IReadOnlyList<T> Reorder<T>(
        IReadOnlyList<T> items, Func<T, bool> belongs, Func<T, Guid> key, Func<T, int> orderOf, Func<T, int, T> change,
        IReadOnlyList<Guid> order)
    {
        var wanted = order.Distinct().Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index);
        var places = items.Where(belongs)
            .OrderBy(item => wanted.GetValueOrDefault(key(item), int.MaxValue))
            .ThenBy(orderOf)
            .Select((item, index) => (Key: key(item), Order: index + 1))
            .ToDictionary(pair => pair.Key, pair => pair.Order);
        return [.. items.Select(item => belongs(item) && places[key(item)] is var place && place != orderOf(item) ? change(item, place) : item)];
    }
}
