using System.Security.Cryptography;
using System.Text.Json;
using Mulip.Infrastructure.Security;

namespace Mulip.Infrastructure.Accounts;

/// <summary>
/// Ana anahtarı yenilenen hesabın eski anahtarlarının tanıma özetleri. Özet HKDF-SHA-256 ile üretilir; ondan anahtar elde
/// edilemez. Yalnız eski yedeğin aynı hesaba ait olduğunu göstermeye yarar.
/// </summary>
internal sealed record KeyLineage(IReadOnlyList<string> Ids)
{
    public static string IdOf(MasterKey key, Guid accountId)
    {
        Span<byte> id = stackalloc byte[32];
        HKDF.DeriveKey(HashAlgorithmName.SHA256, key.Bytes, id, accountId.ToByteArray(bigEndian: true), "mulip/key-id/v1"u8);
        return Convert.ToHexStringLower(id);
    }

    public static byte[] Serialize(IReadOnlyList<string> ids) => VaultDocument<KeyLineage>.Serialize(new KeyLineage(ids));

    /// <param name="read">Hesabın veya yedeğin belgelerini okur.</param>
    public static async Task<IReadOnlyList<string>> ReadAsync(
        Func<string, CancellationToken, Task<byte[]?>> read, CancellationToken cancellationToken)
    {
        try
        {
            return await read(VaultDocuments.FormerKeys, cancellationToken).ConfigureAwait(false) is { } content
                ? VaultDocument<KeyLineage>.Parse(content).Ids
                : [];
        }
        catch (Exception exception) when (exception is VaultDamagedException or JsonException)
        {
            return [];
        }
    }

    /// <summary>İki kopyanın bugünkü veya eski anahtarlarından biri ortaksa ikisi de aynı hesaptan gelmiştir.</summary>
    public static async Task<bool> IsSharedAsync(
        Guid accountId,
        MasterKey first, Func<string, CancellationToken, Task<byte[]?>> readFirst,
        MasterKey second, Func<string, CancellationToken, Task<byte[]?>> readSecond,
        CancellationToken cancellationToken)
    {
        var known = (await ReadAsync(readFirst, cancellationToken).ConfigureAwait(false)).Append(IdOf(first, accountId)).ToHashSet();
        return (await ReadAsync(readSecond, cancellationToken).ConfigureAwait(false)).Append(IdOf(second, accountId)).Any(known.Contains);
    }
}
