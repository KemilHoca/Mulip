namespace Mulip.Application.Storage;

/// <summary>
/// Kütüphanenin dışındaki küçük kayıtlar: dinleme geçmişi, hedefler, Smart Mix ayarı ve arama dizini. Demo'da JSON
/// dosyası, hesapta şifreli belgedir.
/// </summary>
public interface IDocumentStore
{
    /// <returns>Belge; hiç yazılmadıysa <c>null</c>.</returns>
    /// <exception cref="InvalidDataException">Belge bozuk veya daha yeni bir Mulip sürümünün.</exception>
    /// <exception cref="IOException">Okunamadı.</exception>
    Task<T?> ReadAsync<T>(string name, CancellationToken cancellationToken = default)
        where T : class;

    /// <exception cref="IOException">Yazılamadı; önceki belge geçerli.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync<T>(string name, T value, CancellationToken cancellationToken = default)
        where T : class;

    /// <summary>Okunamayan belgeyi, üzerine yazılmadan önce kenara ayırır.</summary>
    Task PreserveAsync(string name);

    /// <summary>Adı verilen önekle başlayan belgeler.</summary>
    IReadOnlyList<string> List(string prefix);
}

public static class DocumentNames
{
    public const string HistoryPrefix = "history-";
    public const string Goals = "goals";
    public const string Mix = "smart-mix";
    public const string Operations = "operations";
    public const string SearchIndex = "search-index";
    public const string Notifications = "notifications";

    /// <summary>Pencerenin yeri ve boyutu.</summary>
    public const string Window = "window";

    /// <summary>Şifreli hesapta yarım kalan içe aktarma; bu bilgisayardaki dosyaların yollarını içerir.</summary>
    public const string ImportSession = "import-session";

    /// <summary>Bu bilgisayara ait belgeler: yedeğe girmez, birleştirilmez.</summary>
    public static IReadOnlyList<string> DeviceOnly { get; } = [Notifications, Window, ImportSession];

    /// <summary>Ayın belgesi, ör. <c>history-2026-12</c>. Ay, UTC'ye göredir; saat dilimi değişse de yeri değişmez.</summary>
    public static string HistoryOf(DateTimeOffset time) => $"{HistoryPrefix}{time.UtcDateTime:yyyy-MM}";
}
