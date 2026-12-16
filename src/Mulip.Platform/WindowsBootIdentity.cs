using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Microsoft.Win32;
using Mulip.Application.Security;

namespace Mulip.Platform;

/// <summary>
/// Windows'un açılış sayacı ile oturum kimliğini (logon LUID) birleştirir. Hızlı başlatma açıkken sayaç
/// artmayabilir; kullanıcı yeniden oturum açtığı için oturum kimliği yine değişir.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed partial class WindowsBootIdentity : IBootIdentity
{
    private const string BootKey =
        @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters";

    private const uint TokenQuery = 0x0008;
    private const int TokenStatisticsClass = 10;

    public string? Current { get; } = Read();

    private static string? Read()
    {
        if (Registry.GetValue(BootKey, "BootId", null) is not int bootId || !OpenProcessToken(GetCurrentProcess(), TokenQuery, out var token))
        {
            return null;
        }

        try
        {
            return GetTokenInformation(token, TokenStatisticsClass, out var statistics, Marshal.SizeOf<TokenStatistics>(), out _)
                ? $"{bootId:X8}-{statistics.AuthenticationId:X16}"
                : null;
        }
        finally
        {
            CloseHandle(token);
        }
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetTokenInformation(
        nint token, int informationClass, out TokenStatistics information, int length, out int returnLength);

    /// <summary>Win32 TOKEN_STATISTICS.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    private struct TokenStatistics
    {
        public ulong TokenId;
        public ulong AuthenticationId;
        public long ExpirationTime;
        public int TokenType;
        public int ImpersonationLevel;
        public uint DynamicCharged;
        public uint DynamicAvailable;
        public uint GroupCount;
        public uint PrivilegeCount;
        public ulong ModifiedId;
    }
}
