namespace Mulip.Application.Import;

/// <summary>Kullanıcının ön izlemede gördüğü ve düzenlediği şarkı bilgileri.</summary>
public sealed record ImportFields
{
    public required string Title { get; init; }

    public string PrimaryArtist { get; init; } = "";

    public IReadOnlyList<string> GuestArtists { get; init; } = [];

    public string Album { get; init; } = "";

    /// <summary>Aynı adlı farklı albümleri ayırır: albüm sanatçısı etiketi, yoksa kaynak klasörü.</summary>
    public string AlbumKey { get; init; } = "";

    /// <summary>Kullanıcının kütüphaneden seçtiği albüm; aynı adlı başka albümle karışmaz.</summary>
    public Guid? AlbumId { get; init; }

    /// <summary>Kullanıcının kütüphaneden seçtiği sanatçılar (ad, kimlik); aynı adlı iki sanatçıdan doğru olana bağlanır.</summary>
    public IReadOnlyDictionary<string, Guid> ChosenArtists { get; init; } = new Dictionary<string, Guid>();

    public int? DiscNumber { get; init; }

    public int? TrackNumber { get; init; }

    public IReadOnlyList<string> Genres { get; init; } = [];

    /// <summary>Boş veya <c>yıl[-ay[-gün]]</c>.</summary>
    public string ReleaseDate { get; init; } = "";

    public string Description { get; init; } = "";

    public string Notes { get; init; } = "";

    /// <summary>Kullanıcının seçtiği kapak; boşsa dosyadaki gömülü kapak kullanılır.</summary>
    public string? ArtworkPath { get; init; }
}

public enum ImportItemStatus
{
    Pending,
    Completed,
    Failed,
}

public sealed record ImportItem
{
    /// <summary>Oluşacak şarkının kimliği. Çökmeden sonra şarkının eklenip eklenmediği bununla anlaşılır.</summary>
    public required Guid SongId { get; init; }

    public required Guid MediaId { get; init; }

    public required Guid ArtworkId { get; init; }

    public required string SourcePath { get; init; }

    /// <summary>Ön izlemeden sonra değişen dosya, eski bilgilerle aktarılmaz.</summary>
    public required long SourceSize { get; init; }

    public required DateTime SourceModifiedUtc { get; init; }

    public required ImportFields Fields { get; init; }

    public IReadOnlyDictionary<string, string> AdditionalMetadata { get; init; } = new Dictionary<string, string>();

    public ImportItemStatus Status { get; init; }

    public ImportError? Error { get; init; }
}

/// <summary>İçe aktarma oturumu. Her adımda diske yazılır; uygulama kapansa da kaldığı yer bilinir.</summary>
public sealed record ImportSession
{
    public int SchemaVersion { get; init; } = 1;

    public required Guid Id { get; init; }

    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>Kullanıcının verdiği sırada.</summary>
    public required IReadOnlyList<ImportItem> Items { get; init; }

    /// <summary>Bu oturumun oluşturduğu sanatçı, albüm ve tür profilleri; geri almada kullanılmayanlar silinir.</summary>
    public IReadOnlyList<Guid> CreatedProfiles { get; init; } = [];

    /// <summary>Bu oturumdaki her albüm için seçilen profil; devam edince aynı albüm ikinci kez oluşmaz.</summary>
    public IReadOnlyDictionary<string, Guid> Albums { get; init; } = new Dictionary<string, Guid>();

    public int Count(ImportItemStatus status) => Items.Count(item => item.Status == status);
}

public interface IImportSessionStore
{
    /// <returns>Yarım kalan oturum; yoksa veya okunamıyorsa <c>null</c>.</returns>
    Task<ImportSession?> LoadAsync(CancellationToken cancellationToken = default);

    /// <exception cref="IOException">Oturum yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    Task SaveAsync(ImportSession session, CancellationToken cancellationToken = default);

    Task DeleteAsync();
}
