using System.Text.Json;
using Mulip.Infrastructure.Security;
using Mulip.Infrastructure.Storage;

namespace Mulip.Infrastructure.Accounts;

/// <summary>Şifrelenmeden önceki belge zarfı: sürüm numarası ve içerik.</summary>
internal sealed record VaultDocument<T>(int SchemaVersion, T Value)
    where T : class
{
    public static byte[] Serialize(T value, int version = 1) =>
        JsonSerializer.SerializeToUtf8Bytes(new VaultDocument<T>(version, value), MulipJson.Options);

    /// <exception cref="JsonException">Belge içeriği geçersiz.</exception>
    /// <exception cref="NewerFormatException">Belge daha yeni bir sürüme ait.</exception>
    public static T Parse(byte[] content, int newestVersion = 1)
    {
        if (VaultDocument.VersionOf(content) > newestVersion)
        {
            throw new NewerFormatException();
        }

        return JsonSerializer.Deserialize<VaultDocument<T>>(content, MulipJson.Options)?.Value
            ?? throw new JsonException("Belge boş.");
    }
}

internal static class VaultDocument
{
    public static int? VersionOf(byte[] content) =>
        JsonSerializer.Deserialize<VersionHeader>(content, MulipJson.Options)?.SchemaVersion;

    private sealed record VersionHeader(int SchemaVersion);
}
