using Mulip.Core.Library;

namespace Mulip.Core.Preferences;

public enum SongLayout
{
    List,
    Compact,
    Grid,
}

public enum SongGrouping
{
    None,
    Artist,
    Album,
}

/// <summary>Kütüphane sayfasının kalıcı görünümü.</summary>
public sealed record LibraryViewSettings
{
    public static LibraryViewSettings Default { get; } = new();

    public SongLayout Layout { get; init; }

    public SongGrouping Grouping { get; init; }

    // İsteğe bağlı sütunlar; ad, sanatçı ve süre her zaman görünür.
    public bool ShowsAlbum { get; init; } = true;

    public bool ShowsGenres { get; init; }

    public bool ShowsReleaseDate { get; init; }

    public bool ShowsAddedAt { get; init; }

    public SongSort Sort { get; init; }

    public bool IsReversed { get; init; }
}
