using System.Security.Cryptography;
using System.Text;
using Mulip.Application.Playback;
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

/// <summary>Medya kutusu, uyku bildirimi ve tek pencere desteği henüz yazılmamış sistemler.</summary>
public sealed class UnavailableSystemIntegration : ISystemMediaControls, IPowerEvents, ISingleInstance
{
    public event EventHandler<MediaCommand>? CommandReceived { add { } remove { } }

    public event EventHandler<TimeSpan>? SeekRequested { add { } remove { } }

    public event EventHandler? Suspending { add { } remove { } }

    public event EventHandler? ActivationRequested { add { } remove { } }

    public bool IsFirst => true;

    public void Attach(nint window)
    {
    }

    public void Show(MediaDisplay? display)
    {
    }

    public void Dispose()
    {
    }
}

public static class PlatformServices
{
    public static ISystemMediaControls CreateMediaControls() =>
#if WINDOWS
        new WindowsMediaControls();
#else
        new UnavailableSystemIntegration();
#endif

    public static IPowerEvents CreatePowerEvents() =>
        OperatingSystem.IsWindows() ? new WindowsPowerEvents() : new UnavailableSystemIntegration();

    /// <param name="dataFolder">Farklı veri klasörü kullanan Mulip'ler birbirini engellemez.</param>
    public static ISingleInstance CreateSingleInstance(string dataFolder)
    {
        var name = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(dataFolder.ToUpperInvariant())), 0, 8);
        return OperatingSystem.IsWindows() ? new WindowsSingleInstance($"Mulip-{name}") : new UnavailableSystemIntegration();
    }

    public static ISecureKeyStore CreateSecureKeyStore(string folder) =>
        OperatingSystem.IsWindows() ? new WindowsSecureKeyStore(folder) : new UnavailableSecureKeyStore();

    public static IBootIdentity CreateBootIdentity() =>
        OperatingSystem.IsWindows() ? new WindowsBootIdentity() : new UnknownBootIdentity();
}
