namespace Mulip.Infrastructure.Storage;

/// <summary>Uygulama verisinin diskteki yerleri. Demo alanı, ileride gelecek hesap klasörlerinden ayrıdır.</summary>
public sealed class MulipDataPaths(string rootDirectory)
{
    public string RootDirectory { get; } = Path.GetFullPath(rootDirectory);

    public string DemoDirectory => Path.Combine(RootDirectory, "Demo");

    public string DemoSettingsFile => Path.Combine(DemoDirectory, "settings.json");

    public string DemoLibraryFile => Path.Combine(DemoDirectory, "library.json");

    /// <summary>Son kayıttan bir önceki sağlam kütüphane.</summary>
    public string DemoPreviousLibraryFile => Path.Combine(DemoDirectory, "library.previous.json");

    /// <summary>Demo alanının kurulduğunu belirten işaret.</summary>
    public string DemoMarkerFile => Path.Combine(DemoDirectory, "demo.json");

    /// <summary>Windows'ta <c>%LOCALAPPDATA%\Mulip\MulipData</c>.</summary>
    public static MulipDataPaths ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Mulip",
        "MulipData"));
}
