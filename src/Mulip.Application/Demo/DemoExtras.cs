using Mulip.Application.Lyrics;
using Mulip.Application.Workspaces;
using Mulip.Core.Library;
using Mulip.Core.Lyrics;

namespace Mulip.Application.Demo;

/// <summary>Uygulamayla gelen örnek video veya Canvas.</summary>
public sealed record DemoVideo(
    string Name, ManagedFileKind Kind, int Width, int Height, double FrameRate, bool HasAudio, double Seconds)
{
    public VideoInfo ToInfo(long sizeBytes) => new(Width, Height, FrameRate, HasAudio, TimeSpan.FromSeconds(Seconds), sizeBytes);
}

/// <summary>Örnek sözler, video ve Canvas. Sözler Mulip için yazılmıştır; telifli içerik yoktur.</summary>
internal sealed class DemoExtras(IWorkspace workspace, IDemoMedia media, DateTimeOffset now)
{
    private const string FirstLight = """
        [00:00.60]Pencerede ince bir ışık
        [00:03.10]Uyandırır evleri
        [00:05.60]Kahvenin buğusunda
        [00:08.10]Günün ilk sözleri

        [00:10.60]Adımlarım hafifledi
        [00:13.10]Sokak bana kaldı
        [00:15.60]Geceden ne taşıdıysam
        [00:18.10]Sabah geri aldı
        """;

    private const string FirstLightEnglish = """
        [00:00.60]A thin light on the window
        [00:03.10]Wakes the houses up
        [00:05.60]In the steam of coffee
        [00:08.10]The first words of the day

        [00:10.60]My steps have grown lighter
        [00:13.10]The street is mine alone
        [00:15.60]Whatever I carried from the night
        [00:18.10]The morning took it home
        """;

    private const string NightRoad = """
        [00:01.40]Şehir arkamda kaldı
        [00:04.20]Önümde uzun yol
        [00:07.10]Ay biraz yol gösterdi
        [00:10.00]Gerisi sessiz, bol

        [00:12.80]Çizgiler aktı durdu
        [00:15.70]Radyo kısık, ben uyanık
        [00:18.50]Gece yolu bilir beni
        """;

    private readonly List<ManagedFile> _written = [];

    /// <summary>Yazılamazsa (disk dolu) yazılanlar silinir ve kütüphane olduğu gibi döner; demo yine açılır.</summary>
    public async Task<LibraryData> AddAsync(LibraryData library, CancellationToken cancellationToken)
    {
        try
        {
            var night = library.Songs.First(song => song.Title == "Gece Yolu").Id;
            var morning = library.Songs.First(song => song.Title == "İlk Işık").Id;
            library = library with
            {
                Lyrics =
                [
                    AddLyrics(morning, "", "Türkçe", FirstLight, isActive: true, order: 0),
                    AddLyrics(morning, "Çeviri", "English", FirstLightEnglish, isActive: false, order: 1),
                    AddLyrics(night, "", "Türkçe", NightRoad, isActive: true, order: 0),
                ],
            };

            foreach (var item in media.Videos)
            {
                var (id, info) = await AddVideoFileAsync(item, cancellationToken);
                library = item.Kind == ManagedFileKind.Canvas
                    ? library with
                    {
                        Canvases =
                        [
                            .. library.Canvases,
                            new SongCanvas
                            {
                                Id = id, SongId = morning, Info = info, IsActive = library.Canvases.Count == 0,
                                Order = library.Canvases.Count, LastModifiedAt = now,
                            },
                        ],
                    }
                    : library with
                    {
                        Videos = [new Video
                        {
                            Id = id, Title = "Gece Yolu (Klip)", Description = "Mulip'in kendi ürettiği kısa klip.", Info = info,
                            PosterId = await AddPosterAsync(item, cancellationToken), AddedAt = now, LastModifiedAt = now,
                        }],
                        SongVideos = [new SongVideo
                        {
                            Id = Guid.NewGuid(), SongId = night, VideoId = id, Note = "0:03 ay görünüyor, 0:08 yol hızlanıyor.", Order = 0, LastModifiedAt = now,
                        }],
                    };
            }

            return library;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Delete();
            return library with { Lyrics = [], Videos = [], SongVideos = [], Canvases = [] };
        }
    }

    public void Delete()
    {
        foreach (var file in _written)
        {
            _ = file.Kind switch
            {
                ManagedFileKind.Artwork => workspace.Artwork.Delete(file.Id),
                ManagedFileKind.Lyrics => workspace.Lyrics.Delete(file.Id),
                _ => workspace.Videos?.Delete(file.Kind, file.Id),
            };
        }
    }

    private LyricsVersion AddLyrics(Guid songId, string name, string language, string lrc, bool isActive, int order)
    {
        var id = Track(ManagedFileKind.Lyrics);
        LyricsService.Write(workspace.Lyrics, id, LrcFormat.Parse(lrc));
        return new LyricsVersion
        {
            Id = Guid.NewGuid(), SongId = songId, Name = name, Language = language, TextId = id, IsSynced = true, IsActive = isActive,
            Order = order, LastModifiedAt = now,
        };
    }

    private async Task<(Guid Id, VideoInfo Info)> AddVideoFileAsync(DemoVideo video, CancellationToken cancellationToken)
    {
        var store = workspace.Videos ?? throw new IOException("Video alanı yok.");
        var id = Track(video.Kind);
        var work = store.CreateWorkFile();
        long size;
        await using (var source = media.OpenVideo(video))
        await using (var target = File.Create(work))
        {
            await source.CopyToAsync(target, cancellationToken);
            size = source.Length;
        }

        store.Commit(work, video.Kind, id);
        return (id, video.ToInfo(size));
    }

    private async Task<Guid> AddPosterAsync(DemoVideo video, CancellationToken cancellationToken)
    {
        var id = Track(ManagedFileKind.Artwork);
        using var content = new MemoryStream();
        await using var source = media.OpenPoster(video);
        await source.CopyToAsync(content, cancellationToken);
        workspace.Artwork.Save(id, content.ToArray());
        return id;
    }

    private Guid Track(ManagedFileKind kind)
    {
        var id = Guid.NewGuid();
        _written.Add(new ManagedFile(kind, id));
        return id;
    }
}
