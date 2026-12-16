namespace Mulip.Infrastructure.Accounts;

/// <summary>Hesap klasöründeki belgelerin adları ve yerleri (Belge 03 §9).</summary>
internal static class VaultDocuments
{
    public const string Profile = "account";
    public const string Settings = "settings";
    public const string Devices = "devices";
    public const string Songs = "songs";
    public const string Artists = "artists";
    public const string SongArtists = "song-artists";
    public const string Trash = "trash";
    public const string Tombstones = "tombstones";
    public const string Integrity = "integrity";

    /// <summary>Birlikte tutarlı olması gereken belgeler; önceki sürüme hep birlikte dönülür.</summary>
    public static IReadOnlyList<string> Library { get; } = [Songs, Artists, SongArtists, Trash, Tombstones];

    public static string DirectoryOf(string name) => name switch
    {
        Profile => "",
        Trash => "Trash",
        Tombstones => "Tombstones",
        Integrity => "Operations",
        _ => "Data",
    };
}
