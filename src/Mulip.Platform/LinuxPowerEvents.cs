using System.Runtime.Versioning;
using Microsoft.Win32.SafeHandles;
using Mulip.Application.Playback;
using Tmds.DBus.Protocol;

namespace Mulip.Platform;

/// <summary>
/// systemd-logind'in uyku bildirimi. Müzik uykudan önce dursun diye uyku kısa süre geciktirilir; izin bildirimden hemen
/// sonra bırakılır ve uyanınca yeniden alınır.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class LinuxPowerEvents : IPowerEvents, IDisposable
{
    private const string Service = "org.freedesktop.login1";
    private const string Root = "/org/freedesktop/login1";
    private const string Manager = "org.freedesktop.login1.Manager";

    /// <summary>Oynatıcının durması için verilen süre.</summary>
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(500);

    private DBusConnection? _connection;
    private SafeFileHandle? _delay;

    public LinuxPowerEvents() => Ready = StartAsync();

    public event EventHandler? Suspending;

    /// <summary>Dinlemeye başlandı mı? Sistem bunu sağlamıyorsa <c>false</c>.</summary>
    internal Task<bool> Ready { get; }

    public void Dispose()
    {
        _delay?.Dispose();
        _connection?.Dispose();
    }

    private async Task<bool> StartAsync()
    {
        try
        {
            if (DBusAddress.System is not { Length: > 0 } address)
            {
                return false;
            }

            _connection = new DBusConnection(address);
            await _connection.ConnectAsync().ConfigureAwait(false);
            await _connection.WatchSignalAsync(
                Service, Root, Manager, "PrepareForSleep", (message, _) => message.GetBodyReader().ReadBool(),
                async (Notification<bool> notification) =>
                {
                    if (notification.HasValue)
                    {
                        await OnSleepAsync(notification.Value).ConfigureAwait(false);
                    }
                },
                (SynchronizationContext?)null, ObserverFlags.None, null).ConfigureAwait(false);
            await DelaySleepAsync().ConfigureAwait(false);
            return true;
        }
        catch (Exception exception) when (DBus.IsExpected(exception))
        {
            // systemd kullanmayan sistemde uyku bildirimi yoktur.
            return false;
        }
    }

    private async Task OnSleepAsync(bool isStarting)
    {
        if (!isStarting)
        {
            await DelaySleepAsync().ConfigureAwait(false);
            return;
        }

        Suspending?.Invoke(this, EventArgs.Empty);
        await Task.Delay(Delay).ConfigureAwait(false);
        Interlocked.Exchange(ref _delay, null)?.Dispose();
    }

    private async Task DelaySleepAsync()
    {
        try
        {
            _delay ??= await _connection!.CallMethodAsync(
                DBus.Call(_connection, Service, Root, Manager, "Inhibit", "ssss", (ref MessageWriter writer) =>
                {
                    writer.WriteString("sleep");
                    writer.WriteString("Mulip");
                    writer.WriteString("Müziği uykudan önce durdurmak");
                    writer.WriteString("delay");
                }),
                (message, _) => message.GetBodyReader().ReadHandle<SafeFileHandle>(), null).ConfigureAwait(false);
        }
        catch (Exception exception) when (DBus.IsExpected(exception))
        {
            // Geciktirme izni yoksa müzik yine durur; yalnız uykudan hemen önce değil, uyanınca durabilir.
        }
    }
}
