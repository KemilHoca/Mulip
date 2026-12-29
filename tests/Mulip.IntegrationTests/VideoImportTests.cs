using System.Text.RegularExpressions;
using Mulip.Application.Import;
using Mulip.Application.Library;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Infrastructure.Media;
using Mulip.Infrastructure.Storage;
using Mulip.Infrastructure.Workspaces;
using Mulip.Tests.Shared;

namespace Mulip.IntegrationTests;

/// <summary>Gerçek FFmpeg ile video dönüştürme ve çalışma alanına ekleme.</summary>
public sealed class VideoImportTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("mulip-test-").FullName;
    private readonly VideoConverter _converter = new(MediaFixture.Runner);
    private readonly MulipDataPaths _paths;
    private readonly DemoWorkspace _workspace;
    private readonly LibraryService _library;
    private readonly VideoImportService _import;

    public VideoImportTests()
    {
        MediaFixture.RequireVideoEncoder();
        _paths = new(Path.Combine(_root, "veri"));
        _workspace = new(_paths);
        _library = new(_workspace.Library, TimeProvider.System, _workspace.Media, _workspace.Artwork, null, _workspace.Lyrics, _workspace.Videos);
        _import = new(_workspace, _library, _converter);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Target => Path.Combine(_root, "cikti.mp4");

    public void Dispose()
    {
        _import?.Dispose();
        TestFolder.Delete(_root);
    }

    [Theory]
    [InlineData("a.mov", "mpeg4", "aac")]
    [InlineData("a.mkv", "ffv1", "libvorbis")]
    [InlineData("a.avi", "mpeg4", "libmp3lame")]
    [InlineData("a.webm", "libvpx-vp9", "libopus")]
    [InlineData("a.wmv", "wmv2", "wmav2")]
    [InlineData("a.mpg", "mpeg2video", "mp2")]
    [InlineData("a.flv", "flv", "libmp3lame")]
    [InlineData("a.3gp", "mpeg4", "aac")]
    public async Task Every_supported_container_becomes_mp4(string name, string video, string audio)
    {
        MediaFixture.RequireEncoder(video);
        MediaFixture.RequireEncoder(audio);
        var source = Create(name, "testsrc2=s=320x240:r=25:d=2", "-c:v", video, "-c:a", audio);
        var before = await File.ReadAllBytesAsync(source, Token);
        var info = await _converter.ConvertAsync(source, Target, cancellationToken: Token);
        Assert.Equal((320, 240, true), (info.Width, info.Height, info.HasAudio));
        Assert.Equal(25, info.FrameRate, 1);

        // Kodlayıcılar sese en çok birkaç kare sessizlik ekler; macOS'un AAC kodlayıcısı FLV'de 0,22 saniye ekliyor.
        Assert.Equal(2, info.Duration.TotalSeconds, 0.3);
        Assert.Equal(new FileInfo(Target).Length, info.SizeBytes);
        Assert.Equal(before, await File.ReadAllBytesAsync(source, Token));
    }

    [Fact]
    public async Task Phone_rotation_pixel_shape_and_hdr_are_applied()
    {
        // Yan çekilmiş telefon videosu dik görünür.
        var upright = Create("dik.mp4", "testsrc2=s=640x360:r=30:d=1", "-c:v", "mpeg4");
        var rotated = Path.Combine(_root, "donuk.mp4");
        MediaFixture.Run("-display_rotation", "90", "-i", upright, "-c", "copy", rotated);
        var info = await _converter.ConvertAsync(rotated, Target, cancellationToken: Token);
        Assert.Equal((360, 640), (info.Width, info.Height));

        var wide = Create("genis.mkv", "testsrc2=s=720x576:r=25:d=1,setsar=64/45", "-c:v", "ffv1");
        info = await _converter.ConvertAsync(wide, Target, cancellationToken: Token);
        Assert.Equal((1024, 576), (info.Width, info.Height));

        var hdr = Create("hdr.mkv", "testsrc2=s=640x360:r=25:d=1,format=yuv420p10le", "-c:v", "ffv1",
            "-color_trc", "smpte2084", "-color_primaries", "bt2020", "-colorspace", "bt2020nc");
        info = await _converter.ConvertAsync(hdr, Target, cancellationToken: Token);
        Assert.Equal((640, 360), (info.Width, info.Height));
    }

    [Fact]
    public async Task Colors_stay_the_same()
    {
        foreach (var size in new[] { "320x240", "1280x720" })
        {
            var source = Create("renk.mkv", $"color=c=0xC83214:s={size}:r=25:d=1", "-c:v", "ffv1", "-pix_fmt", "bgr0");
            var info = await _converter.ConvertAsync(source, Target, cancellationToken: Token);
            using var player = new Infrastructure.Videos.VideoPlayerFactory(MediaFixture.Runner)
                .Open(new VideoRequest(MediaInput.File(Target), info, IsLoop: true), 64, 64);
            var pixels = new byte[player.FrameWidth * player.FrameHeight * 4];
            long shown = 0;
            for (var i = 0; i < 1000 && !player.TryCopyFrame(pixels, player.FrameWidth * 4, ref shown); i++)
            {
                await Task.Delay(10, Token);
            }

            Assert.InRange(pixels[2], 0xC8 - 6, 0xC8 + 6);
            Assert.InRange(pixels[1], 0x32 - 6, 0x32 + 6);
            Assert.InRange(pixels[0], 0x14 - 6, 0x14 + 6);
        }
    }

    [Fact]
    public async Task Suitable_mp4_is_not_compressed_again_and_small_sources_stay_small()
    {
        var original = Create("a.mkv", "testsrc2=s=1280x720:r=25:d=4", "-c:v", "mpeg4", "-b:v", "1500k");
        var first = await _converter.ConvertAsync(original, Target, cancellationToken: Token);
        Assert.InRange(first.SizeBytes, 0, new FileInfo(original).Length * 2);

        var copy = Path.Combine(_root, "kopya.mp4");
        var second = await _converter.ConvertAsync(Target, copy, cancellationToken: Token);
        Assert.Equal((first.Width, first.Height, first.HasAudio), (second.Width, second.Height, second.HasAudio));
        Assert.Equal(await VideoHashAsync(Target), await VideoHashAsync(copy));

        static async Task<string> VideoHashAsync(string path) => (await MediaFixture.Runner.RunAsync(
            "ffmpeg", ["-nostdin", "-v", "error", "-i", path, "-map", "0:v", "-c", "copy", "-f", "md5", "-"], null, Token)).Output;
    }

    [Fact]
    public async Task Broken_file_does_not_stop_the_others_and_leaves_nothing_behind()
    {
        await _library.LoadAsync(Token);
        var song = await _library.AddAsync("Şarkı");
        var broken = Path.Combine(_root, "bozuk.mp4");
        await File.WriteAllTextAsync(broken, "video değil", Token);
        var audioOnly = Path.Combine(_root, "yalniz-ses.mp4");
        MediaFixture.Run("-f", "lavfi", "-i", "sine=d=1", audioOnly);
        _import.Enqueue(
            [Create("Konser Kaydı.mkv", "testsrc2=s=320x240:r=25:d=2", "-c:v", "ffv1"), broken, audioOnly, Path.Combine(_root, "yok.mp4")], [song]);
        await _import.Completion;

        Assert.Equal(
            [(VideoImportStatus.Done, null), (VideoImportStatus.Failed, false), (VideoImportStatus.Failed, true), (VideoImportStatus.Failed, false)],
            _import.Items.Select(item => (item.Status, item.Error is { } error ? error == ImportError.UnsupportedContent : (bool?)null)));
        var video = Assert.Single(_library.Current.Videos);
        Assert.Equal("Konser Kaydı", video.Title);
        Assert.Equal(song, Assert.Single(_library.Current.SongVideos).SongId);
        Assert.Equal([video.Id], _workspace.Videos.List(ManagedFileKind.Video));
        Assert.Empty(Directory.GetFiles(Path.Combine(_paths.DemoImportDirectory, "video")));
        Assert.Empty(await _workspace.InspectAllAsync(Token));
    }

    [Fact]
    public async Task Canceled_video_is_not_added()
    {
        await _library.LoadAsync(Token);
        var source = Create("uzun.mkv", "testsrc2=s=1280x720:r=30:d=20", "-c:v", "mpeg4");
        _import.Enqueue([source, source], []);
        while (_import.Items[0].Progress == 0)
        {
            Assert.True(_import.Items[0].IsActive, $"Dönüştürme başlamadan bitti: {_import.Items[0].Error}");
            await Task.Delay(5, Token);
        }

        _import.Cancel(_import.Items[1].Id);
        _import.Cancel(_import.Items[0].Id);
        await _import.Completion;
        Assert.All(_import.Items, item => Assert.Equal(VideoImportStatus.Canceled, item.Status));
        Assert.Empty(_library.Current.Videos);
        Assert.Empty(Directory.GetFiles(_paths.DemoImportDirectory, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Canvas_takes_the_chosen_part_without_sound()
    {
        await _library.LoadAsync(Token);
        var song = await _library.AddAsync("Şarkı");
        var source = Create("uzun.mkv", "testsrc2=s=2560x1440:r=30:d=12", "-c:v", "mpeg4", "-q:v", "5");
        var result = await _import.AddCanvasAsync(
            song, source, new VideoClip(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(5)), new Progress<double>(), error => Assert.Fail($"{error}"), Token);
        Assert.True(result!.Succeeded);
        var canvas = Assert.Single(_library.Current.Canvases);
        Assert.Equal((1920, 1080, false), (canvas.Info.Width, canvas.Info.Height, canvas.Info.HasAudio));
        Assert.Equal(5, canvas.Info.Duration.TotalSeconds, 0.1);

        ImportError? problem = null;
        Assert.Null(await _import.AddCanvasAsync(song, Path.Combine(_root, "yok.mp4"), new VideoClip(default, TimeSpan.FromSeconds(3)),
            new Progress<double>(), error => problem = error, Token));
        Assert.NotNull(problem);
        Assert.Single(_workspace.Videos.List(ManagedFileKind.Canvas));
    }

    /// <param name="video">Süresi <c>d=</c> ile yazılır; ses de aynı uzunlukta üretilir.</param>
    private string Create(string name, string video, params string[] output)
    {
        // "-shortest" kullanılmaz: ses, makinenin hızına göre görüntüden 0,4 saniye kadar uzun kalabiliyor.
        var length = Regex.Match(video, @"\bd=(\d+)").Groups[1].Value;
        var path = Path.Combine(_root, name);
        MediaFixture.Run(["-f", "lavfi", "-i", video, "-f", "lavfi", "-i", $"sine=d={length}", .. output, path]);
        return path;
    }
}
