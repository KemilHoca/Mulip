using Mulip.Application.Security;

namespace Mulip.Tests.Shared;

/// <summary>İşletim sistemi güvenli deposunun bellekteki taklidi. Her örnek ayrı bir bilgisayar sayılır.</summary>
internal sealed class FakeSecureKeyStore : ISecureKeyStore
{
    public Dictionary<string, byte[]> Secrets { get; } = [];

    public bool IsAvailable { get; set; } = true;

    public void Save(string name, ReadOnlySpan<byte> secret) => Secrets[name] = secret.ToArray();

    public byte[]? Load(string name) => Secrets.TryGetValue(name, out var secret) ? secret.ToArray() : null;

    public bool Delete(string name)
    {
        Secrets.Remove(name);
        return true;
    }
}

internal sealed class FakeBootIdentity : IBootIdentity
{
    public string? Current { get; set; } = "açılış-1";
}
