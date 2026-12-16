using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Playback;

namespace Mulip.Platform;

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsSingleInstance : ISingleInstance
{
    private const int AnyProcess = -1;

    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle? _wait;

    /// <param name="name">Aynı veri klasörünü kullanan süreçlerde aynı olan ad.</param>
    public WindowsSingleInstance(string name)
    {
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}", out var isFirst);
        IsFirst = isFirst;
        if (isFirst)
        {
            _wait = ThreadPool.RegisterWaitForSingleObject(
                _signal, (_, _) => ActivationRequested?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, executeOnlyOnce: false);
        }
        else
        {
            // Windows arka plandaki pencerenin öne gelmesini yalnız kullanıcının açtığı süreç izin verirse kabul eder.
            AllowSetForegroundWindow(AnyProcess);
            _signal.Set();
        }
    }

    public event EventHandler? ActivationRequested;

    public bool IsFirst { get; }

    public void Dispose()
    {
        _wait?.Unregister(null);
        _signal.Dispose();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);
}
