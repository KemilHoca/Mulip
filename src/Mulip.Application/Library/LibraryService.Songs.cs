using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <content>Şarkı ekleme, güncelleme ve toplu düzenleme.</content>
public sealed partial class LibraryService
{
    public Task<LibraryResult> AddSongAsync(SongDraft draft) => ChangeAsync(LibraryOperation.AddSong, (library, now) =>
    {
        if (SongValidator.Validate(draft, library) is { Count: > 0 } errors)
        {
            return Invalid(errors);
        }

        var (artists, artistId) = ResolveArtist(library, draft, now);
        SongDuration.TryParse(draft.Duration, out var duration);
        var song = new Song
        {
            Id = Guid.NewGuid(),
            Title = draft.Title!.Trim(),
            Duration = duration,
            AddedAt = now,
            LastModifiedAt = now,
        };

        return Done(SongEditor.Apply(library with
        {
            Songs = [.. library.Songs, song],
            Artists = artists,
            SongArtists = [.. library.SongArtists, SongArtistRelation.CreatePrimary(song.Id, artistId, now)],
        }, [song.Id], draft.Details, now), song.Id);
    });

    public Task<LibraryResult> UpdateSongAsync(Guid songId, SongDraft draft) => ChangeAsync(LibraryOperation.EditSongs, (library, now) =>
    {
        if (library.Songs.FirstOrDefault(song => song.Id == songId) is not { } existing)
        {
            return Failed(LibraryError.NotFound);
        }

        // Müzik dosyası olan şarkının süresi dosyadan gelir, elle değiştirilemez.
        if (library.Media.Any(asset => asset.SongId == songId))
        {
            draft = draft with { Duration = existing.Duration.ToString() };
        }

        if (SongValidator.Validate(draft, library) is { Count: > 0 } errors)
        {
            return Invalid(errors);
        }

        var (artists, artistId) = ResolveArtist(library, draft, now);
        SongDuration.TryParse(draft.Duration, out var duration);

        return Done(SongEditor.Apply(library with
        {
            Songs = [.. library.Songs.Select(song => song.Id == songId
                ? song with { Title = draft.Title!.Trim(), Duration = duration, LastModifiedAt = now }
                : song)],
            Artists = artists,
        }, [songId], draft.Details with { PrimaryArtist = new(artistId, "") }, now), songId);
    });

    /// <summary>Yalnız verilen alanları, seçili bütün şarkılarda tek kayıtla değiştirir.</summary>
    /// <param name="songIds">Sıra önemlidir: albüme eklenirken parça sırasını belirler.</param>
    public Task<LibraryResult> EditSongsAsync(IReadOnlyList<Guid> songIds, SongChanges changes) =>
        ChangeAsync(LibraryOperation.EditSongs, (library, now) =>
        {
            var ids = Existing(library, songIds);
            return ids.Count == 0 || changes.IsEmpty
                ? Failed(LibraryError.NotFound)
                : Done(SongEditor.Apply(library, ids, changes, now), count: ids.Count);
        });

    /// <summary>Doğrulanmış taslağın sanatçısını bulur; yoksa yeni profil ekler.</summary>
    private static (IReadOnlyList<Artist> Artists, Guid ArtistId) ResolveArtist(
        LibraryData library, SongDraft draft, DateTimeOffset now)
    {
        var existing = LibraryQueries.FindArtistsByName(library, draft.ArtistName);
        var isUnknown = existing.Any(artist => artist.Id == Artist.Unknown.Id);
        if (isUnknown || (existing.Count > 0 && !draft.CreateNewArtist))
        {
            return (library.Artists, draft.ArtistId ?? existing[0].Id);
        }

        var artist = new Artist { Id = Guid.NewGuid(), Name = draft.ArtistName!.Trim(), LastModifiedAt = now };
        return ([.. library.Artists, artist], artist.Id);
    }
}
