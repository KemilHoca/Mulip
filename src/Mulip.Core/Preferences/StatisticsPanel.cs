namespace Mulip.Core.Preferences;

public enum ChartKind
{
    Column,
    Line,
    Area,
    Bar,
    Donut,
}

/// <summary>Grafiğin konusu; <c>Mulip.Application.Listening.StatisticsSubject</c> ile aynı adlar.</summary>
/// <param name="Subject">Ör. OverTime, Songs, Genres.</param>
/// <param name="Metric">Time, Plays veya Artists.</param>
public sealed record StatisticsPanel(Guid Id, string Subject, string Metric, ChartKind Chart);

/// <summary>İstatistik panosu. Sıra ve kartlar kullanıcıya aittir.</summary>
public sealed record StatisticsBoard
{
    public static IReadOnlyList<StatisticsPanel> DefaultPanels { get; } =
    [
        new(new("5d1f0000-0000-4000-8000-000000000001"), "OverTime", "Time", ChartKind.Column),
        new(new("5d1f0000-0000-4000-8000-000000000002"), "Songs", "Plays", ChartKind.Bar),
        new(new("5d1f0000-0000-4000-8000-000000000003"), "Artists", "Time", ChartKind.Bar),
        new(new("5d1f0000-0000-4000-8000-000000000004"), "Genres", "Time", ChartKind.Donut),
        new(new("5d1f0000-0000-4000-8000-000000000005"), "Albums", "Time", ChartKind.Bar),
        new(new("5d1f0000-0000-4000-8000-000000000006"), "HourOfDay", "Time", ChartKind.Area),
    ];

    /// <summary>Kartlardan sonra gelmelidir; durağan alanlar yazıldıkları sırayla kurulur.</summary>
    public static StatisticsBoard Default { get; } = new();

    public IReadOnlyList<StatisticsPanel> Panels
    {
        get;
        init => field = value is null || value.Any(panel => panel?.Subject is null || panel.Metric is null) ? DefaultPanels : value;
    } = DefaultPanels;

    /// <summary>Önceki eşdeğer dönemle karşılaştırma.</summary>
    public bool ComparesPrevious { get; init; }

    public bool ShowsGoals { get; init; } = true;

    /// <summary>Hedef tamamlanınca mesaj gösterilir.</summary>
    public bool CelebratesGoals { get; init; } = true;
}

/// <summary>Ana ekranın bölümleri, varsayılan sırasıyla.</summary>
public enum HomeSection
{
    Welcome,
    QuickAccess,
    RecentlyPlayed,
    Discovery,
    FavoriteSongs,
    FavoriteArtists,
    FavoriteAlbums,
    FavoritePlaylists,
    RecentlyAdded,
    MostPlayed,
    TopArtists,
    RecentAlbums,
}

public enum QuickAction
{
    RandomSong,
    Continue,
    PlayFavorites,
    Shuffle,
    SmartMix,
    LastPlaylist,
}

public enum BackdropStrength
{
    Off,
    Light,
    Strong,
}

public sealed record HomeLayout
{
    public const int MinItems = 5;
    public const int MaxItems = 30;

    public static HomeLayout Default { get; } = new();

    /// <summary>Görünen bölümler, kullanıcının sırasıyla.</summary>
    public IReadOnlyList<HomeSection> Sections { get; init => field = Clean(value); } = Enum.GetValues<HomeSection>();

    public IReadOnlyList<QuickAction> QuickActions { get; init => field = Clean(value); } = Enum.GetValues<QuickAction>();

    public int ItemsPerShelf { get; init => field = Math.Clamp(value, MinItems, MaxItems); } = 10;

    public BackdropStrength Backdrop { get; init; } = BackdropStrength.Light;

    /// <summary>"Son açılan liste" düğmesi için.</summary>
    public Guid? LastPlaylistId { get; init; }

    private static IReadOnlyList<T> Clean<T>(IReadOnlyList<T>? value)
        where T : struct, Enum =>
        value is null ? Enum.GetValues<T>() : value.All(Enum.IsDefined) && value.Distinct().Count() == value.Count ? value : [.. value.Where(Enum.IsDefined).Distinct()];
}
