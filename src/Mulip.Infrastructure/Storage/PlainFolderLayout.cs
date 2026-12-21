namespace Mulip.Infrastructure.Storage;

/// <summary>
/// Şifresiz veri alanının diskteki düzeni: tek <c>library.json</c>, ayarlar ve medya klasörleri. Demo bunu
/// <c>Demo</c> klasöründe, şifresiz hesap kendi hesap klasöründe kullanır.
/// </summary>
public sealed class PlainFolderLayout(string directory)
{
    public string Directory { get; } = Path.GetFullPath(directory);

    public string SettingsFile => Path.Combine(Directory, "settings.json");

    public string LibraryFile => Path.Combine(Directory, "library.json");

    /// <summary>Son kayıttan bir önceki sağlam kütüphane.</summary>
    public string PreviousLibraryFile => Path.Combine(Directory, "library.previous.json");

    public string PlaybackFile => Path.Combine(Directory, "playback.json");

    public string MusicDirectory => Path.Combine(Directory, "Music");

    public string ArtworkDirectory => Path.Combine(Directory, "Artwork");

    public string LyricsDirectory => Path.Combine(Directory, "Lyrics");

    public string VideoDirectory => Path.Combine(Directory, "Videos");

    public string CanvasDirectory => Path.Combine(Directory, "Canvas");

    /// <summary>Süren içe aktarmanın durumu ve geçici dosyaları.</summary>
    public string ImportDirectory => Path.Combine(Directory, "Import");

    public string IntegrityFile => Path.Combine(Directory, "integrity.json");

    /// <summary>Yeni kayıt biçimine geçmeden önceki kütüphanenin kalıcı kopyası.</summary>
    public string OldLibraryFile(int version) => Path.Combine(Directory, $"library.v{version}.json");
}
