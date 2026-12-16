using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Security;

namespace Mulip.Platform;

/// <summary>
/// Sırları Windows DPAPI ile saklar: dosyayı yalnız aynı Windows kullanıcısı, aynı bilgisayarda çözebilir.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSecureKeyStore(string folder) : ISecureKeyStore
{
    public bool IsAvailable => true;

    public void Save(string name, ReadOnlySpan<byte> secret)
    {
        var plain = secret.ToArray();
        var temporaryPath = $"{PathOf(name)}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(temporaryPath, ProtectedData.Protect(plain, Entropy(name), DataProtectionScope.CurrentUser));
            File.Move(temporaryPath, PathOf(name), overwrite: true);
        }
        catch (Exception exception) when (exception is CryptographicException or UnauthorizedAccessException)
        {
            throw new IOException("Sır güvenli depoya yazılamadı.", exception);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
            File.Delete(temporaryPath);
        }
    }

    public byte[]? Load(string name)
    {
        try
        {
            return ProtectedData.Unprotect(File.ReadAllBytes(PathOf(name)), Entropy(name), DataProtectionScope.CurrentUser);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    public bool Delete(string name)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                File.Delete(PathOf(name));
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Bir sırrın dosyası başka bir sırrın adıyla kullanılamasın.</summary>
    private static byte[] Entropy(string name) => Encoding.UTF8.GetBytes($"Mulip/{name}");

    private string PathOf(string name) => Path.Combine(folder, $"{name}.bin");
}
