using System.Security.Cryptography;
using Mulip.Application.Security;

namespace Mulip.Infrastructure.Accounts;

internal enum RememberedKind : byte
{
    /// <summary>Şifreli hesabın ana anahtarı.</summary>
    MasterKey = 1,

    /// <summary>Şifresiz hesabın parola zarfının özeti; parola değişince eşleşmez.</summary>
    PlainLock = 2,
}

/// <summary>
/// "Beni hatırla" (Belge 03 §7, 1.1.2): kullanıcı isterse hesabın açma sırrı, bilgisayar yeniden başlasa da kullanılmak üzere işletim
/// sisteminin güvenli deposunda durur. Parolanın kendisi hiçbir yere yazılmaz. Hesap klasörüne ve yedeğe girmez.
/// </summary>
internal sealed class RememberedSecrets(ISecureKeyStore store)
{
    private const byte Version = 1;
    private const int PrefixSize = 2 + 16;

    public bool IsAvailable => store.IsAvailable;

    public bool Save(Guid accountId, RememberedKind kind, ReadOnlySpan<byte> value)
    {
        if (!store.IsAvailable)
        {
            return false;
        }

        byte[] secret = [Version, (byte)kind, .. accountId.ToByteArray(bigEndian: true), .. value];
        try
        {
            store.Save(NameFor(accountId), secret);
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <summary>Çağıran, işi bitince diziyi siler.</summary>
    public byte[]? Load(Guid accountId, RememberedKind kind)
    {
        var secret = store.IsAvailable ? store.Load(NameFor(accountId)) : null;
        try
        {
            return secret is { Length: > PrefixSize } && secret[0] == Version && secret[1] == (byte)kind
                && new Guid(secret.AsSpan(2, 16), bigEndian: true) == accountId
                    ? secret[PrefixSize..]
                    : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public bool Has(Guid accountId, RememberedKind kind)
    {
        var value = Load(accountId, kind);
        CryptographicOperations.ZeroMemory(value);
        return value is not null;
    }

    /// <returns>Sır artık yoksa <c>true</c>.</returns>
    public bool Forget(Guid accountId) => store.Delete(NameFor(accountId));

    private static string NameFor(Guid accountId) => $"remember-{accountId:N}";
}
