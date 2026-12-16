namespace Mulip.Core.Library;

public enum ManagedFileKind
{
    Artwork,
    Lyrics,
    Video,
    Canvas,
}

/// <summary>Kütüphane kaydının kullandığı dosya. Müzik dosyaları geri alma için bekletilmediğinden burada yoktur.</summary>
public readonly record struct ManagedFile(ManagedFileKind Kind, Guid Id);
