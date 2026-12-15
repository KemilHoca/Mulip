namespace Mulip.Infrastructure.Storage;

/// <summary>Uygulama verisinin diskteki yerleri. Demo alanı, ileride gelecek hesap klasörlerinden ayrıdır.</summary>
public sealed class MulipDataPaths(string rootDirectory)
{
    public string RootDirectory { get; } = Path.GetFullPath(rootDirectory);

    public string DemoDirectory => Path.Combine(RootDirectory, "Demo");

    public string DemoSettingsFile => Path.Combine(DemoDirectory, "settings.json");

    /// <summary>Windows'ta <c>%LOCALAPPDATA%\Mulip\MulipData</c>.</summary>
    public static MulipDataPaths ForCurrentUser() => new(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "Mulip",
        "MulipData"));
}
