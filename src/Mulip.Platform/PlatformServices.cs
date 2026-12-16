using Mulip.Application.Security;

namespace Mulip.Platform;

/// <summary>Güvenli deposu henüz desteklenmeyen sistemler: sır düz metin yazılmaz, parola her açılışta istenir.</summary>
public sealed class UnavailableSecureKeyStore : ISecureKeyStore
{
    public bool IsAvailable => false;

    public void Save(string name, ReadOnlySpan<byte> secret) => throw new IOException("Güvenli depo yok.");

    public byte[]? Load(string name) => null;

    public bool Delete(string name) => true;
}

public sealed class UnknownBootIdentity : IBootIdentity
{
    public string? Current => null;
}

public static class PlatformServices
{
    public static ISecureKeyStore CreateSecureKeyStore(string folder) =>
        OperatingSystem.IsWindows() ? new WindowsSecureKeyStore(folder) : new UnavailableSecureKeyStore();

    public static IBootIdentity CreateBootIdentity() =>
        OperatingSystem.IsWindows() ? new WindowsBootIdentity() : new UnknownBootIdentity();
}
