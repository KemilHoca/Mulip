namespace Mulip.Infrastructure.Storage;

/// <summary>Uygulama verisinin diskteki yerleri. Demo alanı, ileride gelecek hesap klasörlerinden ayrıdır.</summary>
public sealed class MulipDataPaths(string rootDirectory)
{
    public string RootDirectory { get; } = Path.GetFullPath(rootDirectory);

    public string AccountRegistryFile => Path.Combine(RootDirectory, "AccountRegistry", "registry.json");

    public string AccountsDirectory => Path.Combine(RootDirectory, "Accounts");

    /// <summary>Bu bilgisayara ait, işletim sistemi korumasıyla şifrelenmiş sırlar. Hesap klasöründen ayrıdır.</summary>
    public string DeviceDirectory => Path.Combine(RootDirectory, "Device");

    /// <summary>Hesap açılmadan önceki ekranın dil ve hareket tercihi.</summary>
    public string WelcomeSettingsFile => Path.Combine(RootDirectory, "welcome.json");

    /// <summary>Teknik hata günlüğü. Şifresizdir; kullanıcı içeriği taşımaz.</summary>
    public string LogsDirectory => Path.Combine(RootDirectory, "Logs");

    public string DemoDirectory => Path.Combine(RootDirectory, "Demo");

    public string DemoSettingsFile => Path.Combine(DemoDirectory, "settings.json");

    public string DemoLibraryFile => Path.Combine(DemoDirectory, "library.json");

    /// <summary>Son kayıttan bir önceki sağlam kütüphane.</summary>
    public string DemoPreviousLibraryFile => Path.Combine(DemoDirectory, "library.previous.json");

    public string DemoPlaybackFile => Path.Combine(DemoDirectory, "playback.json");

    public string DemoMusicDirectory => Path.Combine(DemoDirectory, "Music");

    public string DemoArtworkDirectory => Path.Combine(DemoDirectory, "Artwork");

    public string DemoLyricsDirectory => Path.Combine(DemoDirectory, "Lyrics");

    public string DemoVideoDirectory => Path.Combine(DemoDirectory, "Videos");

    public string DemoCanvasDirectory => Path.Combine(DemoDirectory, "Canvas");

    /// <summary>Süren içe aktarmanın durumu ve geçici dosyaları.</summary>
    public string DemoImportDirectory => Path.Combine(DemoDirectory, "Import");

    public string DemoIntegrityFile => Path.Combine(DemoDirectory, "integrity.json");

    /// <summary>Yeni kayıt biçimine geçmeden önceki kütüphanenin kalıcı kopyası.</summary>
    public string DemoOldLibraryFile(int version) => Path.Combine(DemoDirectory, $"library.v{version}.json");

    /// <summary>Demo alanının kurulduğunu belirten işaret.</summary>
    public string DemoMarkerFile => Path.Combine(DemoDirectory, "demo.json");

    /// <summary>Geliştirme ve paket denemesi için: tanımlıysa veriler bu klasörde tutulur, asıl veriye dokunulmaz.</summary>
    public const string OverrideVariable = "MULIP_DATA_DIRECTORY";

    /// <summary>
    /// Windows'ta <c>%LOCALAPPDATA%\Mulip\MulipData</c>, Linux'ta <c>~/.local/share/Mulip/MulipData</c>, macOS'ta
    /// <c>~/Library/Application Support/Mulip/MulipData</c>.
    /// </summary>
    public static MulipDataPaths ForCurrentUser() => new(
        Environment.GetEnvironmentVariable(OverrideVariable) is { Length: > 0 } folder && Path.IsPathFullyQualified(folder)
            ? folder
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                "Mulip",
                "MulipData"));
}
