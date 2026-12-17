namespace Mulip.Application.Backup;

/// <summary>Raporun satırları.</summary>
public enum MergeCategory
{
    Songs,
    Music,
    Artists,
    Albums,
    Playlists,
    Genres,
    Images,
    Lyrics,
    Videos,
    Canvases,
    Favorites,

    /// <summary>Şarkı-sanatçı, albüm, liste, tür ve video bağları ile özel sıralar.</summary>
    Links,
    Listening,
    Goals,
    Mix,
    Settings,
    Profile,
}

public enum MergeConflictReason
{
    /// <summary>İki kopya aynı anda değişmiş ama içerikleri farklı; buradaki kaldı.</summary>
    SameTime,

    /// <summary>Bir kopyada kalıcı silinmiş, diğerinde silindikten sonra değiştirilmiş; kayıt kaldı.</summary>
    ChangedAfterDeletion,

    /// <summary>İkisi birlikte duramaz (ör. bir şarkının iki albümü); yeni olan kaldı.</summary>
    Duplicate,
}

/// <param name="Name">Kaydın veya ayarın adı; bağlarda boştur.</param>
public sealed record MergeConflict(MergeCategory Category, MergeConflictReason Reason, string? Name);

public sealed record MergeName(MergeCategory Category, string Name);

/// <param name="Deleted">Yedekte kalıcı silindiği için buradan da silinenler.</param>
/// <param name="MovedToTrash">Yedekte Çöp Kutusu'nda olduğu için oraya taşınanlar.</param>
/// <param name="DeletionKept">Burada kalıcı silindiği için yedekten geri getirilmeyenler.</param>
/// <param name="Failed">Dosyası yedekte de burada da bulunmayan kayıtlar.</param>
public sealed record MergeCount(
    MergeCategory Category, int Before, int After, int Added, int Updated, int Unchanged,
    int Deleted = 0, int MovedToTrash = 0, int DeletionKept = 0, int Conflicts = 0, int Failed = 0);

/// <summary>Birleştirmenin ön izlemesi ve sonucu; ikisi aynı hesaptan gelir.</summary>
public sealed record MergeReport
{
    public required IReadOnlyList<MergeCount> Counts { get; init; }

    public required IReadOnlyList<MergeConflict> Conflicts { get; init; }

    /// <summary>Onaydan önce adlarıyla gösterilir.</summary>
    public required IReadOnlyList<MergeName> Deleted { get; init; }

    public required IReadOnlyList<MergeName> MovedToTrash { get; init; }

    public bool HasChanges => Counts.Any(count => count.Added + count.Updated + count.Deleted + count.MovedToTrash > 0);
}
