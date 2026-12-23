namespace Mulip.Core.Library;

/// <summary>
/// Mulip'in müzik kopyalarının dosya biçimi: MP3 ve AAC kendi biçiminde, diğer her şey FLAC olarak saklanır
/// (Belge 01 §7, 23.12.2026).
/// </summary>
public static class ArchiveFormat
{
    public const string Flac = ".flac";
    public const string Mp3 = ".mp3";
    public const string Aac = ".m4a";

    public static IReadOnlyList<string> Extensions { get; } = [Flac, Mp3, Aac];

    /// <summary>Kaydın dosya uzantısı; kopyanın kodlamasından bulunur, ayrıca saklanmaz.</summary>
    public static string ExtensionOf(AudioInfo archive) => archive.Codec switch
    {
        "mp3" => Mp3,
        "aac" => Aac,
        _ => Flac,
    };
}
