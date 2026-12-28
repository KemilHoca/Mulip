using Mulip.Application.Accounts;
using Mulip.Application.Library;
using Mulip.Core.Library;

namespace Mulip.SecurityTests;

/// <summary>Şifreli hesaba gerçek depodan geçirilerek eklenen müzik, video ve Canvas. İçerik ses değildir; depo içeriğe bakmaz.</summary>
internal static class MediaSamples
{
    public static readonly byte[] Music = Create("fLaC GizliMuzik", 5000);
    public static readonly byte[] Video = Create("ftyp GizliVideo", 7000);
    public static readonly byte[] Canvas = Create("ftyp GizliCanvas", 3000);

    /// <summary>Dosyada geçerse içerik şifresiz yazılmış demektir.</summary>
    public static readonly string[] Secrets = ["GizliMuzik", "GizliVideo", "GizliCanvas", "GizliKlip"];

    public static async Task AddAsync(IAccountSession session, LibraryService library, Guid song, DateTimeOffset now)
    {
        var (music, video, canvas) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await CommitMusicAsync(session, music, Music);
        await CommitVideoAsync(session, ManagedFileKind.Video, video, Video);
        await CommitVideoAsync(session, ManagedFileKind.Canvas, canvas, Canvas);
        var audio = new AudioInfo { Codec = "flac", SampleRate = 44100, Channels = 2, SizeBytes = Music.Length };
        Assert.True((await library.ReplaceAllAsync(library.Current with
        {
            Media = [.. library.Current.Media, new MediaAsset
            {
                Id = music, SongId = song, Source = audio, Archive = audio, Sha256 = "", IsBitExact = true, LastModifiedAt = now,
            }],
            Videos = [.. library.Current.Videos, new Video
            {
                Id = video, Title = "GizliKlip", Info = new(64, 48, 25, false, TimeSpan.FromSeconds(4), Video.Length), AddedAt = now, LastModifiedAt = now,
            }],
            Canvases = [.. library.Current.Canvases, new SongCanvas
            {
                Id = canvas, SongId = song, Info = new(64, 48, 25, false, TimeSpan.FromSeconds(4), Canvas.Length), IsActive = true, Order = 0,
                LastModifiedAt = now,
            }],
        })).Succeeded);
    }

    public static async Task CommitMusicAsync(IAccountSession session, Guid id, byte[] content, string extension = ".flac")
    {
        var store = session.Media;
        await using var work = store.CreateWork(extension);
        work.Write(new MemoryStream(content));
        store.Commit(work, id, extension);
    }

    public static async Task CommitVideoAsync(IAccountSession session, ManagedFileKind kind, Guid id, byte[] content)
    {
        var store = session.Videos;
        await using var work = store.CreateWork();
        work.Write(new MemoryStream(content));
        store.Commit(work, kind, id);
    }

    /// <summary>Kayıtlardaki ilk müzik, video ve Canvas eklenen içerikle aynı mı?</summary>
    public static void AssertContent(IAccountSession session, LibraryData library)
    {
        Assert.Equal(Music, Read(session.Media.OpenAudio(library.Media[0].Id)));
        Assert.Equal(Video, Read(session.Videos.Find(ManagedFileKind.Video, library.Videos[0].Id)!.Open()));
        Assert.Equal(Canvas, Read(session.Videos.Find(ManagedFileKind.Canvas, library.Canvases[0].Id)!.Open()));
    }

    public static byte[] Read(Stream stream)
    {
        using (stream)
        {
            var content = new byte[stream.Length];
            stream.ReadExactly(content);
            return content;
        }
    }

    public static byte[] Create(string start, int length)
    {
        var content = new byte[length];
        new Random(length).NextBytes(content);
        System.Text.Encoding.UTF8.GetBytes(start).CopyTo(content, 0);
        return content;
    }
}
