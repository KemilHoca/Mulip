using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Lyrics;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;
using Mulip.Tests.Shared;

namespace Mulip.UnitTests;

/// <summary>Söz sürümleri, paylaşılan video ve Canvas kuralları; dosyaların geri alma boyunca durması.</summary>
public sealed class SongMediaTests
{
    private static readonly VideoInfo Info = new(1280, 720, 30, true, TimeSpan.FromSeconds(8), 100);

    private readonly MemoryLibraryRepository _repository = new();
    private readonly MemoryFiles _files = new();
    private readonly LibraryService _library;

    public SongMediaTests() =>
        _library = new LibraryService(_repository, new ManualClock(), media: null, artwork: null, retentionDays: null, _files, _files);

    private LibraryIndex Index => LibraryIndex.Of(_library.Current);

    [Fact]
    public async Task Lyrics_versions_are_independent_and_old_text_waits_for_undo()
    {
        var song = await SongAsync("A");
        var original = await LyricsAsync(song, null, "Orijinal", "[00:01.00]bir");
        var translation = await LyricsAsync(song, null, "Çeviri", "one");
        Assert.Equal((original, true), (Index.ActiveLyricsOf(song)!.Id, Index.ActiveLyricsOf(song)!.IsSynced));
        var firstText = Index.ActiveLyricsOf(song)!.TextId;

        await LyricsAsync(song, original, "Orijinal", "[00:02.00]bir");
        Assert.Contains((ManagedFileKind.Lyrics, firstText), _files.All);
        await _library.UndoAsync();
        Assert.Equal(firstText, Index.ActiveLyricsOf(song)!.TextId);

        Assert.True((await _library.SetActiveLyricsAsync(translation)).Succeeded);
        Assert.Equal("Çeviri", Index.ActiveLyricsOf(song)!.Name);

        // Seçili sürüm silinince kalan gösterilir; geri gelen onun yerine geçmez.
        await _library.TrashLyricsAsync(translation);
        Assert.Equal(original, Index.ActiveLyricsOf(song)!.Id);
        await _library.RestoreAsync(translation);
        Assert.Equal(original, Index.ActiveLyricsOf(song)!.Id);
        Assert.Equal(2, Index.LyricsOf(song).Count());

        // Şarkısı olmayan söz geri yüklenmez, ama kaybolmaz.
        await _library.TrashLyricsAsync(translation);
        await _library.MoveToTrashAsync(song);
        Assert.Equal((LibraryError.NotFound, 2), ((await _library.RestoreAsync(translation)).Error, _library.Current.AllTrash().Count()));
        await _library.EmptyTrashAsync();
        Assert.Empty(_files.All);
        Assert.True(_library.Current.IsConsistent());
    }

    [Fact]
    public async Task Shared_video_is_one_file_with_a_note_for_each_song()
    {
        var (first, second) = (await SongAsync("A"), await SongAsync("B"));
        var video = await VideoAsync("Konser", first);
        Assert.Equal((1, 0), ((await _library.LinkVideoAsync(video, [first, second])).Count, (await _library.LinkVideoAsync(video, [second])).Count));
        await _library.SetVideoNoteAsync(Index.VideosOfSong(first).Single().Id, "1:23 solo");
        Assert.Equal("", Index.VideosOfSong(second).Single().Note);

        await _library.UnlinkVideoAsync(Index.VideosOfSong(second).Single().Id);
        Assert.Contains((ManagedFileKind.Video, video), _files.All);
        await _library.UndoAsync();

        // Şarkı silinince yalnız bağı gider ve notuyla geri gelir.
        await _library.MoveToTrashAsync(first);
        Assert.Single(Index.SongsOfVideo(video));
        await _library.RestoreAsync(first);
        Assert.Equal("1:23 solo", Index.VideosOfSong(first).Single().Note);

        // Video çöpteyken silinen şarkının bağı atlanır.
        await _library.TrashVideosAsync([video]);
        Assert.Empty(_library.Current.SongVideos);
        await _library.MoveToTrashAsync(second);
        var restored = await _library.RestoreAsync(video);
        Assert.Equal((1, 1, "1:23 solo"), (restored.Count, restored.Skipped, Index.VideosOfSong(first).Single().Note));

        await _library.TrashVideosAsync([video]);
        await _library.DeletePermanentlyAsync(video);
        Assert.DoesNotContain((ManagedFileKind.Video, video), _files.All);
        Assert.Contains(_library.Current.Tombstones, item => (item.EntityType, item.EntityId) == (TombstoneEntity.Video, video));
    }

    [Fact]
    public async Task Song_has_at_most_three_canvases_and_one_active()
    {
        var song = await SongAsync("A");
        var ids = new List<Guid>();
        for (var i = 0; i < 3; i++)
        {
            ids.Add(await CanvasAsync(song));
        }

        Assert.Equal(LibraryError.TooManyCanvases, (await _library.AddCanvasAsync(Guid.NewGuid(), song, Info)).Error);
        Assert.Equal(ids[2], Index.ActiveCanvasOf(song)!.Id);
        await _library.SetActiveCanvasAsync(ids[1]);
        await _library.TrashCanvasAsync(ids[1]);
        Assert.Equal(ids[0], Index.ActiveCanvasOf(song)!.Id);

        var added = await CanvasAsync(song);
        Assert.Equal(LibraryError.NotFound, (await _library.RestoreAsync(ids[1])).Error);
        await _library.TrashCanvasAsync(ids[0]);
        Assert.True((await _library.RestoreAsync(ids[1])).Succeeded);
        Assert.Equal(added, Index.ActiveCanvasOf(song)!.Id);
        Assert.Single(_library.Current.Canvases, canvas => canvas.IsActive);

        await _library.MoveToTrashAsync(song);
        await _library.RestoreAsync(song);
        Assert.Equal(3, Index.CanvasesOf(song).Count());
        Assert.True(_library.Current.IsConsistent());
    }

    [Fact]
    public async Task Undone_additions_release_their_files_only_when_the_library_closes()
    {
        var song = await SongAsync("A");
        var video = await VideoAsync("Klip", song);
        await CanvasAsync(song);
        await _library.UndoAsync();
        await _library.UndoAsync();
        Assert.Empty(_library.Current.Videos);
        Assert.Equal(2, _files.All.Count);
        await _library.RedoAsync();
        Assert.Equal(video, Assert.Single(_library.Current.Videos).Id);
        _library.Dispose();
        Assert.Equal((ManagedFileKind.Video, video), Assert.Single(_files.All));
    }

    private async Task<Guid> SongAsync(string title)
    {
        if (_library.State != LibraryState.Ready)
        {
            await _library.LoadAsync(TestContext.Current.CancellationToken);
        }

        return await _library.AddAsync(title);
    }

    private async Task<Guid> LyricsAsync(Guid song, Guid? version, string name, string text)
    {
        var id = Guid.NewGuid();
        _files.Save(id, []);
        var result = await _library.SaveLyricsAsync(song, version, new LyricsDraft(name, "", "", LrcFormat.Parse(text)), id);
        Assert.True(result.Succeeded);
        return result.Id!.Value;
    }

    private async Task<Guid> VideoAsync(string title, Guid song)
    {
        var id = Guid.NewGuid();
        _files.Commit(null!, ManagedFileKind.Video, id);
        Assert.True((await _library.AddVideoAsync(id, title, Info, [song])).Succeeded);
        return id;
    }

    private async Task<Guid> CanvasAsync(Guid song)
    {
        var id = Guid.NewGuid();
        _files.Commit(null!, ManagedFileKind.Canvas, id);
        Assert.True((await _library.AddCanvasAsync(id, song, Info)).Succeeded);
        return id;
    }

    private sealed class MemoryFiles : IFileStore, IVideoStore
    {
        public HashSet<(ManagedFileKind Kind, Guid Id)> All { get; } = [];

        public long AvailableBytes => 0;

        public void Save(Guid id, byte[] content) => All.Add((ManagedFileKind.Lyrics, id));

        public Stream Open(Guid id) => throw new NotSupportedException();

        public bool Delete(Guid id) => Delete(ManagedFileKind.Lyrics, id);

        public IReadOnlyList<Guid> List() => throw new NotSupportedException();

        public string? PublicPathOf(Guid id) => null;

        public IMediaWork CreateWork() => throw new NotSupportedException();

        public void Commit(IMediaWork work, ManagedFileKind kind, Guid id) => All.Add((kind, id));

        public MediaInput? Find(ManagedFileKind kind, Guid id) => throw new NotSupportedException();

        public bool Delete(ManagedFileKind kind, Guid id) => All.Remove((kind, id));

        public IReadOnlyList<Guid> List(ManagedFileKind kind) => throw new NotSupportedException();

        public void ClearWorkFiles()
        {
        }
    }
}
