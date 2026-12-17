using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Playback;

namespace Mulip.Platform;

/// <summary>macOS'un uyku bildirimi (IOKit). Bildirimler kendi iş parçacığındaki döngüde beklenir.</summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class MacPowerEvents : IPowerEvents
{
    private const string IOKit = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const uint CanSleep = 0xE0000270;
    private const uint WillSleep = 0xE0000280;

    private static MacPowerEvents? _current;
    private static uint _root;

    public MacPowerEvents()
    {
        _current = this;
        new Thread(Listen) { IsBackground = true, Name = "Mulip uyku bildirimi" }.Start();
    }

    public event EventHandler? Suspending;

    private static void Listen()
    {
        try
        {
            _root = IORegisterForSystemPower(0, out var port, &OnPowerChanged, out _);
            if (_root == 0)
            {
                return;
            }

            var mode = Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(CoreFoundation), "kCFRunLoopDefaultMode"));
            CFRunLoopAddSource(CFRunLoopGetCurrent(), IONotificationPortGetRunLoopSource(port), mode);
            CFRunLoopRun();
        }
        catch (Exception exception) when (exception is DllNotFoundException or EntryPointNotFoundException)
        {
            // Bildirim yoksa yalnız uykuda kendiliğinden duraklatma çalışmaz.
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnPowerChanged(nint context, uint service, uint message, nint argument)
    {
        if (message == WillSleep)
        {
            _current?.Suspending?.Invoke(_current, EventArgs.Empty);
        }

        // Yanıt verilmezse macOS uykuya geçmek için 30 saniye bekler.
        if (message is WillSleep or CanSleep)
        {
            _ = IOAllowPowerChange(_root, argument);
        }
    }

    [LibraryImport(IOKit)]
    private static partial uint IORegisterForSystemPower(
        nint context, out nint port, delegate* unmanaged[Cdecl]<nint, uint, uint, nint, void> callback, out uint notifier);

    [LibraryImport(IOKit)]
    private static partial nint IONotificationPortGetRunLoopSource(nint port);

    [LibraryImport(IOKit)]
    private static partial int IOAllowPowerChange(uint root, nint notification);

    [LibraryImport(CoreFoundation)]
    private static partial nint CFRunLoopGetCurrent();

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopAddSource(nint loop, nint source, nint mode);

    [LibraryImport(CoreFoundation)]
    private static partial void CFRunLoopRun();
}
