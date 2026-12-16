using Mulip.Core.Library;

namespace Mulip.Application.Import;

public enum ImportError
{
    SourceMissing,
    SourceChanged,
    SourceUnreadable,
    UnsupportedContent,
    TooLong,
    ConversionFailed,
    VerificationFailed,
    NotEnoughSpace,
    StorageFailed,
}

/// <summary>Bir dosyanın neden aktarılamadığını taşır. Teknik ayrıntı kullanıcı içeriği içermez.</summary>
public sealed class MediaException(ImportError error, string? detail = null, Exception? inner = null)
    : Exception(detail ?? error.ToString(), inner)
{
    public ImportError Error { get; } = error;
}

/// <summary>Kaynak dosyadan okunanlar. Etikette olmayan alan boştur; değer uydurulmaz.</summary>
public sealed record SourceMetadata
{
    public required string Title { get; init; }

    /// <summary>İlki birincil sanatçı, kalanı konuk sanatçılardır.</summary>
    public IReadOnlyList<string> Artists { get; init; } = [];

    public string Album { get; init; } = "";

    public string AlbumArtist { get; init; } = "";

    public IReadOnlyList<string> Genres { get; init; } = [];

    public PartialDate? ReleaseDate { get; init; }

    public int? DiscNumber { get; init; }

    public int? TrackNumber { get; init; }

    public string Description { get; init; } = "";

    public IReadOnlyDictionary<string, string> AdditionalMetadata { get; init; } = new Dictionary<string, string>();

    public bool HasArtwork { get; init; }

    public required TimeSpan Duration { get; init; }

    public required AudioInfo Audio { get; init; }
}

public interface IMediaReader
{
    /// <exception cref="MediaException">Dosya okunamadı veya içinde desteklenen ses yok.</exception>
    Task<SourceMetadata> ReadAsync(string path, CancellationToken cancellationToken = default);

    /// <returns>Gömülü ilk kapak; yoksa veya okunamıyorsa <c>null</c>.</returns>
    byte[]? ReadArtwork(string path);
}

public sealed record ConvertedAudio(AudioInfo Source, AudioInfo Archive, TimeSpan Duration, string Sha256, bool IsBitExact);

public interface IAudioConverter
{
    /// <summary>Kaynağı etiketsiz FLAC'a dönüştürür ve çıktıyı baştan sona çözerek doğrular. Kaynağa yazmaz.</summary>
    /// <param name="progress">0 ile 1 arası.</param>
    /// <exception cref="MediaException">Dönüştürme veya doğrulama başarısız; <paramref name="target"/> kullanılmamalıdır.</exception>
    Task<ConvertedAudio> ConvertAsync(
        string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

/// <param name="Gain">ReplayGain 2.0 düzeltmesi (dB).</param>
/// <param name="Peak">En yüksek örnek değeri; 1.0 tam ölçek.</param>
public sealed record Loudness(double Gain, double Peak);

public interface ILoudnessAnalyzer
{
    /// <summary>Tek dosya için Track Gain, birden çok dosya için Album Gain.</summary>
    /// <returns>Ses sessizse veya analiz yapılamıyorsa <c>null</c>; içe aktarmayı engellemez.</returns>
    Task<Loudness?> AnalyzeAsync(IReadOnlyList<string> files, CancellationToken cancellationToken = default);
}

public interface IArtworkProcessor
{
    /// <summary>Görseli JPG'ye dönüştürür: kalite 92, aynı çözünürlük, EXIF'siz, saydamlık siyah.</summary>
    /// <returns>Görsel okunamıyorsa <c>null</c>.</returns>
    byte[]? ToJpeg(byte[] image);
}

public interface IVideoConverter
{
    /// <summary>Videoyu MP4 (H.264 + AAC) yapar; çözünürlüğü düşürmez.</summary>
    /// <exception cref="MediaException">Dönüştürülemedi veya bu sistemde H.264 kodlayıcısı yok.</exception>
    Task ConvertAsync(string source, string target, IProgress<double>? progress = null, CancellationToken cancellationToken = default);
}

/// <summary>Dönüştürme araçlarının (FFmpeg) bulunup bulunmadığı.</summary>
public interface IMediaToolchain
{
    bool IsAvailable { get; }
}

/// <summary>
/// Kapak ve fotoğraflar (JPG). Demo'da düz dosya, hesapta şifreli dosyadır; ekranlar ikisini de aynı yoldan okur.
/// </summary>
public interface IArtworkStore
{
    /// <exception cref="IOException">Yazılamadı.</exception>
    /// <exception cref="UnauthorizedAccessException">Klasöre yazma izni yok.</exception>
    void Save(Guid id, byte[] jpeg);

    /// <exception cref="IOException">Dosya yok, okunamıyor veya hesap kilitli.</exception>
    /// <exception cref="InvalidDataException">Dosya bozuk.</exception>
    Stream Open(Guid id);

    /// <returns>Dosya artık yoksa <c>true</c>.</returns>
    bool Delete(Guid id);

    IReadOnlyList<Guid> List();

    /// <summary>İşletim sisteminin okuyabileceği dosya yolu; şifreli görselde <c>null</c>.</summary>
    string? PublicPathOf(Guid id);
}

/// <summary>
/// Çalışma alanının yönettiği müzik dosyaları. Gerçek hesaplarda, şifreli medya biçimi incelenene kadar yoktur;
/// böylece şifresiz müzik yazılamaz.
/// </summary>
public interface IMediaStore
{
    IImportSessionStore Sessions { get; }

    long AvailableBytes { get; }

    /// <summary>Dönüştürme için benzersiz geçici dosya yolu.</summary>
    string CreateWorkFile(string extension);

    /// <summary>Hazır dosyayı kalıcı yerine taşır.</summary>
    /// <exception cref="IOException">Taşınamadı.</exception>
    void Commit(string workFile, Guid id);

    string PathOf(Guid id);

    /// <summary>Müziği ileri sarılabilir akış olarak açar. Şifreli hesaplar da ileride aynı yoldan açılacak.</summary>
    /// <exception cref="IOException">Dosya yok veya okunamıyor.</exception>
    Stream OpenAudio(Guid id);

    /// <returns>Dosya artık yoksa <c>true</c>.</returns>
    bool Delete(Guid id);

    IReadOnlyList<Guid> List();

    /// <summary>Önceki çalışmadan kalan geçici dosyaları siler.</summary>
    void ClearWorkFiles();
}
