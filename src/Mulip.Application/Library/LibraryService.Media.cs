using Mulip.Application.Lyrics;
using Mulip.Core.Library;

namespace Mulip.Application.Library;

/// <content>Söz sürümleri, videolar ve Canvas. Dosyaları hazırlamak çağıranın işidir; burada yalnız kayıtlar değişir.</content>
public sealed partial class LibraryService
{
    /// <param name="textId">Metni önceden yazılmış dosya; kullanıcı işlemleri için <see cref="LyricsService.SaveAsync"/>.</param>
    public Task<LibraryResult> SaveLyricsAsync(Guid songId, Guid? versionId, LyricsDraft draft, Guid textId) =>
        ChangeAsync(LibraryOperation.EditLyrics, (library, now) =>
        {
            var old = library.Lyrics.FirstOrDefault(lyrics => lyrics.Id == versionId);
            if (library.Songs.All(song => song.Id != songId) || (versionId is not null && old is null))
            {
                return Failed(LibraryError.NotFound);
            }

            var updated = CreateLyrics(library, songId, draft, textId, now, old);
            return Done(library with
            {
                Lyrics = old is null
                    ? [.. library.Lyrics, updated]
                    : Replace(library.Lyrics, lyrics => lyrics.Id == old.Id, _ => updated),
            }, updated.Id);
        });

    /// <summary>Şarkının söz sürümlerinden birini etkin yapar; oynatıcı ve söz görünümü bu sürümü gösterir.</summary>
    public Task<LibraryResult> SetActiveLyricsAsync(Guid id) => ChangeAsync(LibraryOperation.EditLyrics, (library, now) =>
        library.Lyrics.FirstOrDefault(lyrics => lyrics.Id == id) is { } chosen
            ? Done(library with { Lyrics = Activate(library.Lyrics, chosen, now) }, id)
            : Failed(LibraryError.NotFound));

    /// <summary>Söz sürümünü Çöp Kutusu'na taşır. Silinen etkin sürümse, şarkının sıradaki sürümü etkin olur.</summary>
    public Task<LibraryResult> TrashLyricsAsync(Guid id) => ChangeAsync(LibraryOperation.MoveToTrash, (library, now) =>
    {
        if (library.Lyrics.FirstOrDefault(lyrics => lyrics.Id == id) is not { } removed)
        {
            return Failed(LibraryError.NotFound);
        }

        IReadOnlyList<LyricsVersion> remaining = [.. library.Lyrics.Where(lyrics => lyrics.Id != id)];
        var next = remaining.Where(lyrics => lyrics.SongId == removed.SongId).MinBy(lyrics => lyrics.Order);
        return Done(library with
        {
            Lyrics = removed.IsActive && next is not null ? Activate(remaining, next, now) : remaining,
            TrashedLyrics = [.. library.TrashedLyrics, new TrashedLyrics { Lyrics = removed, DeletedAt = now }],
        }, id);
    });

    /// <summary>
    /// İçe aktarılmış video dosyasını kütüphaneye ekler ve verilen şarkılara bağlar. Başlık boşsa eklenmez.
    /// Video dosyası bu çağrıdan önce yönetilen klasöre kopyalanmış olmalıdır; burada yalnız kayıt oluşur.
    /// </summary>
    public Task<LibraryResult> AddVideoAsync(
        Guid id, string title, VideoInfo info, IReadOnlyList<Guid> songIds, Guid? posterId = null) =>
        ChangeAsync(LibraryOperation.AddVideo, (library, now) =>
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return Failed(LibraryError.NameRequired);
            }

            var video = new Video
            {
                Id = id,
                Title = title.Trim(),
                Info = info,
                PosterId = posterId,
                AddedAt = now,
                LastModifiedAt = now,
            };
            return Done(WithVideo(library with { Videos = [.. library.Videos, video] }, id, songIds, now).Data, id);
        });

    /// <param name="songIds">Videonun bağlı olacağı bütün şarkılar. Kalan bağların notu korunur.</param>
    public Task<LibraryResult> UpdateVideoAsync(Guid id, string title, string description, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.EditVideo, (library, now) =>
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return Failed(LibraryError.NameRequired);
            }

            if (library.Videos.All(video => video.Id != id))
            {
                return Failed(LibraryError.NotFound);
            }

            var changed = library with
            {
                Videos = Replace(library.Videos, video => video.Id == id,
                    video => video with { Title = title.Trim(), Description = description.Trim(), LastModifiedAt = now }),
                SongVideos = [.. library.SongVideos.Where(relation => relation.VideoId != id || songIds.Contains(relation.SongId))],
            };
            return Done(WithVideo(changed, id, songIds, now).Data, id);
        });

    /// <returns>Zaten bağlı şarkılar sayılmaz; hiç yeni bağ yoksa sayı 0'dır.</returns>
    public Task<LibraryResult> LinkVideoAsync(Guid videoId, IReadOnlyList<Guid> songIds) =>
        ChangeAsync(LibraryOperation.VideoLinks, (library, now) =>
        {
            if (library.Videos.All(video => video.Id != videoId))
            {
                return Failed(LibraryError.NotFound);
            }

            var (data, count) = WithVideo(library, videoId, songIds, now);
            return count == 0 ? (null, LibraryResult.Success with { Count = 0 }) : Done(data, videoId, count);
        });

    /// <summary>Yalnız bağı kaldırır; video ve diğer şarkılardaki notları kalır.</summary>
    public Task<LibraryResult> UnlinkVideoAsync(Guid relationId) => ChangeAsync(LibraryOperation.VideoLinks, (library, _) =>
        library.SongVideos.Any(relation => relation.Id == relationId)
            ? Done(library with { SongVideos = [.. library.SongVideos.Where(relation => relation.Id != relationId)] }, relationId)
            : Failed(LibraryError.NotFound));

    /// <summary>Video ile şarkı arasındaki bağın notunu değiştirir (ör. "canlı performans").</summary>
    public Task<LibraryResult> SetVideoNoteAsync(Guid relationId, string note) =>
        ChangeAsync(LibraryOperation.EditVideo, (library, now) => library.SongVideos.Any(relation => relation.Id == relationId)
            ? Done(library with
            {
                SongVideos = Replace(library.SongVideos, relation => relation.Id == relationId,
                    relation => relation with { Note = note.Trim(), LastModifiedAt = now }),
            }, relationId)
            : Failed(LibraryError.NotFound));

    /// <summary>Videoları şarkı bağlarıyla birlikte Çöp Kutusu'na taşır; geri yüklenince bağlar da geri gelir.</summary>
    public Task<LibraryResult> TrashVideosAsync(IReadOnlyList<Guid> ids) => ChangeAsync(LibraryOperation.MoveToTrash, (library, now) =>
    {
        var selected = ids.ToHashSet();
        var trashed = library.Videos.Where(video => selected.Contains(video.Id)).Select(video => new TrashedVideo
        {
            Video = video,
            Songs = [.. library.SongVideos.Where(relation => relation.VideoId == video.Id)],
            DeletedAt = now,
        }).ToList();
        return trashed.Count == 0
            ? Failed(LibraryError.NotFound)
            : Done(library with
            {
                Videos = [.. library.Videos.Where(video => !selected.Contains(video.Id))],
                SongVideos = [.. library.SongVideos.Where(relation => !selected.Contains(relation.VideoId))],
                TrashedVideos = [.. library.TrashedVideos, .. trashed],
            }, ids[0], trashed.Count);
    });

    /// <summary>Şarkıya Canvas (sessiz kısa video) ekler. Bir şarkının en çok <see cref="SongCanvas.MaxPerSong"/> Canvas'ı olabilir.</summary>
    public Task<LibraryResult> AddCanvasAsync(Guid id, Guid songId, VideoInfo info) =>
        ChangeAsync(LibraryOperation.EditCanvas, (library, now) =>
        {
            var existing = library.Canvases.Where(canvas => canvas.SongId == songId).ToList();
            if (library.Songs.All(song => song.Id != songId))
            {
                return Failed(LibraryError.NotFound);
            }

            if (existing.Count >= SongCanvas.MaxPerSong)
            {
                return Failed(LibraryError.TooManyCanvases);
            }

            var canvas = new SongCanvas
            {
                Id = id,
                SongId = songId,
                Info = info,
                Order = existing.Select(other => other.Order + 1).DefaultIfEmpty(0).Max(),
                LastModifiedAt = now,
            };

            // Yeni yüklenen Canvas hemen görünür; diğerleri seçilebilir kalır.
            return Done(library with { Canvases = Activate([.. library.Canvases, canvas], canvas, now) }, id);
        });

    /// <summary>Şarkının Canvas'larından birini tam ekranda gösterilecek olarak seçer.</summary>
    public Task<LibraryResult> SetActiveCanvasAsync(Guid id) => ChangeAsync(LibraryOperation.EditCanvas, (library, now) =>
        library.Canvases.FirstOrDefault(canvas => canvas.Id == id) is { } chosen
            ? Done(library with { Canvases = Activate(library.Canvases, chosen, now) }, id)
            : Failed(LibraryError.NotFound));

    /// <summary>Canvas'ı Çöp Kutusu'na taşır. Silinen etkin Canvas'sa sıradaki etkin olur.</summary>
    public Task<LibraryResult> TrashCanvasAsync(Guid id) => ChangeAsync(LibraryOperation.MoveToTrash, (library, now) =>
    {
        if (library.Canvases.FirstOrDefault(canvas => canvas.Id == id) is not { } removed)
        {
            return Failed(LibraryError.NotFound);
        }

        IReadOnlyList<SongCanvas> remaining = [.. library.Canvases.Where(canvas => canvas.Id != id)];
        var next = remaining.Where(canvas => canvas.SongId == removed.SongId).MinBy(canvas => canvas.Order);
        return Done(library with
        {
            Canvases = removed.IsActive && next is not null ? Activate(remaining, next, now) : remaining,
            TrashedCanvases = [.. library.TrashedCanvases, new TrashedCanvas { Canvas = removed, DeletedAt = now }],
        }, id);
    });

    private static LyricsVersion CreateLyrics(
        LibraryData library, Guid songId, LyricsDraft draft, Guid textId, DateTimeOffset now, LyricsVersion? old = null)
    {
        var others = library.Lyrics.Where(lyrics => lyrics.SongId == songId).ToList();
        return new LyricsVersion
        {
            Id = old?.Id ?? Guid.NewGuid(),
            SongId = songId,
            Name = draft.Name.Trim(),
            Language = draft.Language.Trim(),
            Description = draft.Description.Trim(),
            TextId = textId,
            IsSynced = draft.Text.IsSynced,
            IsActive = old?.IsActive ?? others.Count == 0,
            Order = old?.Order ?? others.Select(lyrics => lyrics.Order + 1).DefaultIfEmpty(0).Max(),
            LastModifiedAt = now,
        };
    }

    private static (LibraryData Data, int Count) WithVideo(
        LibraryData library, Guid videoId, IReadOnlyList<Guid> songIds, DateTimeOffset now)
    {
        var index = LibraryIndex.Of(library);
        var linked = index.SongsOfVideo(videoId).Select(relation => relation.SongId).ToHashSet();
        var added = songIds.Distinct().Where(id => index.Songs.ContainsKey(id) && !linked.Contains(id)).Select(songId => new SongVideo
        {
            Id = Guid.NewGuid(),
            SongId = songId,
            VideoId = videoId,
            Order = index.VideosOfSong(songId).Select(relation => relation.Order + 1).DefaultIfEmpty(0).Max(),
            LastModifiedAt = now,
        }).ToList();
        return (library with { SongVideos = [.. library.SongVideos, .. added] }, added.Count);
    }

    private static (LibraryData, int Skipped) RestoreVideo(LibraryData library, TrashedVideo item, DateTimeOffset now)
    {
        var songs = library.Songs.Select(song => song.Id).ToHashSet();
        var relations = item.Songs.Where(relation => songs.Contains(relation.SongId)).ToList();
        return (library with
        {
            Videos = [.. library.Videos, item.Video with { LastModifiedAt = now }],
            SongVideos = [.. library.SongVideos, .. relations],
            TrashedVideos = [.. library.TrashedVideos.Where(other => other.Video.Id != item.Video.Id)],
        }, item.Songs.Count - relations.Count);
    }

    /// <summary>Geri gelen sürüm, o sırada seçili olanın yerine geçmez.</summary>
    private static (LibraryData, bool IsRestored) RestoreLyrics(LibraryData library, TrashedLyrics item, DateTimeOffset now) =>
        library.Songs.All(song => song.Id != item.Lyrics.SongId)
            ? (library, false)
            : (library with
            {
                Lyrics =
                [
                    .. library.Lyrics,
                    item.Lyrics with { IsActive = library.Lyrics.All(lyrics => lyrics.SongId != item.Lyrics.SongId), LastModifiedAt = now },
                ],
                TrashedLyrics = [.. library.TrashedLyrics.Where(other => other.Lyrics.Id != item.Lyrics.Id)],
            }, true);

    private static (LibraryData, bool IsRestored) RestoreCanvas(LibraryData library, TrashedCanvas item, DateTimeOffset now)
    {
        var count = library.Canvases.Count(canvas => canvas.SongId == item.Canvas.SongId);
        return library.Songs.All(song => song.Id != item.Canvas.SongId) || count >= SongCanvas.MaxPerSong
            ? (library, false)
            : (library with
            {
                Canvases = [.. library.Canvases, item.Canvas with { IsActive = count == 0, LastModifiedAt = now }],
                TrashedCanvases = [.. library.TrashedCanvases.Where(other => other.Canvas.Id != item.Canvas.Id)],
            }, true);
    }

    private static IReadOnlyList<LyricsVersion> Activate(IReadOnlyList<LyricsVersion> all, LyricsVersion chosen, DateTimeOffset now) =>
        [.. all.Select(lyrics => lyrics.SongId != chosen.SongId || lyrics.IsActive == (lyrics.Id == chosen.Id)
            ? lyrics
            : lyrics with { IsActive = lyrics.Id == chosen.Id, LastModifiedAt = now })];

    private static IReadOnlyList<SongCanvas> Activate(IReadOnlyList<SongCanvas> all, SongCanvas chosen, DateTimeOffset now) =>
        [.. all.Select(canvas => canvas.SongId != chosen.SongId || canvas.IsActive == (canvas.Id == chosen.Id)
            ? canvas
            : canvas with { IsActive = canvas.Id == chosen.Id, LastModifiedAt = now })];
}
