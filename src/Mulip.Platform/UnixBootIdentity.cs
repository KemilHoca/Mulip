using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Mulip.Application.Security;

namespace Mulip.Platform;

/// <summary>
/// Çekirdeğin her açılışta yeniden ürettiği kimlik ve varsa masaüstü oturumunun kimliği. Oturum kimliği yoksa yalnız
/// yeniden başlatma ayırt edilir; parola deposu oturum kapanınca zaten kilitlenir.
/// </summary>
[SupportedOSPlatform("linux")]
public sealed class LinuxBootIdentity : IBootIdentity
{
    public string? Current { get; } = Read();

    private static string? Read()
    {
        try
        {
            var boot = File.ReadAllText("/proc/sys/kernel/random/boot_id").Trim();
            return Guid.TryParse(boot, out _) ? $"{boot}-{Environment.GetEnvironmentVariable("XDG_SESSION_ID")}" : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacBootIdentity : IBootIdentity
{
    private const uint CallerSession = uint.MaxValue;

    public string? Current { get; } = Read();

    private static string? Read()
    {
        Span<byte> buffer = stackalloc byte[64];
        nint length = buffer.Length;
        fixed (byte* pointer = buffer)
        {
            if (SystemControl("kern.bootsessionuuid", pointer, &length, 0, 0) != 0
                || !Guid.TryParse(Marshal.PtrToStringUTF8((nint)pointer), out var boot)
                || SessionGetInfo(CallerSession, out var session, out _) != 0)
            {
                return null;
            }

            return $"{boot:D}-{session:X8}";
        }
    }

    [LibraryImport("libSystem.dylib", EntryPoint = "sysctlbyname", StringMarshalling = StringMarshalling.Utf8)]
    private static partial int SystemControl(string name, void* oldValue, nint* oldLength, nint newValue, nint newLength);

    [LibraryImport("/System/Library/Frameworks/Security.framework/Security")]
    private static partial int SessionGetInfo(uint session, out uint sessionId, out uint attributes);
}
