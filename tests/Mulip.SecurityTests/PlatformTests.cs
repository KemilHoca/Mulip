using System.Security.Cryptography;
using Mulip.Application.Playback;
using Mulip.Platform;
using Tmds.DBus.Protocol;

// Derleyici, sisteme uymayan testi atlayan SkipUnless çağrısını tanımıyor.
#pragma warning disable CA1416

namespace Mulip.SecurityTests;

/// <summary>
/// İşletim sistemi servisleri, taklit edilmeden. Çalıştığı sisteme göre ilgili olanlar denenir. Parola deposu olmayan bir
/// Linux'ta (ör. masaüstüsüz sunucu) depo testi atlanır.
/// </summary>
public sealed class PlatformTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Secrets_are_kept_separated_by_name_and_folder_and_deleted()
    {
        var store = PlatformServices.CreateSecureKeyStore(_folder);
        Assert.SkipUnless(store.IsAvailable, "Bu oturumda kilidi açık parola deposu yok.");
        var (first, second) = (RandomNumberGenerator.GetBytes(48), RandomNumberGenerator.GetBytes(120));
        try
        {
            Assert.Null(store.Load("session"));
            store.Save("session", first);
            store.Save("device", second);
            Assert.Equal(first, store.Load("session"));
            Assert.Equal(second, PlatformServices.CreateSecureKeyStore(_folder).Load("device"));
            Assert.Null(PlatformServices.CreateSecureKeyStore(Path.Combine(_folder, "başka")).Load("session"));

            store.Save("session", second);
            Assert.Equal(second, store.Load("session"));
            Assert.True(store.Delete("session"));
            Assert.Null(store.Load("session"));
            Assert.Equal(second, store.Load("device"));
            Assert.True(store.Delete("session"));
        }
        finally
        {
            store.Delete("session");
            Assert.True(store.Delete("device"));
            (store as IDisposable)?.Dispose();
        }
    }

    [Fact]
    public void Boot_is_identified_the_same_way_every_time()
    {
        var boot = PlatformServices.CreateBootIdentity().Current;
        Assert.False(string.IsNullOrWhiteSpace(boot));
        Assert.Equal(boot, PlatformServices.CreateBootIdentity().Current);
    }

    [Fact]
    public async Task Second_start_activates_the_first_window()
    {
        var activated = new SemaphoreSlim(0);
        using (var first = PlatformServices.CreateSingleInstance(_folder))
        {
            first.ActivationRequested += (_, _) => activated.Release();
            Assert.True(first.IsFirst);
            for (var i = 0; i < 25; i++)
            {
                using var second = PlatformServices.CreateSingleInstance(_folder);
                Assert.False(second.IsFirst);
                Assert.True(await activated.WaitAsync(TimeSpan.FromSeconds(5), Token));
            }

            using var other = PlatformServices.CreateSingleInstance(Path.Combine(_folder, "başka"));
            Assert.True(other.IsFirst);
        }

        using var restarted = PlatformServices.CreateSingleInstance(_folder);
        Assert.True(restarted.IsFirst);
    }

    /// <summary>Kilit dosyası yöntemi Windows'ta da çalışır; böylece her sistemde denenir.</summary>
    [Fact]
    public async Task Lock_file_lets_only_one_process_run()
    {
        var name = $"mulip-test-{Guid.NewGuid():N}"[..24];
        var activated = new SemaphoreSlim(0);
        using (var first = new UnixSingleInstance(_folder, name))
        {
            first.ActivationRequested += (_, _) => activated.Release();
            using var second = new UnixSingleInstance(_folder, name);
            Assert.Equal((true, false), (first.IsFirst, second.IsFirst));
            Assert.True(await activated.WaitAsync(TimeSpan.FromSeconds(5), Token));
        }

        using var restarted = new UnixSingleInstance(_folder, name);
        Assert.True(restarted.IsFirst);
    }

    /// <summary>Masaüstünün medya kutusu gibi davranan ikinci bir bağlantı, şarkıyı okur ve düğmelere basar.</summary>
    [Fact]
    public async Task Linux_media_box_shows_the_song_and_sends_commands()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux() && DBusAddress.Session is { Length: > 0 }, "D-Bus oturumu yok.");
        using var controls = new LinuxMediaControls();
        var commands = new List<MediaCommand>();
        var positions = new List<TimeSpan>();
        controls.CommandReceived += (_, command) => commands.Add(command);
        controls.SeekRequested += (_, position) => positions.Add(position);
        using var desktop = new DBusConnection(DBusAddress.Session!);
        await desktop.ConnectAsync();
        var song = new MediaDisplay(
            "Şarkı", "Sanatçı", "/tmp/kapak görseli.jpg", IsPlaying: true, HasNext: true, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(3));
        Assert.False(await IsListedAsync());

        controls.Show(song);
        await WaitAsync(IsListedAsync);
        var properties = await PropertiesAsync("org.mpris.MediaPlayer2.Player");
        Assert.Equal("Playing", properties["PlaybackStatus"].GetString());
        var metadata = properties["Metadata"].GetDictionary<string, VariantValue>();
        Assert.Equal("Şarkı", metadata["xesam:title"].GetString());
        Assert.Equal(["Sanatçı"], metadata["xesam:artist"].GetArray<string>());
        Assert.Equal(180_000_000, metadata["mpris:length"].GetInt64());
        Assert.Equal("file:///tmp/kapak%20g%C3%B6rseli.jpg", metadata["mpris:artUrl"].GetString());
        Assert.InRange(properties["Position"].GetInt64(), 10_000_000, 15_000_000);
        Assert.Equal("Mulip", (await PropertiesAsync("org.mpris.MediaPlayer2"))["Identity"].GetString());

        foreach (var member in new[] { "PlayPause", "Next", "Previous", "Play", "Stop" })
        {
            await CallAsync(member);
        }

        Assert.Equal([MediaCommand.Pause, MediaCommand.Next, MediaCommand.Previous, MediaCommand.Play, MediaCommand.Pause], commands);
        var track = metadata["mpris:trackid"].GetObjectPathAsString();
        await CallAsync("SetPosition", "ox", (ref MessageWriter writer) =>
        {
            writer.WriteObjectPath(track);
            writer.WriteInt64(90_000_000);
        });
        await CallAsync("SetPosition", "ox", (ref MessageWriter writer) =>
        {
            writer.WriteObjectPath("/eski/sarki");
            writer.WriteInt64(1);
        });
        Assert.Equal([TimeSpan.FromSeconds(90)], positions);

        var changes = new SemaphoreSlim(0);
        using var watch = await desktop.AddMatchAsync(
            new MatchRule { Type = MessageType.Signal, Path = controls.Path, Member = "PropertiesChanged" },
            (message, _) => message.MemberAsString, (Notification<string?> _) => changes.Release(), false, ObserverFlags.None, null);
        controls.Show(song with { IsPlaying = false });
        Assert.True(await changes.WaitAsync(TimeSpan.FromSeconds(5), Token));
        Assert.Equal("Paused", (await PropertiesAsync("org.mpris.MediaPlayer2.Player"))["PlaybackStatus"].GetString());

        // Hesap kilitlenince şarkının adı masaüstünde kalmaz.
        controls.Show(null);
        await WaitAsync(async () => !await IsListedAsync());

        async Task<bool> IsListedAsync() => (await desktop.ListServicesAsync()).Contains(LinuxMediaControls.BusName);

        Task<Dictionary<string, VariantValue>> PropertiesAsync(string type) => desktop.CallMethodAsync(
            DBus.Call(desktop, LinuxMediaControls.BusName, controls.Path, "org.freedesktop.DBus.Properties", "GetAll", "s",
                (ref MessageWriter writer) => writer.WriteString(type)),
            (message, _) => message.GetBodyReader().ReadDictionaryOfStringToVariantValue(), null);

        Task CallAsync(string member, string? signature = null, DBus.WriteArguments? write = null) => desktop.CallMethodAsync(
            DBus.Call(desktop, LinuxMediaControls.BusName, controls.Path, "org.mpris.MediaPlayer2.Player", member, signature, write));
    }

    [Fact]
    public async Task Linux_sleep_notification_is_listened_to()
    {
        Assert.SkipUnless(OperatingSystem.IsLinux() && Directory.Exists("/run/systemd/seats"), "systemd-logind yok.");
        using var power = new LinuxPowerEvents();
        Assert.True(await power.Ready.WaitAsync(TimeSpan.FromSeconds(10), Token));
    }

    private static async Task WaitAsync(Func<Task<bool>> condition)
    {
        for (var attempt = 0; !await condition(); attempt++)
        {
            Assert.True(attempt < 100);
            await Task.Delay(50, Token);
        }
    }
}
