using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Mulip.Application.Library;
using Mulip.Application.Playback;
using Mulip.Application.Videos;
using Mulip.Core.Library;
using Mulip.Desktop.Services;
using Mulip.Desktop.ViewModels;
using Mulip.Desktop.Views;
using Mulip.Tests.Shared;

namespace Mulip.UI.Tests;

/// <summary>Video ekleme, üç mod, müzikle ilişki, not ve Canvas. Dönüştürme gerçek, oynatıcı taklittir.</summary>
public sealed class VideoUiTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public void Dispose() => ShellFixture.DeleteFolder(_folder);

    [AvaloniaFact]
    public async Task Video_is_added_played_and_moves_between_modes_without_restarting()
    {
        OpenWindows.Watch();
        using var shell = await ShellFixture.OpenAsync();
        Play(shell);
        var video = await AddVideoAsync(shell);
        Assert.Equal("Konser", Assert.Single(shell.ViewModel.Video.SongVideos).Title);

        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Videos);
        shell.VisibleTexts();
        shell.Capture("videolar");
        Assert.True(shell.Player.IsPlaying);
        shell.Click(shell.Find<ListBox>("VideoList").GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("play-video")));

        // Müzik duraklar; video kendi ses düzeyiyle oynar.
        var player = Assert.Single(shell.VideoPlayers.Opened);
        Assert.False(shell.Player.IsPlaying);
        Assert.Equal((80, false), player.Sound);
        player.Advance(TimeSpan.FromSeconds(1.5));
        shell.ViewModel.Video.Tick();
        shell.VisibleTexts();
        shell.Capture("video-uygulama-ici");

        shell.Click("VideoFullScreen");
        Assert.Equal(WindowState.FullScreen, shell.Window.WindowState);
        Assert.False(shell.Find<Grid>("ShellContent").IsEnabled);
        shell.VisibleTexts();
        shell.Capture("video-tam-ekran");

        // Klavye (24.12.2026): oklar ses ve konum, M sessiz, Alt + rakam doğrudan ses.
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowUp, RawInputModifiers.None);
        Assert.Equal((85, false), player.Sound);
        shell.Window.KeyPressQwerty(PhysicalKey.M, RawInputModifiers.None);
        Assert.Equal((85, true), player.Sound);
        shell.Window.KeyPressQwerty(PhysicalKey.Digit8, RawInputModifiers.Alt);
        Assert.Equal((89, false), player.Sound);
        shell.Window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
        Assert.True(player.Position.TotalSeconds > 1.5);
        shell.ViewModel.Video.SeekCommand.Execute(1.5);
        shell.Window.KeyPressQwerty(PhysicalKey.F, RawInputModifiers.None);
        Assert.Equal(VideoMode.Inline, shell.ViewModel.Video.Mode);
        shell.Click("VideoFullScreen");
        shell.Window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
        Assert.Equal((WindowState.Normal, VideoMode.Inline), (shell.Window.WindowState, shell.ViewModel.Video.Mode));

        // Sayfa değişince küçük pencereye geçer, geri dönünce aynı oturum sürer.
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Library);
        shell.VisibleTexts();
        var mini = Assert.Single(Windows(), window => window is PictureInPictureWindow);
        Assert.True(mini.Topmost);
        Assert.Equal(1.5, shell.ViewModel.Video.PositionSeconds, 2);
        shell.ViewModel.Video.TogglePictureInPictureCommand.Execute(null);
        shell.VisibleTexts();
        Assert.DoesNotContain(Windows(), window => window is PictureInPictureWindow);
        Assert.Single(shell.VideoPlayers.Opened);

        // Önceden çaldığı için müzik kapanınca sürer.
        shell.Click("VideoClose");
        Assert.True(player.IsDisposed);
        Assert.True(shell.Player.IsPlaying);

        // Duraklatılmışken açılan video kapanınca müzik başlamaz.
        shell.Player.TogglePlayCommand.Execute(null);
        shell.ViewModel.Video.Open(video, songId: null);
        shell.ViewModel.Video.CloseCommand.Execute(null);
        Assert.False(shell.Player.IsPlaying);
    }

    [AvaloniaFact]
    public async Task Notes_have_clickable_times_and_volume_is_remembered()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        await AddVideoAsync(shell);
        shell.ViewModel.Video.OpenSongVideoCommand.Execute(shell.ViewModel.Video.SongVideos[0]);
        shell.VisibleTexts();
        shell.Click("EditNote");
        shell.Find<TextBox>("NoteBox").Text = "0:01 giriş, 0:02.5 solo ve 12:345 zaman değil";
        shell.Click("SaveNote");
        await shell.WaitAsync(() => shell.ViewModel.Video.HasNote && !shell.ViewModel.Video.IsEditingNote);
        shell.VisibleTexts();
        shell.Capture("video-not");
        var times = shell.Find<NoteText>("NoteView").GetVisualDescendants().OfType<Button>().ToList();
        Assert.Equal(2, times.Count);
        shell.Click(times[0]);
        var player = shell.VideoPlayers.Opened[0];
        Assert.Equal(1, player.Position.TotalSeconds);
        shell.Click(times[1]);
        Assert.Equal(2.5, player.Position.TotalSeconds);
        Assert.Equal("0:01 giriş, 0:02.5 solo ve 12:345 zaman değil", LibraryIndex.Of(shell.Service.Current).VideosOfSong(song).Single().Note);

        // Medya tuşları videoyu yönetir; müzik elle başlatılırsa video durur.
        shell.System.Press(MediaCommand.Pause);
        Assert.Equal(VideoPlayerState.Paused, player.State);
        shell.System.Press(MediaCommand.Play);
        Assert.Equal(VideoPlayerState.Playing, player.State);
        shell.System.Suspend();
        Assert.Equal(VideoPlayerState.Paused, player.State);
        shell.Click("VideoPlayPause");
        shell.Player.TogglePlayCommand.Execute(null);
        Assert.Equal((VideoPlayerState.Paused, true), (player.State, shell.Player.IsPlaying));

        shell.ViewModel.Video.Volume = 35;
        shell.Click("VideoMute");
        Assert.Equal((35, true), player.Sound);
        shell.Click("VideoClose");
        Assert.Equal((35, true), (shell.Store.Saved!.VideoVolume, shell.Store.Saved.IsVideoMuted));
    }

    [AvaloniaFact]
    public async Task Video_is_renamed_linked_trashed_and_restored()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        var video = await AddVideoAsync(shell);
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Videos);
        shell.VisibleTexts();
        shell.Click(shell.Find<ListBox>("VideoList").GetVisualDescendants().OfType<Button>().First(button => button.Classes.Contains("edit-video")));
        shell.VisibleTexts();
        shell.Capture("video-formu");
        shell.Find<TextBox>("VideoName").Text = "Yaz Konseri";
        var form = (VideoFormViewModel)shell.Dialogs.Current!;
        form.Songs.Text = "Rüzgâr";
        form.Songs.PickCommand.Execute(form.Songs.Suggestions[0]);
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.Equal(("Yaz Konseri", 2), (shell.Service.Current.Videos.Single(item => item.Id == video).Title, LibraryIndex.Of(shell.Service.Current).SongsOfVideo(video).Count()));

        // Açıkken silinen video kapanır.
        shell.ViewModel.Video.Open(video, song);
        _ = shell.ViewModel.Videos.DeleteCommand.ExecuteAsync(shell.ViewModel.Videos.Videos[0]);
        shell.Click("ConfirmDialog");
        await shell.WaitAsync(() => shell.Service.Current.Videos.All(item => item.Id != video));
        Assert.False(shell.ViewModel.Video.IsOpen);
        Assert.Equal((TrashKind.Video, "Yaz Konseri"), (shell.Trash.Items[0].Kind, shell.Trash.Items[0].Title));
        await shell.Trash.RestoreCommand.ExecuteAsync(shell.Trash.Items[0]);
        Assert.Equal(2, LibraryIndex.Of(shell.Service.Current).SongsOfVideo(video).Count());
    }

    [AvaloniaFact]
    public async Task Canvas_is_cut_shown_only_in_full_screen_and_keeps_its_place()
    {
        using var shell = await ShellFixture.OpenAsync();
        var song = Play(shell);
        shell.Files.Videos = [CreateClip("kisa.mkv", seconds: 12)];
        shell.Player.EnterFullScreenCommand.Execute(null);
        shell.VisibleTexts();
        _ = shell.Player.Canvas.AddCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Dialogs.Current is CanvasFormViewModel);
        var form = (CanvasFormViewModel)shell.Dialogs.Current!;
        form.Start = 4;
        form.Length = 3.5;
        Assert.Equal(4, shell.VideoPlayers.Opened[0].Position.TotalSeconds);
        shell.VisibleTexts();
        shell.Capture("canvas-formu");
        shell.Click("SaveForm");
        await shell.WaitAsync(() => !shell.Dialogs.IsOpen);
        Assert.True(shell.VideoPlayers.Opened[0].IsDisposed);
        var canvas = Assert.Single(shell.Service.Current.Canvases, item => item.SongId == song);
        Assert.Equal((song, 3.5), (canvas.SongId, Math.Round(canvas.Info.Duration.TotalSeconds, 1)));

        var player = shell.VideoPlayers.Opened[1];
        Assert.Equal((true, VideoPlayerState.Playing), (player.Request.IsLoop, player.State));
        player.Advance(TimeSpan.FromSeconds(2));
        await DrawAsync(shell);
        shell.Capture("canvas-onde");

        // Müzik durunca Canvas sürer; görünüm değişince ve tam ekrandan çıkıp dönünce aynı oturum devam eder.
        shell.Player.TogglePlayCommand.Execute(null);
        Assert.Equal(VideoPlayerState.Playing, player.State);
        shell.Player.Canvas.IsInFront = false;
        await DrawAsync(shell);
        shell.Capture("canvas-arkada");
        shell.Player.LeaveFullScreenCommand.Execute(null);
        Assert.Equal(VideoPlayerState.Paused, player.State);
        shell.Player.EnterFullScreenCommand.Execute(null);
        Assert.Equal((VideoPlayerState.Playing, 2.0, 2), (player.State, player.Position.TotalSeconds, shell.VideoPlayers.Opened.Count));

        // Canvas'ı olmayan şarkıya geçince durur; ayardan kapatılınca hiç açılmaz.
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], shell.Service.Current.Songs.First(item => item.Title == "Gece Yolu").Id);
        Assert.True(player.IsDisposed);
        Assert.False(shell.Player.Canvas.HasCanvas);
        Play(shell);
        Assert.True(shell.Player.Canvas.HasCanvas);
        shell.Player.Canvas.IsEnabled = false;
        Assert.False(shell.Player.Canvas.HasCanvas);
        Assert.All(shell.VideoPlayers.Opened, item => Assert.True(item.IsDisposed));

        // Azaltılmış harekette kendiliğinden oynamaz.
        shell.ViewModel.Settings.ReduceMotion = true;
        shell.Player.Canvas.IsEnabled = true;
        Assert.Equal(VideoPlayerState.Paused, shell.VideoPlayers.Opened[^1].State);
        shell.Player.Canvas.PlayByHandCommand.Execute(null);
        Assert.Equal(VideoPlayerState.Playing, shell.VideoPlayers.Opened[^1].State);
    }

    [AvaloniaFact]
    public async Task Too_short_canvas_and_broken_video_are_explained()
    {
        using var shell = await ShellFixture.OpenAsync();
        Play(shell);
        shell.Files.Videos = [CreateClip("cok-kisa.mkv", seconds: 1)];
        await shell.Player.Canvas.AddCommand.ExecuteAsync(null);
        Assert.Equal("Canvas için en az 3 saniyelik video gerekir.", shell.ViewModel.Notifications.Current!.Text);

        var broken = Path.Combine(_folder, "bozuk.mp4");
        await File.WriteAllTextAsync(broken, "video değil", TestContext.Current.CancellationToken);
        shell.Files.Videos = [broken];
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Videos);
        shell.Click("AddVideo");
        await shell.WaitAsync(() => shell.ViewModel.Videos.HasFinishedImports);
        Assert.StartsWith("“bozuk.mp4” eklenemedi:", shell.ViewModel.Notifications.Current!.Text);
        shell.VisibleTexts();
        shell.Capture("videolar-hata");
        shell.Click("ClearVideoImports");
        Assert.Empty(shell.ViewModel.Videos.Imports);
    }

    [AvaloniaFact]
    public async Task Demo_video_and_canvases_are_ready()
    {
        using var shell = await ShellFixture.OpenAsync();
        shell.ViewModel.SelectedNavigationItem = shell.Page(AppPage.Videos);
        shell.VisibleTexts();
        shell.Capture("videolar-demo");
        Assert.Equal(("Gece Yolu (Klip)", "Gece Yolu"), (shell.ViewModel.Videos.Videos[0].Title, shell.ViewModel.Videos.Videos[0].Songs));
        Assert.Equal(2, shell.Service.Current.Canvases.Count);

        // Kayıttaki ölçüler dosyanın kendisiyle aynıdır.
        MediaFixture.RequireFfmpeg();
        shell.ViewModel.Video.Open(shell.Service.Current.Videos[0].Id, null);
        var request = shell.VideoPlayers.Opened[0].Request;
        var actual = await new Infrastructure.Media.VideoConverter(MediaFixture.Runner).ProbeAsync(request.Source.Path!, TestContext.Current.CancellationToken);
        Assert.Equal((actual.Width, actual.Height, actual.HasAudio, actual.SizeBytes), (request.Info.Width, request.Info.Height, request.Info.HasAudio, request.Info.SizeBytes));
        Assert.Equal(actual.Duration.TotalSeconds, request.Info.Duration.TotalSeconds, 0.1);
    }

    [Fact]
    public void Note_is_split_into_text_and_times()
    {
        Assert.Equal(
            [("Solo ", null), ("1:23", 83.0), (" ve ", null), ("1:02:03", 3723.0), (", 99:99 değil", null)],
            VideoPlayerViewModel.SplitNote("Solo 1:23 ve 1:02:03, 99:99 değil").Select(part => (part.Text, part.Time?.TotalSeconds)));
        Assert.Empty(VideoPlayerViewModel.SplitNote(""));
    }

    private async Task<Guid> AddVideoAsync(ShellFixture shell)
    {
        shell.Files.Videos = [CreateClip("Konser.mkv", seconds: 3)];
        await shell.Player.AddVideoCommand.ExecuteAsync(null);
        await shell.WaitAsync(() => shell.Service.Current.Videos.Any(video => video.Title == "Konser"));
        var added = shell.Service.Current.Videos.Single(video => video.Title == "Konser");
        Assert.NotNull(added.PosterId);
        return added.Id;
    }

    private string CreateClip(string name, int seconds)
    {
        MediaFixture.RequireVideoEncoder();
        var path = Path.Combine(_folder, name);
        MediaFixture.Run("-f", "lavfi", "-i", $"testsrc2=s=640x360:r=25:d={seconds}", "-f", "lavfi", "-i", $"sine=d={seconds}", "-c:v", "mpeg4", "-q:v", "4", path);
        return path;
    }

    private static async Task DrawAsync(ShellFixture shell)
    {
        for (var i = 0; i < 5; i++)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            shell.VisibleTexts();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private static Guid Play(ShellFixture shell)
    {
        var song = shell.Service.Current.Songs.Single(item => item.Title == "Şehrin Şarkısı").Id;
        shell.Library.List.Actions.Play([.. shell.Library.Songs.Select(row => row.Id)], song);
        shell.Player.Tick();
        return song;
    }

    private static IEnumerable<Window> Windows() => OpenWindows.All;
}

/// <summary>Testte masaüstü ömrü yoktur; açılan pencereler burada izlenir.</summary>
internal static class OpenWindows
{
    private static readonly List<Window> Opened = [];

    static OpenWindows()
    {
        Window.WindowOpenedEvent.AddClassHandler<Window>((window, _) => Opened.Add(window));
        Window.WindowClosedEvent.AddClassHandler<Window>((window, _) => Opened.Remove(window));
    }

    public static IReadOnlyList<Window> All => Opened;

    /// <summary>İzleme, ilk pencereden önce başlamalıdır.</summary>
    public static void Watch() => Opened.Clear();
}
