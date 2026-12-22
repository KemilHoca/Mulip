using Mulip.Application.Workspaces;

namespace Mulip.Application.Integrity;

public enum IntegrityProblem
{
    DamagedFile,
    MissingFile,
    DamagedManifest,
    DamagedHeader,
    InterruptedOperation,
    MissingArtist,
    UnreadableLibrary,
    UnknownFile,

    /// <summary>Şarkı kaydı duruyor ama müzik dosyası yok veya boyutu farklı.</summary>
    MissingMedia,

    MissingArtwork,
    MissingLyrics,
    MissingVideo,

    /// <summary>Hiçbir şarkıya ait olmayan müzik veya kapak dosyası.</summary>
    OrphanedMedia,
}

public enum IntegrityAction
{
    /// <summary>Doğrulanmış kopyadan geri yazıldı.</summary>
    RestoredFromCopy,

    /// <summary>Yarım kalan işlemin artıkları kaldırıldı; son tamamlanmış durum geçerli.</summary>
    RolledBack,

    /// <summary>Son sürüm okunamadığı için bir önceki sağlam sürüm açıldı.</summary>
    UsedPreviousVersion,

    LinkedToUnknownArtist,

    /// <summary>Tahmin gerektirdiği için dokunulmadı.</summary>
    LeftUntouched,
}

public enum IntegrityTrigger
{
    Startup,
    Weekly,
    AfterInterruption,
    User,
}

/// <param name="Subject">Dosya adı veya kayıt sayısı gibi teknik konu; kullanıcı içeriği taşımaz.</param>
public sealed record IntegrityFinding(IntegrityProblem Problem, IntegrityAction Action, string Subject)
{
    /// <summary>
    /// Tanınmayan veya sahipsiz dosya zararsızdır, eksik kapak yerine varsayılan görsel gösterilir. Bildirilirler
    /// ama çözülmesi gereken bir sorun sayılmazlar.
    /// </summary>
    public bool NeedsAttention() => Action == IntegrityAction.LeftUntouched && Problem is not
        (IntegrityProblem.UnknownFile or IntegrityProblem.MissingArtwork or IntegrityProblem.MissingLyrics
            or IntegrityProblem.MissingVideo or IntegrityProblem.OrphanedMedia);

    public bool ChangedData() => Action != IntegrityAction.LeftUntouched;
}

public sealed record IntegrityReport
{
    public required Guid Id { get; init; }

    public required DateTimeOffset At { get; init; }

    public required IntegrityTrigger Trigger { get; init; }

    public required bool IsFullCheck { get; init; }

    public required IReadOnlyList<IntegrityFinding> Findings { get; init; }
}

public sealed record IntegrityHistory
{
    public static IntegrityHistory Empty { get; } = new();

    public DateTimeOffset? LastFullCheckAt { get; init; }

    /// <summary>Son kontrolde hâlâ çözülmemiş sorunlar; sorun giderilince listeden çıkar, raporu kalır.</summary>
    public IReadOnlyList<IntegrityFinding> OpenProblems { get; init; } = [];

    /// <summary>En yeni rapor baştadır.</summary>
    public IReadOnlyList<IntegrityReport> Reports { get; init; } = [];
}

public interface IWorkspaceInspector
{
    /// <summary>Açılışta yapılan hafif kontrolün bulguları. Okununca temizlenir.</summary>
    IReadOnlyList<IntegrityFinding> TakeStartupFindings();

    /// <summary>Bütün dosyaları doğrular; yalnız sağlam kopyası olanları onarır.</summary>
    Task<IReadOnlyList<IntegrityFinding>> InspectAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Mulip'in bu alana yazdığı dosyaların boyutunu türlerine göre toplar.</summary>
    /// <exception cref="IOException">Klasör okunamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasörü okuma izni yok.</exception>
    Task<StorageUsage> MeasureAsync(CancellationToken cancellationToken = default);
}

public interface IIntegrityStore
{
    /// <summary>Kayıt yoksa veya okunamıyorsa boş geçmiş döner.</summary>
    Task<IntegrityHistory> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="IOException">Geçmiş yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(IntegrityHistory history, CancellationToken cancellationToken = default);
}
