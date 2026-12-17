using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Playback;

namespace Mulip.Platform;

/// <summary>
/// macOS'un "Şu An Çalan" bölümü ve medya tuşları (MediaPlayer çatısı). Kapak gösterilmez. Arayüz iş parçacığından
/// çağrılmalıdır.
/// </summary>
[SupportedOSPlatform("macos")]
internal sealed unsafe partial class MacMediaControls : ISystemMediaControls
{
    /// <summary>Sorun ararken medya tuşlarını kapatmak için; bkz. macOS deneme listesi.</summary>
    public const string DisableVariable = "MULIP_DISABLE_MEDIA_KEYS";

    private const string ObjectiveC = "/usr/lib/libobjc.dylib";
    private const string MediaPlayer = "/System/Library/Frameworks/MediaPlayer.framework/MediaPlayer";
    private const nint Playing = 1;
    private const nint Paused = 2;
    private const nint Stopped = 3;

    /// <summary>macOS konumu kendisi ilerletir; bundan küçük farklar yeniden bildirilmez.</summary>
    private static readonly TimeSpan PositionTolerance = TimeSpan.FromSeconds(2);

    private static MacMediaControls? _current;

    private nint _library;
    private nint _center;
    private nint _next;
    private MediaDisplay? _shown;
    private DateTimeOffset _shownAt;

    public event EventHandler<MediaCommand>? CommandReceived;

    public event EventHandler<TimeSpan>? SeekRequested;

    public void Attach(nint window)
    {
        if (_center != 0 || Environment.GetEnvironmentVariable(DisableVariable) == "1" || !NativeLibrary.TryLoad(MediaPlayer, out _library))
        {
            return;
        }

        _current = this;
        var target = CreateTarget();
        var commands = Send(Class("MPRemoteCommandCenter"), "sharedCommandCenter");
        foreach (var (command, action) in new[]
        {
            ("playCommand", "mulipPlay:"), ("pauseCommand", "mulipPause:"), ("togglePlayPauseCommand", "mulipToggle:"),
            ("nextTrackCommand", "mulipNext:"), ("previousTrackCommand", "mulipPrevious:"), ("changePlaybackPositionCommand", "mulipSeek:"),
        })
        {
            SendMessage(Send(commands, command), Selector("addTarget:action:"), target, Selector(action));
        }

        _next = Send(commands, "nextTrackCommand");
        _center = Send(Class("MPNowPlayingInfoCenter"), "defaultCenter");
    }

    public void Show(MediaDisplay? display)
    {
        if (_center == 0)
        {
            return;
        }

        var (before, now) = (_shown, DateTimeOffset.UtcNow);
        if (display is null)
        {
            if (before is not null)
            {
                _shown = null;
                SendMessage(_center, Selector("setNowPlayingInfo:"), 0);
                SendMessage(_center, Selector("setPlaybackState:"), Stopped);
            }

            return;
        }

        var expected = before is null ? TimeSpan.Zero : before.Position + (before.IsPlaying ? now - _shownAt : TimeSpan.Zero);
        if (before is not null
            && before with { Position = default } == display with { Position = default }
            && (expected - display.Position).Duration() < PositionTolerance)
        {
            return;
        }

        (_shown, _shownAt) = (display, now);
        var info = Send(Class("NSMutableDictionary"), "dictionary");
        Set(info, "MPMediaItemPropertyTitle", Text(display.Title));
        Set(info, "MPMediaItemPropertyArtist", Text(display.Artist));
        Set(info, "MPMediaItemPropertyPlaybackDuration", Number(display.Duration.TotalSeconds));
        Set(info, "MPNowPlayingInfoPropertyElapsedPlaybackTime", Number(display.Position.TotalSeconds));
        Set(info, "MPNowPlayingInfoPropertyPlaybackRate", Number(display.IsPlaying ? 1 : 0));
        SendMessage(_center, Selector("setNowPlayingInfo:"), info);
        SendMessage(_center, Selector("setPlaybackState:"), display.IsPlaying ? Playing : Paused);
        SendMessage(_next, Selector("setEnabled:"), display.HasNext ? 1 : 0);
    }

    /// <summary>Komutların çağırdığı küçük Objective-C sınıfı; uygulama boyunca yaşar.</summary>
    private static nint CreateTarget()
    {
        var type = objc_allocateClassPair(Class("NSObject"), "MulipMediaTarget", 0);
        Add("mulipPlay:", &OnPlay);
        Add("mulipPause:", &OnPause);
        Add("mulipToggle:", &OnToggle);
        Add("mulipNext:", &OnNext);
        Add("mulipPrevious:", &OnPrevious);
        Add("mulipSeek:", &OnSeek);
        objc_registerClassPair(type);
        return Send(Send(type, "alloc"), "init");

        // "q@:@": NSInteger döndürür; nesne, seçici ve olay alır.
        void Add(string name, delegate* unmanaged[Cdecl]<nint, nint, nint, nint> action) =>
            class_addMethod(type, Selector(name), action, "q@:@");
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnPlay(nint self, nint selector, nint e) => Raise(MediaCommand.Play);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnPause(nint self, nint selector, nint e) => Raise(MediaCommand.Pause);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnToggle(nint self, nint selector, nint e) =>
        Raise(_current?._shown?.IsPlaying == true ? MediaCommand.Pause : MediaCommand.Play);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnNext(nint self, nint selector, nint e) => Raise(MediaCommand.Next);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnPrevious(nint self, nint selector, nint e) => Raise(MediaCommand.Previous);

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static nint OnSeek(nint self, nint selector, nint e)
    {
        var position = TimeSpan.FromSeconds(Math.Max(0, SendMessageForDouble(e, Selector("positionTime"))));
        _current?.SeekRequested?.Invoke(_current, position);
        return 0;
    }

    /// <returns>MPRemoteCommandHandlerStatusSuccess.</returns>
    private static nint Raise(MediaCommand command)
    {
        _current?.CommandReceived?.Invoke(_current, command);
        return 0;
    }

    /// <param name="key">MediaPlayer çatısındaki metin sabitinin adı.</param>
    private void Set(nint dictionary, string key, nint value) =>
        SendMessage(dictionary, Selector("setObject:forKey:"), value, Marshal.ReadIntPtr(NativeLibrary.GetExport(_library, key)));

    private static nint Text(string value)
    {
        var utf8 = Marshal.StringToCoTaskMemUTF8(value);
        try
        {
            return SendMessage(Class("NSString"), Selector("stringWithUTF8String:"), utf8);
        }
        finally
        {
            Marshal.FreeCoTaskMem(utf8);
        }
    }

    private static nint Number(double value) => SendMessage(Class("NSNumber"), Selector("numberWithDouble:"), value);

    private static nint Class(string name) => objc_getClass(name);

    private static nint Selector(string name) => sel_registerName(name);

    private static nint Send(nint target, string selector) => SendMessage(target, Selector(selector));

    [LibraryImport(ObjectiveC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_getClass(string name);

    [LibraryImport(ObjectiveC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint sel_registerName(string name);

    [LibraryImport(ObjectiveC, StringMarshalling = StringMarshalling.Utf8)]
    private static partial nint objc_allocateClassPair(nint parent, string name, nint extraBytes);

    [LibraryImport(ObjectiveC)]
    private static partial void objc_registerClassPair(nint type);

    [LibraryImport(ObjectiveC, StringMarshalling = StringMarshalling.Utf8)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static partial bool class_addMethod(nint type, nint selector, delegate* unmanaged[Cdecl]<nint, nint, nint, nint> action, string types);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendMessage(nint target, nint selector);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendMessage(nint target, nint selector, nint argument);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendMessage(nint target, nint selector, nint first, nint second);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial nint SendMessage(nint target, nint selector, double argument);

    [LibraryImport(ObjectiveC, EntryPoint = "objc_msgSend")]
    private static partial double SendMessageForDouble(nint target, nint selector);
}
