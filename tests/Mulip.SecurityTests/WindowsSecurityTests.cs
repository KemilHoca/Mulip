using System.Runtime.Versioning;
using System.Security.Cryptography;
using Mulip.Platform;

namespace Mulip.SecurityTests;

/// <summary>Gerçek Windows güvenli deposu (DPAPI) ve oturum kimliği.</summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsSecurityTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("mulip-test-").FullName;

    public WindowsSecurityTests() => Assert.SkipUnless(OperatingSystem.IsWindows(), "Yalnız Windows.");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Secret_is_stored_encrypted_and_bound_to_its_name()
    {
        var store = new WindowsSecureKeyStore(Path.Combine(_folder, "Device"));
        var secret = RandomNumberGenerator.GetBytes(48);
        Assert.Null(store.Load("a"));
        Assert.True(store.Delete("a"));

        store.Save("a", [1, 2, 3]);
        store.Save("a", secret);

        Assert.Equal(secret, store.Load("a"));
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_folder, "Device")));
        Assert.Equal(-1, File.ReadAllBytes(file).AsSpan().IndexOf(secret.AsSpan(0, 8)));

        File.Copy(file, Path.Combine(_folder, "Device", "b.bin"));
        Assert.Null(store.Load("b"));

        File.WriteAllText(file, "bozuk");
        Assert.Null(store.Load("a"));
        Assert.True(store.Delete("a"));
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void Boot_identity_is_known_and_stable_during_the_session()
    {
        var identity = new WindowsBootIdentity().Current;

        Assert.Matches("^[0-9A-F]{8}-[0-9A-F]{16}$", identity);
        Assert.DoesNotMatch("-0{16}$", identity);
        Assert.Equal(identity, new WindowsBootIdentity().Current);
    }
}
