using Mulip.Application.Import;
using Mulip.Core.Library;

namespace Mulip.Application.Library;

public enum LibraryState
{
    NotLoaded,
    Ready,
    Corrupt,
    NewerVersion,
    Unavailable,
}

public enum LibraryError
{
    None,
    InvalidFields,
    NotFound,
    NotReady,
    SaveFailed,
    ChangedOutside,
}

public sealed record LibraryResult(LibraryError Error)
{
    public static LibraryResult Success { get; } = new(LibraryError.None);

    public bool Succeeded => Error == LibraryError.None;

    public IReadOnlyList<SongFieldError> FieldErrors { get; init; } = [];

    /// <summary>Eklenen, güncellenen veya geri yüklenen şarkının kimliği.</summary>
    public Guid? SongId { get; init; }

    /// <summary>Geri yüklenen şarkının sanatçısı artık yoktu; Unknown Artist'e bağlandı.</summary>
    public bool ArtistWasMissing { get; init; }

    /// <summary>İşlemin oluşturduğu sanatçı, albüm ve tür profilleri.</summary>
    public IReadOnlyList<Guid> CreatedProfiles { get; init; } = [];
}

public sealed record LibraryOpenReport(LibraryState State)
{
    public bool FileFound { get; init; }

    /// <summary>30 günü dolduğu için bu açılışta kalıcı silinen şarkı sayısı.</summary>
    public int ExpiredSongs { get; init; }

    /// <summary>Sanatçısı bulunamadığı için Unknown Artist'e bağlanan şarkı sayısı.</summary>
    public int ReassignedSongs { get; init; }
}

/// <summary>
/// Şarkı işlemlerinin tek giriş noktası. Her işlem önce diske kaydedilir; kayıt başarısızsa
/// ekrandaki kütüphane de değişmez, böylece ekran ile dosya birbirinden ayrılmaz.
/// </summary>
public sealed partial class LibraryService(ILibraryRepository repository, TimeProvider clock, IMediaStore? media = null) : IDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    public LibraryData Current { get; private set; } = LibraryData.Empty;

    public LibraryState State { get; private set; }

    /// <summary>Dosya bozuksa geri dönülebilecek önceki sağlam sürüm.</summary>
    public LibraryData? PreviousVersion { get; private set; }

    public event EventHandler? Changed;

    /// <summary>Hesap kapanınca çözülmüş kayıtlar bellekte tutulmaz.</summary>
    public void Dispose()
    {
        Current = LibraryData.Empty;
        PreviousVersion = null;
        State = LibraryState.NotLoaded;
    }

    public async Task<LibraryOpenReport> LoadAsync(CancellationToken cancellationToken = default)
    {
        LibraryOpenReport report;
        await _lock.WaitAsync(cancellationToken);
        try
        {
            var result = await repository.LoadAsync(cancellationToken);
            State = result.Status switch
            {
                LibraryLoadStatus.Loaded or LibraryLoadStatus.NotFound => LibraryState.Ready,
                LibraryLoadStatus.Corrupt => LibraryState.Corrupt,
                LibraryLoadStatus.NewerVersion => LibraryState.NewerVersion,
                _ => LibraryState.Unavailable,
            };
            PreviousVersion = State == LibraryState.Corrupt
                ? await repository.LoadPreviousAsync(cancellationToken)
                : null;

            var (data, reassigned) = LibraryRepair.Apply(result.Data, clock.GetUtcNow());
            Current = data;
            report = new LibraryOpenReport(State)
            {
                FileFound = result.Status != LibraryLoadStatus.NotFound,
                ReassignedSongs = reassigned,
                ExpiredSongs = State == LibraryState.Ready ? await RemoveExpiredAsync(cancellationToken) : 0,
            };
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return report;
    }

    public Task<LibraryResult> AddSongAsync(SongDraft draft) => ChangeAsync((library, now) =>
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
        var relation = SongArtistRelation.CreatePrimary(song.Id, artistId, now);

        return (library with
        {
            Songs = [.. library.Songs, song],
            Artists = artists,
            SongArtists = [.. library.SongArtists, relation],
        }, LibraryResult.Success with { SongId = song.Id });
    });

    public Task<LibraryResult> UpdateSongAsync(Guid songId, SongDraft draft) => ChangeAsync((library, now) =>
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

        return (library with
        {
            Songs = [.. library.Songs.Select(song => song.Id == songId
                ? song with { Title = draft.Title!.Trim(), Duration = duration, LastModifiedAt = now }
                : song)],
            Artists = artists,
            SongArtists = [.. library.SongArtists.Select(relation =>
                relation.SongId == songId && relation.Role == ArtistRole.Primary && relation.ArtistId != artistId
                    ? relation with { ArtistId = artistId, LastModifiedAt = now }
                    : relation)],
        }, LibraryResult.Success with { SongId = songId });
    });

    public Task<LibraryResult> MoveToTrashAsync(Guid songId) => ChangeAsync((library, now) =>
    {
        if (library.Songs.FirstOrDefault(song => song.Id == songId) is not { } song)
        {
            return Failed(LibraryError.NotFound);
        }

        var trashed = new TrashedSong
        {
            Song = song,
            Artists = [.. library.SongArtists.Where(relation => relation.SongId == songId)],
            Media = library.Media.FirstOrDefault(asset => asset.SongId == songId),
            Genres = [.. library.SongGenres.Where(relation => relation.SongId == songId)],
            Album = library.AlbumTracks.FirstOrDefault(track => track.SongId == songId),
            DeletedAt = now,
        };

        return (WithoutSongs(library, [songId]) with
        {
            Trash = [.. library.Trash, trashed],
        }, LibraryResult.Success with { SongId = songId });
    });

    public Task<LibraryResult> RestoreAsync(Guid songId) => ChangeAsync((library, now) =>
    {
        if (library.Trash.FirstOrDefault(item => item.Song.Id == songId) is not { } trashed)
        {
            return Failed(LibraryError.NotFound);
        }

        var restored = library with
        {
            Songs = [.. library.Songs, trashed.Song with { LastModifiedAt = now }],
            SongArtists = [.. library.SongArtists, .. trashed.Artists],
            Media = trashed.Media is null ? library.Media : [.. library.Media, trashed.Media],
            SongGenres = [.. library.SongGenres, .. trashed.Genres],

            // Albümü bu arada silindiyse onarım bağı kaldırır ve şarkı bağımsız Single olur.
            AlbumTracks = trashed.Album is null ? library.AlbumTracks : [.. library.AlbumTracks, trashed.Album],
            Trash = [.. library.Trash.Where(item => item.Song.Id != songId)],
        };
        var (data, reassigned) = LibraryRepair.Apply(restored, now);

        return (data, LibraryResult.Success with { SongId = songId, ArtistWasMissing = reassigned > 0 });
    });

    public Task<LibraryResult> DeletePermanentlyAsync(Guid songId) => ChangeAsync((library, now) =>
        library.Trash.Any(item => item.Song.Id == songId)
            ? (RemoveFromTrash(library, item => item.Song.Id == songId, now), LibraryResult.Success)
            : Failed(LibraryError.NotFound));

    public Task<LibraryResult> EmptyTrashAsync() => ChangeAsync((library, now) =>
        (RemoveFromTrash(library, _ => true, now), LibraryResult.Success));

    /// <summary>Bütün kütüphaneyi değiştirir. Dosya bozuksa önce onun kopyası saklanır.</summary>
    public async Task<LibraryResult> ReplaceAllAsync(LibraryData data)
    {
        await _lock.WaitAsync();
        try
        {
            if (State is not (LibraryState.Ready or LibraryState.Corrupt))
            {
                return new LibraryResult(LibraryError.NotReady);
            }

            var error = await TrySaveAsync(() => State == LibraryState.Corrupt
                ? repository.ReplaceCorruptAsync(data)
                : repository.SaveAsync(data));
            if (error != LibraryError.None)
            {
                return new LibraryResult(error);
            }

            DeleteUnusedFiles(Current, data);
            Current = data;
            State = LibraryState.Ready;
            PreviousVersion = null;
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return LibraryResult.Success;
    }

    public Task<LibraryResult> RestorePreviousVersionAsync() => PreviousVersion is { } previous
        ? ReplaceAllAsync(LibraryRepair.Apply(previous, clock.GetUtcNow()).Data)
        : Task.FromResult(new LibraryResult(LibraryError.NotFound));

    private async Task<LibraryResult> ChangeAsync(
        Func<LibraryData, DateTimeOffset, (LibraryData? Data, LibraryResult Result)> change)
    {
        LibraryResult result;
        await _lock.WaitAsync();
        try
        {
            if (State != LibraryState.Ready)
            {
                return new LibraryResult(LibraryError.NotReady);
            }

            (var data, result) = change(Current, clock.GetUtcNow());
            if (data is null)
            {
                return result;
            }

            var error = await TrySaveAsync(() => repository.SaveAsync(data));
            if (error != LibraryError.None)
            {
                return new LibraryResult(error);
            }

            DeleteUnusedFiles(Current, data);
            Current = data;
        }
        finally
        {
            _lock.Release();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return result;
    }

    private async Task<int> RemoveExpiredAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var count = Current.Trash.Count(item => item.IsExpired(now));
        if (count == 0)
        {
            return 0;
        }

        var cleaned = RemoveFromTrash(Current, item => item.IsExpired(now), now);
        if (await TrySaveAsync(() => repository.SaveAsync(cleaned, cancellationToken)) != LibraryError.None)
        {
            // Kaydedilemeyen temizlik yapılmamış sayılır; sonraki açılışta yeniden denenir.
            return 0;
        }

        DeleteUnusedFiles(Current, cleaned);
        Current = cleaned;
        return count;
    }

    private static async Task<LibraryError> TrySaveAsync(Func<Task> save)
    {
        try
        {
            await save();
            return LibraryError.None;
        }
        catch (LibraryChangedOutsideException)
        {
            return LibraryError.ChangedOutside;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return LibraryError.SaveFailed;
        }
    }

    /// <summary>
    /// Kayıttan çıkan şarkıların Mulip'teki müzik ve kapak kopyalarını siler. Yalnız kayıt diske yazıldıktan sonra
    /// çağrılır. Silinemeyen dosya bütünlük kontrolünde "sahipsiz" olarak bildirilir.
    /// </summary>
    private void DeleteUnusedFiles(LibraryData before, LibraryData after)
    {
        if (media is null)
        {
            return;
        }

        foreach (var id in before.AllMedia().Select(asset => asset.Id).Except(after.AllMedia().Select(asset => asset.Id)))
        {
            media.Delete(MediaKind.Audio, id);
        }

        foreach (var id in before.AllArtworkIds().Except(after.AllArtworkIds()))
        {
            media.Delete(MediaKind.Artwork, id);
        }
    }

    private static LibraryData WithoutSongs(LibraryData library, HashSet<Guid> songIds) => library with
    {
        Songs = [.. library.Songs.Where(song => !songIds.Contains(song.Id))],
        SongArtists = [.. library.SongArtists.Where(relation => !songIds.Contains(relation.SongId))],
        Media = [.. library.Media.Where(asset => !songIds.Contains(asset.SongId))],
        SongGenres = [.. library.SongGenres.Where(relation => !songIds.Contains(relation.SongId))],
        AlbumTracks = [.. library.AlbumTracks.Where(track => !songIds.Contains(track.SongId))],
    };

    private static LibraryData RemoveFromTrash(LibraryData library, Func<TrashedSong, bool> shouldRemove, DateTimeOffset now) =>
        library with
        {
            Trash = [.. library.Trash.Where(item => !shouldRemove(item))],
            Tombstones = [.. library.Tombstones, .. library.Trash.Where(shouldRemove).Select(item => new Tombstone
            {
                Id = Guid.NewGuid(),
                EntityId = item.Song.Id,
                EntityType = TombstoneEntity.Song,
                DeletedAt = now,
            })],
        };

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

    private static (LibraryData?, LibraryResult) Failed(LibraryError error) => (null, new LibraryResult(error));

    private static (LibraryData?, LibraryResult) Invalid(IReadOnlyList<SongFieldError> errors) =>
        (null, new LibraryResult(LibraryError.InvalidFields) { FieldErrors = errors });
}
