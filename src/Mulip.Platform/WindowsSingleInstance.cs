using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Playback;

namespace Mulip.Platform;

[SupportedOSPlatform("windows")]
internal sealed partial class WindowsSingleInstance : ISingleInstance
{
    private const int AnyProcess = -1;

    private readonly EventWaitHandle _signal;
    private readonly ManualResetEvent? _stop;
    private readonly Thread? _listener;

    /// <param name="name">Aynı veri klasörünü kullanan süreçlerde aynı olan ad.</param>
    public WindowsSingleInstance(string name)
    {
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, $@"Local\{name}", out var isFirst);
        IsFirst = isFirst;
        if (isFirst)
        {
            // İş parçacığı havuzunun beklemesi, bırakıldıktan sonra da adı kısa süre açık tutuyor ve yeni açılan Mulip kendini
            // ikinci sanabiliyordu. Kendi iş parçacığı bitince ad kesin olarak boşalır.
            _stop = new ManualResetEvent(false);
            _listener = new Thread(Listen) { IsBackground = true, Name = "Mulip tek pencere" };
            _listener.Start();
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
        if (_listener is not null && _listener != Thread.CurrentThread)
        {
            _stop!.Set();
            _listener.Join(TimeSpan.FromSeconds(2));
        }

        _signal.Dispose();
        _stop?.Dispose();
    }

    private void Listen()
    {
        WaitHandle[] handles = [_stop!, _signal];
        while (WaitHandle.WaitAny(handles) != 0)
        {
            ActivationRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllowSetForegroundWindow(int processId);
}
