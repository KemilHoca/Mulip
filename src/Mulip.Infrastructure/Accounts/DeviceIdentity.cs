using System.Security.Cryptography;
using Mulip.Application.Accounts;
using Mulip.Application.Security;
using NSec.Cryptography;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Bu bilgisayarın bir hesaptaki kimliği: UUID ve Ed25519 anahtar çifti. Her hesap için ayrıdır. Özel anahtar
/// yalnız işletim sisteminin güvenli deposunda durur; hesapta açık anahtar bulunur.
/// </summary>
internal sealed class DeviceIdentity
{
    private static readonly SignatureAlgorithm Algorithm = SignatureAlgorithm.Ed25519;

    private readonly byte[] _privateKey;

    private DeviceIdentity(Guid id, byte[] privateKey)
    {
        Id = id;
        _privateKey = privateKey;
    }

    public Guid Id { get; }

    public static DeviceIdentity? Load(ISecureKeyStore store, Guid accountId)
    {
        var secret = store.IsAvailable ? store.Load(NameFor(accountId)) : null;
        return secret is { Length: 48 } ? new DeviceIdentity(new Guid(secret.AsSpan(0, 16), bigEndian: true), secret[16..]) : null;
    }

    /// <exception cref="IOException">Özel anahtar saklanamadı.</exception>
    public static (DeviceIdentity Identity, TrustedDevice Record) Create(
        ISecureKeyStore store, Guid accountId, string deviceName, DateTimeOffset now)
    {
        using var key = Key.Create(Algorithm, new KeyCreationParameters { ExportPolicy = KeyExportPolicies.AllowPlaintextExport });
        var id = Guid.NewGuid();
        byte[] secret = [.. id.ToByteArray(bigEndian: true), .. key.Export(KeyBlobFormat.RawPrivateKey)];
        try
        {
            store.Save(NameFor(accountId), secret);
            return (new DeviceIdentity(id, secret[16..]), new TrustedDevice
            {
                Id = id,
                Name = deviceName,
                PublicKey = key.PublicKey.Export(KeyBlobFormat.RawPublicKey),
                AddedAt = now,
            });
        }
        finally
        {
            CryptographicOperations.ZeroMemory(secret);
        }
    }

    /// <summary>Hesap silinince bu bilgisayardaki özel anahtarı da silinir.</summary>
    public static void Forget(ISecureKeyStore store, Guid accountId) => store.Delete(NameFor(accountId));

    /// <summary>Rastgele bir metni imzalayıp hesaptaki açık anahtarla sınar; iptal edilmiş kayıt kabul edilmez.</summary>
    public bool IsTrustedBy(IEnumerable<TrustedDevice> devices)
    {
        var record = devices.FirstOrDefault(device => device.Id == Id);
        if (record is not { RevokedAt: null }
            || !PublicKey.TryImport(Algorithm, record.PublicKey, KeyBlobFormat.RawPublicKey, out var publicKey)
            || !Key.TryImport(Algorithm, _privateKey, KeyBlobFormat.RawPrivateKey, out var privateKey))
        {
            return false;
        }

        using (privateKey)
        {
            var challenge = RandomNumberGenerator.GetBytes(32);
            return Algorithm.Verify(publicKey!, challenge, Algorithm.Sign(privateKey!, challenge));
        }
    }

    private static string NameFor(Guid accountId) => $"device-{accountId:N}";
}
