using System.Text.Json;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Şifrelenmeden önceki belge zarfı: sürüm numarası ve içerik.</summary>
internal sealed record VaultDocument<T>(int SchemaVersion, T Value)
    where T : class
{
    private const int CurrentVersion = 1;

    public static byte[] Serialize(T value) =>
        JsonSerializer.SerializeToUtf8Bytes(new VaultDocument<T>(CurrentVersion, value), MulipJson.Options);

    /// <exception cref="JsonException">Belge içeriği geçersiz.</exception>
    /// <exception cref="NewerFormatException">Belge daha yeni bir sürüme ait.</exception>
    public static T Parse(byte[] content)
    {
        if (JsonSerializer.Deserialize<VersionHeader>(content, MulipJson.Options)?.SchemaVersion > CurrentVersion)
        {
            throw new NewerFormatException();
        }

        return JsonSerializer.Deserialize<VaultDocument<T>>(content, MulipJson.Options)?.Value
            ?? throw new JsonException("Belge boş.");
    }

    private sealed record VersionHeader(int SchemaVersion);
}
