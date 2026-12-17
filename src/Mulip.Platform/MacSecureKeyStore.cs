using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Security;

namespace Mulip.Platform;

/// <summary>
/// Sırları macOS Anahtar Zinciri'nde (Keychain) saklar. İmzasız bir uygulamada çalışan dosya tabanlı zincir kullanılır;
/// yeni kipteki zincir Apple geliştirici imzası ister.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe partial class MacSecureKeyStore : ISecureKeyStore
{
    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const int Success = 0;
    private const int ItemNotFound = -25300;

    private readonly byte[] _service;

    /// <param name="folder">Farklı veri klasörü kullanan Mulip'lerin sırları karışmaz.</param>
    public MacSecureKeyStore(string folder)
    {
        var scope = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(folder))), 0, 8);
        _service = Encoding.UTF8.GetBytes($"Mulip-{scope}");
    }

    public bool IsAvailable
    {
        get
        {
            if (SecKeychainCopyDefault(out var keychain) != Success)
            {
                return false;
            }

            CFRelease(keychain);
            return true;
        }
    }

    public void Save(string name, ReadOnlySpan<byte> secret)
    {
        var account = Encoding.UTF8.GetBytes(name);
        fixed (byte* value = secret)
        {
            if (!Delete(name) || SecKeychainAddGenericPassword(
                0, (uint)_service.Length, _service, (uint)account.Length, account, (uint)secret.Length, value, 0) != Success)
            {
                throw new IOException("Sır güvenli depoya yazılamadı.");
            }
        }
    }

    public byte[]? Load(string name)
    {
        var account = Encoding.UTF8.GetBytes(name);
        if (SecKeychainFindGenericPassword(
            0, (uint)_service.Length, _service, (uint)account.Length, account, out var length, out var value, out var item) != Success)
        {
            return null;
        }

        var content = new Span<byte>((void*)value, (int)length);
        var secret = content.ToArray();
        CryptographicOperations.ZeroMemory(content);
        _ = SecKeychainItemFreeContent(0, value);
        CFRelease(item);
        return secret;
    }

    public bool Delete(string name)
    {
        var account = Encoding.UTF8.GetBytes(name);
        var status = SecKeychainFindGenericPassword(
            0, (uint)_service.Length, _service, (uint)account.Length, account, 0, 0, out var item);
        if (status != Success)
        {
            return status == ItemNotFound;
        }

        var isDeleted = SecKeychainItemDelete(item) == Success;
        CFRelease(item);
        return isDeleted;
    }

    [LibraryImport(Security)]
    private static partial int SecKeychainCopyDefault(out nint keychain);

    [LibraryImport(Security)]
    private static partial int SecKeychainAddGenericPassword(
        nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, uint passwordLength, byte* password, nint item);

    [LibraryImport(Security)]
    private static partial int SecKeychainFindGenericPassword(
        nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, out uint passwordLength, out nint password, out nint item);

    /// <summary>Parolayı istemeden yalnız kaydı bulur.</summary>
    [LibraryImport(Security)]
    private static partial int SecKeychainFindGenericPassword(
        nint keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, nint passwordLength, nint password, out nint item);

    [LibraryImport(Security)]
    private static partial int SecKeychainItemDelete(nint item);

    [LibraryImport(Security)]
    private static partial int SecKeychainItemFreeContent(nint attributes, nint data);

    [LibraryImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation")]
    private static partial void CFRelease(nint value);
}
