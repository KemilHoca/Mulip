using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Security;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Normal kapanıştan sonra parola sormadan devam etmeyi sağlayan tek kullanımlık belirteç. İşletim sisteminin
/// güvenli deposundadır, bilgisayarın bu açılışına bağlıdır ve okunmadan önce silinir.
/// </summary>
internal sealed class SessionTicket(ISecureKeyStore store, IBootIdentity boot)
{
    private const string Name = "session";
    private const byte Version = 1;
    private const int PrefixSize = 1 + 16 + MasterKey.Size;

    public bool Save(Guid accountId, MasterKey key)
    {
        if (!store.IsAvailable || boot.Current is not { Length: > 0 } bootId)
        {
            return false;
        }

        byte[] secret = [Version, .. accountId.ToByteArray(bigEndian: true), .. key.Bytes, .. Encoding.UTF8.GetBytes(bootId)];
        try
        {
            store.Save(Name, secret);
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

    public (Guid AccountId, MasterKey Key)? Consume()
    {
        var secret = store.IsAvailable ? store.Load(Name) : null;

        // Silinemeyen belirteç ikinci kez kullanılabilirdi; bu durumda hiç kullanılmaz.
        if (!store.Delete(Name) || secret is null)
        {
            return null;
        }

        try
        {
            return secret.Length > PrefixSize
                && secret[0] == Version
                && Encoding.UTF8.GetString(secret.AsSpan(PrefixSize)) == boot.Current
                    ? (new Guid(secret.AsSpan(1, 16), bigEndian: true), MasterKey.From(secret.AsSpan(17, MasterKey.Size)))
                    : null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <summary>Bekleyen belirteç bu hesabın mı? Belirteci harcamaz.</summary>
    public bool IsFor(Guid accountId)
    {
        var secret = store.IsAvailable ? store.Load(Name) : null;
        try
        {
            return secret is { Length: > PrefixSize } && secret[0] == Version && new Guid(secret.AsSpan(1, 16), bigEndian: true) == accountId
                && Encoding.UTF8.GetString(secret.AsSpan(PrefixSize)) == boot.Current;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    public bool Forget() => store.Delete(Name);
}
