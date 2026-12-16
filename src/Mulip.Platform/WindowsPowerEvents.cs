using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Playback;

namespace Mulip.Platform;

[SupportedOSPlatform("windows")]
internal sealed unsafe partial class WindowsPowerEvents : IPowerEvents, IDisposable
{
    private const int DeviceNotifyCallback = 2;
    private const uint Suspend = 4;

    private readonly PowerCallback _callback;
    private readonly nint _registration;

    public WindowsPowerEvents()
    {
        // Windows çağrıyı süreç boyunca yapar; temsilci alanda tutulduğu için çöp toplayıcı onu silmez.
        _callback = OnPowerChanged;
        var subscription = new Subscription { Callback = Marshal.GetFunctionPointerForDelegate(_callback) };
        if (PowerRegisterSuspendResumeNotification(DeviceNotifyCallback, &subscription, out _registration) != 0)
        {
            _registration = 0;
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint PowerCallback(nint context, uint type, nint setting);

    public event EventHandler? Suspending;

    public void Dispose()
    {
        if (_registration != 0)
        {
            _ = PowerUnregisterSuspendResumeNotification(_registration);
        }
    }

    private uint OnPowerChanged(nint context, uint type, nint setting)
    {
        if (type == Suspend)
        {
            Suspending?.Invoke(this, EventArgs.Empty);
        }

        return 0;
    }

    [LibraryImport("powrprof.dll")]
    private static partial uint PowerRegisterSuspendResumeNotification(uint flags, Subscription* recipient, out nint registration);

    [LibraryImport("powrprof.dll")]
    private static partial uint PowerUnregisterSuspendResumeNotification(nint registration);

    [StructLayout(LayoutKind.Sequential)]
    private struct Subscription
    {
        public nint Callback;
        public nint Context;
    }
}
